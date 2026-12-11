using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Dashboard.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Dashboard;

/// <summary>
/// La vista Restaurante contra SQL Server. Crea su propio restaurante en un
/// día lejano y borra lo que creó.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class RestaurantBoardServiceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.Now).AddDays(320);
    private static readonly TimeOnly Lunch = new(14, 30);
    private static readonly TimeOnly Dinner = new(20, 30);

    private readonly List<Guid> _restaurants = [];
    private readonly List<Guid> _bookings = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.RestaurantReservations.Where(r => _restaurants.Contains(r.RestaurantId)).ExecuteDeleteAsync();
        await db.Restaurants.Where(r => _restaurants.Contains(r.Id)).ExecuteDeleteAsync();
        await db.BookingGuests.Where(g => _bookings.Contains(g.BookingId)).ExecuteDeleteAsync();
        await db.Bookings.Where(b => _bookings.Contains(b.Id)).ExecuteDeleteAsync();
    }

    /// <summary>
    /// El salón trae las mesas del día sin las canceladas, los turnos que
    /// tienen reservas, la cabaña de los hospedados y los cubiertos de la semana.
    /// </summary>
    [Fact]
    public async Task The_floor_brings_turns_tables_and_the_week()
    {
        var place = await RestaurantAsync(capacity: 30);
        var unit = await FirstUnitAsync();
        var booking = await BookAsync(unit.Id);
        var house = await TableAsync(place, Day, Lunch, 4, TableStatus.Seated, booking, "Sin gluten");
        await TableAsync(place, Day, Dinner, 2, TableStatus.Pending);
        await TableAsync(place, Day, Dinner, 6, TableStatus.Cancelled);
        await TableAsync(place, Day, Dinner, 3, TableStatus.NoShow);
        await TableAsync(place, Day.AddDays(2), Dinner, 5, TableStatus.Confirmed);

        var view = (await Service().GetAsync(Day))!;
        var mine = view.Floor.Tables.Where(t => t.RestaurantId == place).ToList();
        var restaurant = view.Floor.Restaurants.Single(r => r.Id == place);

        Assert.Equal([Lunch, Dinner], restaurant.Turns);
        Assert.Equal(60, restaurant.DayCapacity);
        Assert.Equal(3, mine.Count);
        Assert.DoesNotContain(mine, t => t.Status == TableStatus.Cancelled);
        var guest = mine.Single(t => t.Id == house);
        Assert.Equal((unit.Name, "Sin gluten"), (guest.Unit, guest.Diet));
        Assert.Equal(RestaurantBoardService.WeekDays, view.Floor.Week.Count);
        Assert.True(view.Floor.Week[2].Covers >= 5);
        Assert.Equal(FloorRules.Metrics.Select(m => m.Key), view.Kpis.Select(k => k.Key));
    }

    /// <summary>
    /// La mesa de un huésped toma los nombres de su estancia y completa con
    /// comensales numerados; enseña las demás mesas de su turno.
    /// </summary>
    [Fact]
    public async Task The_table_detail_takes_names_from_the_stay()
    {
        var place = await RestaurantAsync(capacity: 30);
        var unit = await FirstUnitAsync();
        var booking = await BookAsync(unit.Id);
        await CompanionAsync(booking, "Carla Ríos", child: false, order: 1);
        await CompanionAsync(booking, "Sara Ríos", child: true, order: 2);
        var table = await TableAsync(place, Day, Dinner, 4, TableStatus.Confirmed, booking);
        var neighbour = await TableAsync(place, Day, Dinner, 2, TableStatus.Pending);
        await TableAsync(place, Day, Dinner, 2, TableStatus.Cancelled);
        await TableAsync(place, Day, Lunch, 2, TableStatus.Seated);

        var detail = (await Service().GetTableAsync(table))!;

        Assert.Equal(
            [StayPersonRole.Holder, StayPersonRole.Companion, StayPersonRole.Child, StayPersonRole.Unnamed],
            detail.People.Select(p => p.Role));
        Assert.Equal("Comensal 4", detail.People[3].Name);
        Assert.NotNull(detail.BookingCode);
        Assert.Equal(new[] { table, neighbour }.Order(), detail.SameTurn.Select(t => t.Id).Order());
    }

    /// <summary>Una mesa de otra propiedad, o una sesión sin propiedad, no abre nada.</summary>
    [Fact]
    public async Task Another_property_table_or_no_property_opens_nothing()
    {
        var place = await RestaurantAsync(capacity: 20);
        var table = await TableAsync(place, Day, Lunch, 2, TableStatus.Confirmed);

        Assert.Null(await Service(Guid.NewGuid()).GetTableAsync(table));
        Assert.Null(await Service(null).GetAsync(Day));
        Assert.Null(await Service().GetTableAsync(Guid.NewGuid()));
    }

    private RestaurantBoardService Service() => Service(SeedIds.Property);

    private RestaurantBoardService Service(Guid? propertyId) =>
        new(new Factory(database), new Tenant(propertyId), TimeProvider.System);

    private async Task<(Guid Id, string Name)> FirstUnitAsync()
    {
        await using var db = database.CreateContext();
        var unit = await db.Units
            .Where(u => u.PropertyId == SeedIds.Property && !u.IsDeleted && u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => new { u.Id, u.Name })
            .FirstAsync();
        return (unit.Id, unit.Name);
    }

    private async Task<Guid> RestaurantAsync(int capacity)
    {
        await using var db = database.CreateContext();
        var restaurant = new E.Restaurant
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            Name = "Restaurante del salón",
            CuisineType = "Mexicana",
            MaxCapacityPerSlot = capacity
        };

        db.Restaurants.Add(restaurant);
        await db.SaveChangesAsync();
        _restaurants.Add(restaurant.Id);
        return restaurant.Id;
    }

    private async Task<Guid> TableAsync(Guid restaurantId, DateOnly day, TimeOnly time, int party, TableStatus status, Guid? bookingId = null, string? diet = null)
    {
        await using var db = database.CreateContext();
        var reservation = new E.RestaurantReservation
        {
            Id = Guid.CreateVersion7(),
            RestaurantId = restaurantId,
            BookingId = bookingId,
            ReservationDate = day,
            TimeSlot = time,
            PartySize = party,
            GuestName = $"Mesa de {party}",
            DietaryNotes = diet,
            Status = status,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.RestaurantReservations.Add(reservation);
        await db.SaveChangesAsync();
        return reservation.Id;
    }

    private async Task<Guid> BookAsync(Guid unitId)
    {
        await using var db = database.CreateContext();
        var now = DateTime.UtcNow;
        var booking = new E.Booking
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unitId,
            BookingCode = $"RST-{Guid.NewGuid():N}"[..20],
            Source = BookingSource.Manual,
            CheckIn = Day.AddDays(-1),
            CheckOut = Day.AddDays(2),
            Adults = 3,
            Children = 1,
            Status = BookingStatus.CheckedIn,
            Currency = "MXN",
            SubtotalAmount = 2000m,
            TotalAmount = 2000m,
            PaidAmount = 0m,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        _bookings.Add(booking.Id);
        return booking.Id;
    }

    private async Task CompanionAsync(Guid bookingId, string name, bool child, int order)
    {
        await using var db = database.CreateContext();
        db.BookingGuests.Add(new E.BookingGuest { Id = Guid.CreateVersion7(), BookingId = bookingId, Name = name, IsChild = child, SortOrder = order });
        await db.SaveChangesAsync();
    }

    private sealed class Tenant(Guid? propertyId) : ITenantContext
    {
        public Guid? PropertyId => propertyId;
        public bool IsSuperAdmin => false;
    }

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }
}
