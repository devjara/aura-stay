using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Live;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Restaurant.TableBookings.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Services;

/// <summary>Reservar mesa desde el portal contra SQL Server.</summary>
public sealed partial class GuestPortalPinSqlTests
{
    private static readonly DateOnly TableDay = DateOnly.FromDateTime(DateTime.Now).AddDays(1);

    [Fact]
    public async Task A_guest_books_a_confirmed_table_and_the_team_is_told_once() => await WithTablesAsync(async t =>
    {
        var request = t.Request(new(19, 30), 4) with { Notes = "Alergia a mariscos" };

        await t.Tables.SaveAsync(t.Session, request);
        await t.Tables.SaveAsync(t.Session, request);

        var table = Assert.Single(await t.Tables.GetAsync(t.Session));
        Assert.Equal((TableStatus.Confirmed, 4, new TimeOnly(19, 30)), (table.Status, table.People, table.Time));
        var alert = Assert.Single(t.Alerts.Raised);
        Assert.Equal(TableBookingService.CreatedEvent, alert.EventKey);
        Assert.DoesNotContain("mariscos", alert.Message);
    });

    /// <summary>El cupo es el del restaurante: las medias horas comparten los lugares de su horario.</summary>
    [Fact]
    public async Task The_portal_never_goes_over_the_capacity() => await WithTablesAsync(async t =>
    {
        await t.SeatOthersAsync(new(19, 0), 7);

        var hours = (await t.Tables.MealsAsync(t.Session, t.Venue, TableDay, 4)).SelectMany(m => m.Times).Select(x => x.Time).ToList();
        Assert.DoesNotContain(new TimeOnly(19, 30), hours);
        Assert.Contains(new TimeOnly(20, 0), hours);

        await Assert.ThrowsAsync<InvalidOperationException>(() => t.Tables.SaveAsync(t.Session, t.Request(new(19, 30), 4)));
        Assert.Empty(await t.Tables.GetAsync(t.Session));
        await t.Tables.SaveAsync(t.Session, t.Request(new(19, 30), 3));
    });

    /// <summary>Dos teléfonos de la misma cabaña a la vez no dejan dos mesas para la misma cena.</summary>
    [Fact]
    public async Task Two_phones_at_once_leave_a_single_table() => await WithTablesAsync(async t =>
    {
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(async _ =>
        {
            try { await t.Tables.SaveAsync(t.Session, t.Request(new(20, 0), 2)); return true; }
            catch (InvalidOperationException) { return false; }
        }));

        Assert.Single(results, saved => saved);
        Assert.Single(await t.Tables.GetAsync(t.Session));
    });

    [Fact]
    public async Task Changing_a_table_moves_it_and_tells_the_team() => await WithTablesAsync(async t =>
    {
        var request = t.Request(new(19, 0), 8);
        await t.Tables.SaveAsync(t.Session, request);
        Assert.Contains((await t.Tables.MealsAsync(t.Session, t.Venue, TableDay, 8, request.Id)).SelectMany(m => m.Times), x => x.Time == new TimeOnly(19, 0));

        await t.Tables.SaveAsync(t.Session, request with { Time = new(20, 30), People = 6 });

        var table = Assert.Single(await t.Tables.GetAsync(t.Session));
        Assert.Equal((new TimeOnly(20, 30), 6), (table.Time, table.People));
        Assert.Equal([TableBookingService.CreatedEvent, PortalTableService.ChangedEvent], t.Alerts.Raised.Select(a => a.EventKey));
    });

    [Fact]
    public async Task Cancelling_frees_the_seats_and_tells_the_team() => await WithTablesAsync(async t =>
    {
        var request = t.Request(new(19, 0), 8);
        await t.Tables.SaveAsync(t.Session, request);
        await t.Tables.CancelAsync(t.Session, request.Id);
        await t.Tables.CancelAsync(t.Session, request.Id);

        Assert.Empty(await t.Tables.GetAsync(t.Session));
        Assert.Equal(2, t.Alerts.Raised.Count);
        await Assert.ThrowsAsync<InvalidOperationException>(() => t.Tables.SaveAsync(t.Session, request with { People = 2 }));
        await t.Tables.SaveAsync(t.Session, t.Request(new(19, 0), 8));
    });

    /// <summary>Con el id de otra mesa no se ve, no se cambia ni se cancela nada ajeno.</summary>
    [Fact]
    public async Task A_guest_cannot_touch_a_table_of_someone_else() => await WithTablesAsync(async t =>
    {
        var other = await t.SeatOthersAsync(new(19, 0), 2);

        await Assert.ThrowsAsync<InvalidOperationException>(() => t.Tables.CancelAsync(t.Session, other));
        await Assert.ThrowsAsync<InvalidOperationException>(() => t.Tables.SaveAsync(t.Session, t.Request(new(20, 0), 2) with { Id = other }));

        await using var db = database.CreateContext();
        var row = await db.RestaurantReservations.IgnoreQueryFilters().SingleAsync(r => r.Id == other);
        Assert.Equal((TableStatus.Confirmed, new TimeOnly(19, 0)), (row.Status, row.TimeSlot));
        Assert.Empty(t.Alerts.Raised);
    });

    [Fact]
    public async Task Rules_hold_even_if_the_screen_is_bypassed() => await WithTablesAsync(async t =>
    {
        var request = t.Request(new(19, 0), 2);

        foreach (var bad in new[]
        {
            request with { People = 9 }, request with { People = 0 },
            request with { Date = TableDay.AddDays(5) }, request with { Date = TableDay.AddDays(-2) },
            request with { Time = new(8, 0) }, request with { VenueId = Guid.NewGuid() }
        })
            await Assert.ThrowsAsync<InvalidOperationException>(() => t.Tables.SaveAsync(t.Session, bad));

        await Assert.ThrowsAsync<InvalidOperationException>(() => t.Tables.SaveAsync(t.Session with { Token = "otro" }, request));
        Assert.Empty(await t.Tables.GetAsync(t.Session));
    });

    /// <summary>Con el equipo ya atendiéndola, la mesa se ve pero no se mueve.</summary>
    [Fact]
    public async Task A_seated_table_is_shown_but_not_changed() => await WithTablesAsync(async t =>
    {
        var request = t.Request(new(19, 0), 2);
        await t.Tables.SaveAsync(t.Session, request);
        await using (var db = database.CreateContext())
            await db.RestaurantReservations.IgnoreQueryFilters().Where(r => r.Id == request.Id).ExecuteUpdateAsync(s => s.SetProperty(r => r.Status, TableStatus.Seated));

        Assert.Equal(TableStatus.Seated, Assert.Single(await t.Tables.GetAsync(t.Session)).Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() => t.Tables.CancelAsync(t.Session, request.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => t.Tables.SaveAsync(t.Session, request with { People = 3 }));
    });

    private sealed record TableDesk(SqlTestDatabase Database, PortalTableService Tables, PortalSession Session, Guid Venue, RecordedStaffAlerts Alerts)
    {
        public PortalTableRequest Request(TimeOnly time, int people) => new(Guid.CreateVersion7(), Venue, TableDay, time, people, null);

        /// <summary>Una mesa de otra persona, sin estancia.</summary>
        public async Task<Guid> SeatOthersAsync(TimeOnly time, int people)
        {
            await using var db = Database.CreateContext();
            var row = new E.RestaurantReservation
            {
                Id = Guid.CreateVersion7(), RestaurantId = Venue, ReservationDate = TableDay, TimeSlot = time, PartySize = people,
                GuestName = "Otra persona", Status = TableStatus.Confirmed, CreatedAtUtc = DateTime.UtcNow
            };
            db.RestaurantReservations.Add(row);
            await db.SaveChangesAsync();
            return row.Id;
        }
    }

    /// <summary>Una estancia con PIN y un restaurante propio de 10 lugares, abierto a diario de 19:00 a 22:00.</summary>
    private Task WithTablesAsync(Func<TableDesk, Task> body) => WithStayAsync(async stay =>
    {
        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        clock.SetLocalTimeZone(TimeZoneInfo.Local);
        var venue = Guid.CreateVersion7();

        await using (var db = database.CreateContext())
        {
            db.Restaurants.Add(new E.Restaurant { Id = venue, PropertyId = SeedIds.Property, Name = $"Portal {venue:N}"[..30], CuisineType = "Prueba", MaxCapacityPerSlot = 10, IsActive = true });
            db.RestaurantSchedules.AddRange(Enum.GetValues<DayOfWeek>().Select(day => new E.RestaurantSchedule
            {
                Id = Guid.CreateVersion7(), RestaurantId = venue, DayOfWeek = (byte)day, CategoryId = MealTags.Dinner.Id, OpenTime = new(19, 0), CloseTime = new(22, 0)
            }));
            await db.SaveChangesAsync();
        }

        try
        {
            var portal = Portal(clock);
            var session = await portal.SignInAsync(stay.Unit, await Chat(clock).RegeneratePinAsync(stay.Id));
            var factory = new SqlContextFactory(database);
            var alerts = new RecordedStaffAlerts();
            await body(new(database, new PortalTableService(factory, portal, new PublicMenuReader(factory), alerts, new LiveFeed(NullLogger<LiveFeed>.Instance), clock), session, venue, alerts));
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.RestaurantReservations.IgnoreQueryFilters().Where(r => r.RestaurantId == venue).ExecuteDeleteAsync();
            await db.RestaurantSchedules.IgnoreQueryFilters().Where(s => s.RestaurantId == venue).ExecuteDeleteAsync();
            await db.Restaurants.IgnoreQueryFilters().Where(r => r.Id == venue).ExecuteDeleteAsync();
        }
    });
}
