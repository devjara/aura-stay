using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using AuraStay.Web.Features.Hospitality.Supplies.Services;
using AuraStay.Web.Features.Luggage.Storage.Services;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Dashboard.Services;

/// <summary>
/// El panel de inicio: junta en una lectura lo que cada módulo ya sabe del día,
/// y solo los bloques que el usuario puede ver.
/// </summary>
public sealed class DashboardService(
    IDbContextFactory<AppDbContext> factory,
    ITenantContext tenant,
    PrincipalAccessor principal,
    IAuthorizationService authorization,
    TimeProvider clock,
    IServiceProvider services,
    ILogger<DashboardService> log)
{
    public const int WeekNights = 7;
    public const int LatestAlerts = 5;
    public const int SupplyAlerts = 5;

    private static readonly BookingStatus[] Occupying =
        [BookingStatus.Pending, BookingStatus.Confirmed, BookingStatus.CheckedIn, BookingStatus.CheckedOut];

    /// <summary>El día de hoy en el reloj del servidor, el mismo que usan Reportes y Caja.</summary>
    public DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>
    /// El panel del día. Los bloques van uno tras otro y no en paralelo: comparten
    /// el contexto del circuito, que no admite dos consultas a la vez.
    /// </summary>
    public async Task<DashboardSnapshot> GetAsync(DateOnly? day = null, CancellationToken ct = default)
    {
        var date = day ?? Today;

        if (tenant.PropertyId is not { } propertyId)
            return DashboardSnapshot.NoProperty(date);

        await using var db = await factory.CreateDbContextAsync(ct);

        var property = await db.Properties.AsNoTracking()
            .Where(p => p.Id == propertyId)
            .Select(p => new { p.Name, p.DefaultCurrency, p.CheckInTime, p.CheckOutTime })
            .FirstOrDefaultAsync(ct);

        if (property is null)
            return DashboardSnapshot.NoProperty(date);

        var bookings = await CanAsync(ModuleAccess.ViewBookings);

        return new DashboardSnapshot(
            date,
            property.Name,
            property.DefaultCurrency,
            bookings ? await FrontDeskAsync(db, propertyId, date, property.CheckInTime, property.CheckOutTime, ct) : null,
            bookings ? await WeekAsync(db, propertyId, date, ct) : null,
            await CanAsync(ModuleAccess.ViewReports) ? await SafeAsync("ingresos", () => RevenueAsync(date, ct)) : null,
            await CanAsync(ModuleAccess.ViewNotifications) ? await SafeAsync("avisos", () => AlertsAsync(ct)) : null,
            bookings ? await GuestCareAsync(db, propertyId, ct) : null,
            await CanAsync(ModuleAccess.ViewLuggage) ? await SafeAsync("equipaje", () => LuggageAsync(db, propertyId, ct)) : null,
            await CanAsync(ModuleAccess.ViewUnits) ? await SafeAsync("insumos", () => SuppliesAsync(ct)) : null,
            await CanAsync(ModuleAccess.ViewPayments) ? await SafeAsync("caja", () => CashAsync(ct)) : null);
    }

    private async Task<bool> CanAsync(string policy) =>
        principal.Current is { } user && (await authorization.AuthorizeAsync(user, policy)).Succeeded;

    /// <summary>
    /// Un bloque que falla no tumba el panel: se registra y la tarjeta no sale.
    /// </summary>
    private async Task<T?> SafeAsync<T>(string block, Func<Task<T>> read) where T : class
    {
        try
        {
            return await read();
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            log.LogError(ex, "El panel de inicio no pudo leer el bloque de {Block}.", block);
            return null;
        }
    }

    private static async Task<DashboardFrontDesk> FrontDeskAsync(
        AppDbContext db, Guid propertyId, DateOnly day, TimeOnly houseCheckIn, TimeOnly houseCheckOut, CancellationToken ct)
    {
        var units = await db.Units.AsNoTracking().Where(u => u.PropertyId == propertyId)
            .Where(u => !u.IsDeleted && u.Status != UnitStatus.Inactive)
            .Select(u => new { u.Id, u.Status })
            .ToListAsync(ct);

        var blocked = await db.ManualBlocks.AsNoTracking().Where(b => b.PropertyId == propertyId && b.ReleasedAtUtc == null)
            .Where(b => b.StartDate <= day && b.EndDate > day)
            .Select(b => b.UnitId)
            .Distinct()
            .ToListAsync(ct);

        var outOfService = units
            .Where(u => u.Status == UnitStatus.Maintenance || blocked.Contains(u.Id))
            .Select(u => u.Id)
            .ToHashSet();

        var rows = await db.Bookings.AsNoTracking().Where(b => b.PropertyId == propertyId)
            .Where(b => Occupying.Contains(b.Status) && b.CheckIn <= day && b.CheckOut >= day)
            .Select(b => new StayRow(
                b.Id,
                b.BookingCode,
                b.UnitId,
                b.Unit!.Name,
                b.Guest != null ? b.Guest.FirstName : null,
                b.Guest != null ? b.Guest.LastName : null,
                b.Status,
                b.CheckIn,
                b.CheckOut,
                b.CheckInTime,
                b.CheckOutTime,
                b.Adults,
                b.Children,
                b.TotalAmount,
                b.PaidAmount,
                b.SpecialRequests))
            .ToListAsync(ct);

        var tonight = rows
            .Where(r => r.CheckIn <= day && r.CheckOut > day && r.Status != BookingStatus.CheckedOut)
            .ToList();

        static DashboardStay Stay(StayRow r, TimeOnly time, bool done) => new(
            r.Id, r.BookingCode, GuestName(r.First, r.Last), r.UnitName, r.Status,
            r.Adults, r.Children, Math.Max(0m, r.TotalAmount - r.PaidAmount), time,
            string.IsNullOrWhiteSpace(r.SpecialRequests) ? null : r.SpecialRequests.Trim(), done);

        var arrivals = rows
            .Where(r => r.CheckIn == day)
            .Select(r => Stay(r, r.CheckInTime ?? houseCheckIn,
                r.Status is BookingStatus.CheckedIn or BookingStatus.CheckedOut))
            .OrderBy(s => s.Done).ThenBy(s => s.Time).ThenBy(s => s.UnitName)
            .ToList();

        var departures = rows
            .Where(r => r.CheckOut == day)
            .Select(r => Stay(r, r.CheckOutTime ?? houseCheckOut, r.Status == BookingStatus.CheckedOut))
            .OrderBy(s => s.Done).ThenBy(s => s.Time).ThenBy(s => s.UnitName)
            .ToList();

        return new DashboardFrontDesk(
            SellableUnits: units.Count(u => u.Status == UnitStatus.Active),
            OccupiedTonight: tonight.Select(r => r.UnitId).Distinct().Count(),
            OutOfService: outOfService.Count,
            GuestsInHouse: tonight.Sum(r => r.Adults + r.Children),
            Arrivals: arrivals,
            Departures: departures);
    }

    /// <summary>
    /// Las siete noches desde hoy. Disponible es lo que se puede vender esa noche:
    /// las unidades activas menos las bloqueadas o en mantenimiento.
    /// </summary>
    private static async Task<IReadOnlyList<DashboardNight>> WeekAsync(AppDbContext db, Guid propertyId, DateOnly day, CancellationToken ct)
    {
        var end = day.AddDays(WeekNights);

        var units = await db.Units.AsNoTracking().Where(u => u.PropertyId == propertyId)
            .Where(u => !u.IsDeleted && u.Status == UnitStatus.Active)
            .Select(u => u.Id)
            .ToListAsync(ct);

        var blocks = await db.ManualBlocks.AsNoTracking().Where(b => b.PropertyId == propertyId && b.ReleasedAtUtc == null)
            .Where(b => b.StartDate < end && b.EndDate > day)
            .Select(b => new { b.UnitId, b.StartDate, b.EndDate })
            .ToListAsync(ct);

        var stays = await db.Bookings.AsNoTracking().Where(b => b.PropertyId == propertyId)
            .Where(b => Occupying.Contains(b.Status) && b.CheckIn < end && b.CheckOut > day)
            .Select(b => new { b.UnitId, b.CheckIn, b.CheckOut, b.Status })
            .ToListAsync(ct);

        return
        [
            .. Enumerable.Range(0, WeekNights).Select(offset =>
            {
                var night = day.AddDays(offset);
                var closed = blocks.Where(b => b.StartDate <= night && b.EndDate > night).Select(b => b.UnitId).ToHashSet();
                var occupied = stays.Where(s => s.CheckIn <= night && s.CheckOut > night).Select(s => s.UnitId).ToHashSet();

                return new DashboardNight(
                    night,
                    occupied.Count,
                    Math.Max(occupied.Count, units.Count(u => !closed.Contains(u))),
                    stays.Count(s => s.CheckIn == night && s.Status != BookingStatus.CheckedOut));
            })
        ];
    }

    private async Task<DashboardRevenue> RevenueAsync(DateOnly day, CancellationToken ct)
    {
        var report = await services.GetRequiredService<ReportingService>()
            .BuildAsync(new ReportFilter { Period = ReportPeriod.ThisMonth }, day, ct);
        var k = report.Kpis;

        return new DashboardRevenue(k.Revenue, k.PreviousRevenue, k.DeltaPct, k.OccupancyPct, k.Adr, k.RevPar);
    }

    private async Task<DashboardAlerts> AlertsAsync(CancellationToken ct)
    {
        var (latest, unread) = await services.GetRequiredService<NotificationCenterService>()
            .GetBellAsync(LatestAlerts, ct: ct);

        return new DashboardAlerts(unread, latest);
    }

    private static async Task<DashboardGuestCare> GuestCareAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        var unread = await db.GuestConversations.AsNoTracking().Where(c => c.PropertyId == propertyId)
            .CountAsync(c => c.Messages.Any(m => m.Author == ChatAuthor.Guest
                && (c.StaffReadAtUtc == null || m.SentAtUtc > c.StaffReadAtUtc)), ct);

        var active = await db.ServiceOrders.AsNoTracking().Where(o => o.PropertyId == propertyId)
            .CountAsync(o => o.State == ServiceOrderState.Received || o.State == ServiceOrderState.InProgress, ct);

        return new DashboardGuestCare(unread, active);
    }

    private async Task<DashboardLuggage> LuggageAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        var kpis = await services.GetRequiredService<LuggageService>().KpisAsync(ct);

        var lostOpen = await db.LostItems.AsNoTracking().Where(i => i.PropertyId == propertyId)
            .CountAsync(i => i.ClaimedAtUtc == null && i.DisposedAtUtc == null, ct);

        return new DashboardLuggage(kpis.ActiveTickets, kpis.PiecesInStorage, kpis.OverdueTickets, lostOpen);
    }

    private async Task<DashboardSupplies> SuppliesAsync(CancellationToken ct)
    {
        var snapshot = await services.GetRequiredService<SupplyService>().GetSnapshotAsync(ct);

        var alerts = snapshot.Items
            .Where(i => i.Active && i.Low)
            .OrderByDescending(i => i.Exhausted)
            .ThenBy(i => i.Minimum == 0 ? 1m : i.Stock / i.Minimum)
            .ThenBy(i => i.Name)
            .Take(SupplyAlerts)
            .Select(i => new DashboardSupplyAlert(i.Name, i.Stock, i.Minimum, i.Exhausted))
            .ToList();

        return new DashboardSupplies(snapshot.Kpis.LowItems, snapshot.Kpis.ExhaustedItems, alerts);
    }

    private async Task<DashboardCash> CashAsync(CancellationToken ct)
    {
        var active = (await services.GetRequiredService<CashShiftService>().GetSnapshotAsync(ct)).Active;

        return active is null
            ? new DashboardCash(false, null, null, null, 0m)
            : new DashboardCash(true, active.Code, active.OpenedBy.Name, active.OpenedBy.At, active.ExpectedCash);
    }

    private sealed record StayRow(
        Guid Id, string BookingCode, Guid UnitId, string UnitName, string? First, string? Last,
        BookingStatus Status, DateOnly CheckIn, DateOnly CheckOut, TimeOnly? CheckInTime, TimeOnly? CheckOutTime,
        int Adults, int Children, decimal TotalAmount, decimal PaidAmount, string? SpecialRequests);

    private static string GuestName(string? first, string? last)
    {
        var name = $"{first} {last}".Trim();
        return name.Length == 0 ? "Sin huésped registrado" : name;
    }
}
