using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Dashboard.Services;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Dashboard;

/// <summary>
/// El panel de inicio contra SQL Server. Cada prueba trabaja en un día lejano,
/// sin reservas de los datos de prueba, y borra lo que creó.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class DashboardServiceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private static readonly DateOnly Day = DateOnly.FromDateTime(DateTime.Now).AddDays(300);

    private readonly List<Guid> _bookings = [];
    private readonly List<Guid> _blocks = [];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.Bookings.Where(b => _bookings.Contains(b.Id)).ExecuteDeleteAsync();
        await db.ManualBlocks.Where(b => _blocks.Contains(b.Id)).ExecuteDeleteAsync();
    }

    /// <summary>
    /// Recepción ve quién llega, quién ya llegó, quién se va y qué unidad está
    /// fuera de servicio. Una salida no ocupa la noche; una llegada sí.
    /// </summary>
    [Fact]
    public async Task The_front_desk_shows_today_arrivals_departures_and_occupancy()
    {
        var units = await UnitsAsync();
        var expected = await BookAsync(units[0], Day, Day.AddDays(2), BookingStatus.Confirmed, paid: 0m);
        var arrived = await BookAsync(units[1], Day, Day.AddDays(1), BookingStatus.CheckedIn, paid: 1000m);
        var leaving = await BookAsync(units[2], Day.AddDays(-2), Day, BookingStatus.CheckedIn, paid: 1000m);
        var staying = await BookAsync(units[3], Day.AddDays(-1), Day.AddDays(1), BookingStatus.Pending, paid: 1000m);
        await BlockAsync(units[4], Day, Day.AddDays(1));

        var desk = (await Service(ModuleAccess.ViewBookings).GetAsync(Day)).FrontDesk!;

        Assert.Equal([expected, arrived], desk.Arrivals.Select(a => a.BookingId).Order());
        Assert.Equal(expected, desk.Arrivals.First().BookingId);
        Assert.Equal((false, true), (desk.Arrivals.Single(a => a.BookingId == expected).Done, desk.Arrivals.Single(a => a.BookingId == arrived).Done));
        Assert.Equal(leaving, desk.Departures.Single().BookingId);
        Assert.False(desk.Departures.Single().Done);
        Assert.Equal(3, desk.OccupiedTonight);
        Assert.Equal(6, desk.GuestsInHouse);
        Assert.Equal(1 + await MaintenanceUnitsAsync(), desk.OutOfService);
        Assert.Equal(1, desk.ArrivalsPending);
        Assert.Equal(2000m + 1000m + 1000m, desk.BalanceDue);
        Assert.Equal(units.Count, desk.SellableUnits);
        Assert.DoesNotContain(staying, desk.Arrivals.Concat(desk.Departures).Select(s => s.BookingId));
    }

    /// <summary>
    /// La semana cuenta las noches ocupadas, descuenta lo bloqueado y marca
    /// cuántos llegan cada día.
    /// </summary>
    [Fact]
    public async Task The_week_counts_occupied_and_sellable_nights()
    {
        var units = await UnitsAsync();
        await BookAsync(units[0], Day, Day.AddDays(2), BookingStatus.Confirmed, paid: 0m);
        await BookAsync(units[1], Day.AddDays(1), Day.AddDays(3), BookingStatus.Confirmed, paid: 0m);
        await BlockAsync(units[2], Day, Day.AddDays(1));

        var week = (await Service(ModuleAccess.ViewBookings).GetAsync(Day)).Week!;

        Assert.Equal(DashboardService.WeekNights, week.Count);
        Assert.Equal((Day, 1, units.Count - 1, 1), (week[0].Date, week[0].Occupied, week[0].Available, week[0].Arrivals));
        Assert.Equal((2, units.Count, 1), (week[1].Occupied, week[1].Available, week[1].Arrivals));
        Assert.Equal((0, 0), (week[3].Occupied, week[3].Arrivals));
    }

    /// <summary>
    /// Sin permiso de ningún módulo no sale ningún bloque, pero sí el nombre de
    /// la propiedad: la pantalla explica por qué está vacía.
    /// </summary>
    [Fact]
    public async Task Without_permissions_no_block_is_returned()
    {
        var snapshot = await Service().GetAsync(Day);

        Assert.True(snapshot.HasProperty);
        Assert.True(snapshot.IsEmpty);
        Assert.Null(snapshot.Week);
    }

    /// <summary>Sin propiedad en la sesión, el panel no consulta nada.</summary>
    [Fact]
    public async Task Without_a_property_the_dashboard_is_empty()
    {
        var snapshot = await Service([ModuleAccess.ViewBookings], propertyId: null).GetAsync(Day);

        Assert.False(snapshot.HasProperty);
        Assert.Null(snapshot.FrontDesk);
    }

    /// <summary>
    /// Un módulo que falla no tumba el panel: su tarjeta no sale y las demás sí.
    /// </summary>
    [Fact]
    public async Task A_failing_block_does_not_take_the_dashboard_down()
    {
        var snapshot = await Service(ModuleAccess.ViewBookings, ModuleAccess.ViewLuggage).GetAsync(Day);

        Assert.NotNull(snapshot.FrontDesk);
        Assert.Null(snapshot.Luggage);
    }

    /// <summary>Con permiso de Reportes, el mes en curso sale de los mismos números que Reportes.</summary>
    [Fact]
    public async Task Revenue_comes_from_the_reporting_service()
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var snapshot = await Service(ModuleAccess.ViewReports).GetAsync(today);

        await using var db = database.CreateContext();
        var report = await new ReportingService(db).BuildAsync(new() { Period = AuraStay.Web.Features.Hospitality.Reporting.Models.ReportPeriod.ThisMonth }, today);

        Assert.NotNull(snapshot.Revenue);
        Assert.Equal(report.Kpis.Revenue, snapshot.Revenue.MonthToDate);
        Assert.Null(snapshot.FrontDesk);
    }

    private DashboardService Service(params string[] allowed) => Service(allowed, SeedIds.Property);

    private DashboardService Service(string[] allowed, Guid? propertyId)
    {
        var identity = new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString())], "test");
        var http = new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(identity) } };
        var principal = new PrincipalAccessor(http, new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);

        var services = new ServiceCollection()
            .AddScoped(_ => database.CreateContext())
            .AddScoped<ReportingService>()
            .BuildServiceProvider();

        return new DashboardService(new Factory(database), new Tenant(propertyId), principal,
            new Authorization(allowed), TimeProvider.System, services, NullLogger<DashboardService>.Instance);
    }

    private async Task<List<Guid>> UnitsAsync()
    {
        await using var db = database.CreateContext();
        return await db.Units
            .Where(u => u.PropertyId == SeedIds.Property && !u.IsDeleted && u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => u.Id)
            .ToListAsync();
    }

    private async Task<int> MaintenanceUnitsAsync()
    {
        await using var db = database.CreateContext();
        return await db.Units.CountAsync(u => u.PropertyId == SeedIds.Property && !u.IsDeleted && u.Status == UnitStatus.Maintenance);
    }

    private async Task<Guid> BookAsync(Guid unitId, DateOnly checkIn, DateOnly checkOut, BookingStatus status, decimal paid)
    {
        await using var db = database.CreateContext();
        var now = DateTime.UtcNow;
        var booking = new E.Booking
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unitId,
            BookingCode = $"DSH-{Guid.NewGuid():N}"[..20],
            Source = BookingSource.Manual,
            CheckIn = checkIn,
            CheckOut = checkOut,
            Adults = 2,
            Status = status,
            Currency = "MXN",
            SubtotalAmount = 2000m,
            TotalAmount = 2000m,
            PaidAmount = paid,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Bookings.Add(booking);
        await db.SaveChangesAsync();
        _bookings.Add(booking.Id);
        return booking.Id;
    }

    private async Task BlockAsync(Guid unitId, DateOnly start, DateOnly end)
    {
        await using var db = database.CreateContext();
        var block = new E.ManualBlock
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unitId,
            StartDate = start,
            EndDate = end,
            Reason = BlockKind.Maintenance,
            CreatedByUserId = SeedIds.Management,
            CreatedAtUtc = DateTime.UtcNow
        };

        db.ManualBlocks.Add(block);
        await db.SaveChangesAsync();
        _blocks.Add(block.Id);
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

    private sealed class Authorization(string[] allowed) : IAuthorizationService
    {
        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, IEnumerable<IAuthorizationRequirement> requirements) =>
            Task.FromResult(AuthorizationResult.Failed());

        public Task<AuthorizationResult> AuthorizeAsync(ClaimsPrincipal user, object? resource, string policyName) =>
            Task.FromResult(allowed.Contains(policyName) ? AuthorizationResult.Success() : AuthorizationResult.Failed());
    }
}
