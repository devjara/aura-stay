using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Events.Agenda.Models;
using AuraStay.Web.Features.Events.Agenda.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Events;

/// <summary>
/// Los participantes de una actividad contra SQL Server. Las fechas son de 2034 para no cruzarse con lo sembrado.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class ActivitySignupSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly DateOnly Date = new(2034, 3, 11);

    private readonly List<Guid> _activities = [];
    private readonly List<Guid> _bookings = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.ResortActivities.IgnoreQueryFilters().Where(a => _activities.Contains(a.Id)).ExecuteDeleteAsync();
        await db.Bookings.IgnoreQueryFilters().Where(b => _bookings.Contains(b.Id)).ExecuteDeleteAsync();
    }

    /// <summary>Quien dio anticipo entra; quien no, sale en la lista con su motivo y el servidor lo rechaza.</summary>
    [Fact]
    public async Task Only_a_booking_with_a_deposit_joins()
    {
        var activity = await ActivityAsync(capacity: 10);
        var paid = await BookingAsync(paid: 500m);
        var unpaid = await BookingAsync(paid: 0m);

        Assert.Null(await Signups().SetAsync(activity, paid, 2));
        Assert.Contains("anticipo", await Signups().SetAsync(activity, unpaid, 2));

        var roster = (await Signups().RosterAsync(activity))!;
        Assert.Equal((2, 8), (roster.Taken, roster.Left));
        Assert.Equal(paid, Assert.Single(roster.Rows).Stay.BookingId);
        Assert.Contains("anticipo", Assert.Single(roster.Candidates, c => c.Stay.BookingId == unpaid).Problem);
        Assert.Equal(2, (await Agenda().AllAsync()).Single(a => a.Id == activity).Taken);
    }

    /// <summary>Dos personas del equipo apuntan a la vez y solo queda lugar para una reserva.</summary>
    [Fact]
    public async Task The_last_places_go_to_one_booking_only()
    {
        var activity = await ActivityAsync(capacity: 3);
        var first = await BookingAsync(paid: 500m);
        var second = await BookingAsync(paid: 500m);

        var results = await Task.WhenAll(Signups().SetAsync(activity, first, 3), Signups().SetAsync(activity, second, 3));

        Assert.Single(results, r => r is null);
        Assert.Equal(3, (await Signups().RosterAsync(activity))!.Taken);
    }

    /// <summary>La misma familia no está en dos actividades a la vez, pero sí se puede repartir.</summary>
    [Fact]
    public async Task A_family_can_split_but_not_be_twice_at_the_same_hour()
    {
        var yoga = await ActivityAsync(capacity: null);
        var tour = await ActivityAsync(capacity: null, start: 10);
        var family = await BookingAsync(paid: 500m);

        Assert.Null(await Signups().SetAsync(yoga, family, 3));
        Assert.NotNull(await Signups().SetAsync(tour, family, 2));
        Assert.Null(await Signups().SetAsync(tour, family, 1));
        Assert.Null(await Signups().SetAsync(yoga, family, 2));

        await Signups().RemoveAsync(tour, family);
        Assert.Empty((await Signups().RosterAsync(tour))!.Rows);
    }

    /// <summary>Con gente apuntada, ni el cupo baja de los que van ni la fecha se sale de su estancia. Una reserva cancelada deja de contar.</summary>
    [Fact]
    public async Task Changing_the_activity_respects_who_is_going()
    {
        var activity = await ActivityAsync(capacity: 10);
        var family = await BookingAsync(paid: 500m);
        Assert.Null(await Signups().SetAsync(activity, family, 4));

        var draft = new ActivityDraft(activity, "Yoga de prueba", null, Date, new(9, 0), new(11, 0), null, 10, false, ActivityDraft.NoRepeat);
        Assert.Contains("4 personas", await Agenda().SaveAsync(draft with { Capacity = 3 }));
        Assert.Contains("deja fuera", await Agenda().SaveAsync(draft with { Date = Date.AddDays(20) }));
        Assert.Null(await Agenda().SaveAsync(draft with { Date = Date.AddDays(1), Capacity = 4 }));

        await using (var db = database.CreateContext())
            await db.Bookings.IgnoreQueryFilters().Where(b => b.Id == family).ExecuteUpdateAsync(s => s.SetProperty(b => b.Status, BookingStatus.Cancelled));

        var roster = (await Signups().RosterAsync(activity))!;
        Assert.Equal((0, 4), (roster.Taken, roster.Left));
        Assert.Contains("cancelada", Assert.Single(roster.Rows).Problem);
    }

    /// <summary>Sin permiso para editar Eventos no se apunta a nadie.</summary>
    [Fact]
    public async Task Without_permission_nobody_is_added()
    {
        var activity = await ActivityAsync(capacity: 10);
        var family = await BookingAsync(paid: 500m);

        await Assert.ThrowsAnyAsync<Exception>(() => Signups(TestGuard.Deny).SetAsync(activity, family, 1));
        Assert.Empty((await Signups().RosterAsync(activity))!.Rows);
    }

    private async Task<Guid> ActivityAsync(int? capacity, int start = 9)
    {
        var id = Guid.CreateVersion7();
        await using var db = database.CreateContext();
        db.ResortActivities.Add(new E.ResortActivity
        {
            Id = id, PropertyId = SeedIds.Property, Title = "Yoga de prueba", ActivityDate = Date, StartTime = new(start, 0), EndTime = new(start + 2, 0), Capacity = capacity
        });
        await db.SaveChangesAsync();
        _activities.Add(id);
        return id;
    }

    private async Task<Guid> BookingAsync(decimal paid)
    {
        await using var db = database.CreateContext();
        var units = await db.Units.IgnoreQueryFilters().Where(u => u.PropertyId == SeedIds.Property).OrderBy(u => u.Name).Select(u => u.Id).ToListAsync();
        var id = Guid.CreateVersion7();
        db.Bookings.Add(new E.Booking
        {
            Id = id, PropertyId = SeedIds.Property, UnitId = units[_bookings.Count], BookingCode = $"ACT-{Guid.NewGuid():N}"[..20], Source = BookingSource.Manual,
            CheckIn = Date.AddDays(-1), CheckOut = Date.AddDays(3), Adults = 3, Children = 1, Status = BookingStatus.Confirmed, Currency = "MXN",
            SubtotalAmount = 4000m, TotalAmount = 4000m, PaidAmount = paid, CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow
        });
        await db.SaveChangesAsync();
        _bookings.Add(id);
        return id;
    }

    private ActivitySignupService Signups(TestGuard? guard = null) => new(new Factory(database), guard ?? TestGuard.Allow,
        new SessionUser(new PrincipalAccessor(new HttpContextAccessor(), new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance)),
        TimeProvider.System);

    private AgendaService Agenda() => new(new Factory(database), new FixedProperty(), TestGuard.Allow, NullLogger<AgendaService>.Instance);

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
