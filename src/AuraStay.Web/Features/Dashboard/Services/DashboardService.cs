using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using AuraStay.Web.Features.Hospitality.Supplies.Models;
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
    public const int LatestAlerts = 10;
    public const int SupplyAlerts = 10;
    public const int UpcomingTables = 10;
    public const int UpcomingEventsDays = 30;
    public const int UpcomingEvents = 5;
    public const int NextMonthDays = 30;
    public const int TrendDays = 7;
    public const int TrendWeeks = 6;
    public const int AreaDetails = 10;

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
            await CanAsync(ModuleAccess.ViewSupplies) ? await SafeAsync("insumos", () => SuppliesAsync(db, propertyId, ct)) : null,
            await CanAsync(ModuleAccess.ViewPayments) ? await SafeAsync("caja", () => CashAsync(ct)) : null,
            await CanAsync(ModuleAccess.ViewPayments) ? await SafeAsync("cobros", () => CollectionsAsync(db, propertyId, date, ct)) : null,
            bookings ? await SafeAsync("ventas", () => SalesAsync(db, propertyId, date, ct)) : null,
            await CanAsync(ModuleAccess.ViewRestaurant) ? await SafeAsync("restaurante", () => RestaurantAsync(db, propertyId, date, ct)) : null,
            await CanAsync(ModuleAccess.ViewEvents) ? await SafeAsync("eventos", () => EventsAsync(db, propertyId, date, ct)) : null,
            await CanAsync(ModuleAccess.ViewReports) ? await SafeAsync("metas", () => TeamAsync(date, ct)) : null,
            await CanAsync(ModuleAccess.ViewLostProperty) ? await SafeAsync("objetos perdidos", () => LostPropertyAsync(db, propertyId, ct)) : null);
    }

    /// <summary>Las vistas del panel que el usuario de la sesión puede abrir, en orden.</summary>
    public async Task<IReadOnlyList<DashboardView>> ViewsAsync() =>
        DashboardViews.Available(
            await CanAsync(ModuleAccess.ViewReports),
            await CanAsync(ModuleAccess.ViewBookings),
            await CanAsync(ModuleAccess.ViewRestaurant),
            await CanAsync(ModuleAccess.ViewCleaning));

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
            .OrderBy(s => s.Done).ThenByDescending(s => s.Status == BookingStatus.Pending).ThenByDescending(s => s.Balance > 0m).ThenBy(s => s.Time).ThenBy(s => s.UnitName)
            .ToList();

        var departures = rows
            .Where(r => r.CheckOut == day)
            .Select(r => Stay(r, r.CheckOutTime ?? houseCheckOut, r.Status == BookingStatus.CheckedOut))
            .OrderBy(s => s.Done).ThenByDescending(s => s.Status == BookingStatus.Pending).ThenByDescending(s => s.Balance > 0m).ThenBy(s => s.Time).ThenBy(s => s.UnitName)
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

        var buckets = report.Buckets;
        var topUnit = report.Units.Where(u => u.Revenue > 0).MaxBy(u => u.Revenue);
        var topChannel = report.Channels.Where(c => c.Revenue > 0).MaxBy(c => c.Revenue);

        return new DashboardRevenue(k.Revenue, k.PreviousRevenue, k.DeltaPct, k.OccupancyPct, k.Adr, k.RevPar,
            k.NightsSold, k.NightsAvailable, k.DirectPct, k.CommissionSaved, buckets.Sum(b => b.Addons),
            [.. buckets.Select((b, i) => new DashboardPoint(b.Hint, b.Total, i == buckets.Count - 1))],
            report.Bucket != BucketSize.Daily,
            topUnit?.UnitName, topUnit?.Revenue ?? 0m, topChannel?.Label, topChannel?.Pct ?? 0);
    }

    private async Task<DashboardAlerts> AlertsAsync(CancellationToken ct)
    {
        var (latest, unread) = await services.GetRequiredService<NotificationCenterService>()
            .GetBellAsync(LatestAlerts, ct: ct, without: AuraStay.Web.Features.Restaurant.TableService.Services.TableAlerts.Events);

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

        var now = clock.GetUtcNow().UtcDateTime;
        var overdueSince = now.AddHours(-24);
        var tickets = await (
            from t in db.LuggageTickets.AsNoTracking()
            join rack in db.StorageRacks.AsNoTracking() on t.StorageRackId equals rack.Id
            where t.PropertyId == propertyId && t.DeliveredAtUtc == null
            orderby t.ReceivedAtUtc < overdueSince descending, t.ReceivedAtUtc descending
            select new { t.Id, t.Code, t.GuestName, Rack = rack.Area + " · " + rack.Name, Pieces = t.Pieces.Count, t.ReceivedAtUtc })
            .Take(AreaDetails)
            .ToListAsync(ct);

        return new DashboardLuggage(kpis.ActiveTickets, kpis.PiecesInStorage, kpis.OverdueTickets,
            [.. tickets.Select(t => new DashboardLuggageTicket(t.Id, t.Code, t.GuestName, t.Rack, t.Pieces,
                new DateTimeOffset(DateTime.SpecifyKind(t.ReceivedAtUtc, DateTimeKind.Utc)), now - t.ReceivedAtUtc > TimeSpan.FromHours(24)))]);
    }

    private static async Task<DashboardLostProperty> LostPropertyAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        var open = await db.LostItems.AsNoTracking().Where(i => i.PropertyId == propertyId)
            .CountAsync(i => i.ClaimedAtUtc == null && i.DisposedAtUtc == null, ct);

        var lost = await db.LostItems.AsNoTracking().Where(i => i.PropertyId == propertyId)
            .Where(i => i.ClaimedAtUtc == null && i.DisposedAtUtc == null)
            .OrderByDescending(i => i.IsHighValue)
            .ThenByDescending(i => i.FoundAtUtc)
            .Take(AreaDetails)
            .Select(i => new { i.Id, i.Code, i.Description, i.Area, i.FoundBy, i.FoundAtUtc, i.IsHighValue })
            .ToListAsync(ct);

        var oldest = await db.LostItems.AsNoTracking().Where(i => i.PropertyId == propertyId)
            .Where(i => i.ClaimedAtUtc == null && i.DisposedAtUtc == null)
            .MinAsync(i => (DateTime?)i.FoundAtUtc, ct);

        return new DashboardLostProperty(open,
            [.. lost.Select(i => new DashboardLostItem(i.Id, i.Code, i.Description, i.Area, i.FoundBy,
                new DateTimeOffset(DateTime.SpecifyKind(i.FoundAtUtc, DateTimeKind.Utc)), i.IsHighValue))],
            oldest is { } at ? new DateTimeOffset(DateTime.SpecifyKind(at, DateTimeKind.Utc)) : null);
    }

    private async Task<DashboardSupplies> SuppliesAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        var snapshot = await services.GetRequiredService<SupplyService>().GetSnapshotAsync(ct);

        var low = snapshot.Items
            .Where(i => i.Active && i.Low)
            .OrderByDescending(i => i.Exhausted)
            .ThenBy(i => i.Minimum == 0 ? 1m : i.Stock / i.Minimum)
            .ThenBy(i => i.Name)
            .Take(SupplyAlerts)
            .ToList();

        var ids = low.Select(i => i.Id).ToList();
        var lastBy = (await db.SupplyMovements.AsNoTracking()
                .Where(m => m.PropertyId == propertyId && ids.Contains(m.SupplyItemId))
                .Select(m => new { m.SupplyItemId, m.AtUtc, m.StaffName })
                .ToListAsync(ct))
            .GroupBy(m => m.SupplyItemId)
            .ToDictionary(g => g.Key, g => g.OrderByDescending(m => m.AtUtc).First().StaffName);

        var alerts = low
            .Select(i => new DashboardSupplyAlert(i.Name, i.Stock, i.Minimum, i.Exhausted,
                i.Category.Name, SupplyLabels.Location(i.Location), SupplyLabels.Unit(i.Unit),
                lastBy.TryGetValue(i.Id, out var staff) && !string.IsNullOrWhiteSpace(staff) ? staff : null))
            .ToList();

        return new DashboardSupplies(snapshot.Kpis.LowItems, snapshot.Kpis.ExhaustedItems, alerts);
    }

    /// <summary>
    /// Los últimos días, del más antiguo a hoy, con el valor que dé cada uno.
    /// Sirve a las mini gráficas: un día sin movimiento vale cero, no desaparece.
    /// </summary>
    private static List<DashboardPoint> Days(DateOnly day, int count, Func<DateOnly, decimal> value) =>
    [
        .. Enumerable.Range(0, count).Select(offset =>
        {
            var date = day.AddDays(offset - count + 1);
            return new DashboardPoint(date.ToString("ddd d", DashboardText.Spanish), value(date), date == day);
        })
    ];

    private DateOnly LocalDay(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), clock.LocalTimeZone));

    private async Task<DashboardCash> CashAsync(CancellationToken ct)
    {
        var active = (await services.GetRequiredService<CashShiftService>().GetSnapshotAsync(ct)).Active;

        return active is null
            ? new DashboardCash(false, null, null, null, 0m)
            : new DashboardCash(true, active.Code, active.OpenedBy.Name, active.OpenedBy.At, active.IsBlind ? null : active.ExpectedCash);
    }

    /// <summary>
    /// El instante UTC en que empieza un día del reloj local, para comparar con
    /// las columnas en UTC.
    /// </summary>
    private DateTime StartUtc(DateOnly day) =>
        TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), clock.LocalTimeZone);

    private async Task<DashboardCollections> CollectionsAsync(AppDbContext db, Guid propertyId, DateOnly day, CancellationToken ct)
    {
        var from = StartUtc(day.AddDays(-1));
        var midnight = StartUtc(day);
        var to = StartUtc(day.AddDays(1));

        var rows = await db.Payments.AsNoTracking().Where(p => p.PropertyId == propertyId && p.PaymentType != PaymentType.Tip)
            .Where(p => p.PaidAtUtc >= from && p.PaidAtUtc < to)
            .Select(p => new { p.Provider, p.PaymentType, p.Status, p.Amount, p.PaidAtUtc })
            .ToListAsync(ct);

        static decimal Signed(PaymentType type, decimal amount) => type == PaymentType.Refund ? -amount : amount;

        var settledToday = rows.Where(r => r.PaidAtUtc >= midnight && (r.Status is PaymentStatus.Succeeded or PaymentStatus.Refunded)).ToList();
        var settledYesterday = rows.Where(r => r.PaidAtUtc < midnight && (r.Status is PaymentStatus.Succeeded or PaymentStatus.Refunded));

        var byMethod = settledToday
            .GroupBy(r => r.Provider)
            .Select(g => new DashboardMethodTotal(g.Key, g.Sum(r => Signed(r.PaymentType, r.Amount)), g.Count(r => r.PaymentType != PaymentType.Refund)))
            .OrderByDescending(m => m.Net)
            .ToList();

        var owing = new[] { BookingStatus.Pending, BookingStatus.Confirmed, BookingStatus.CheckedIn };
        var balances = await db.Bookings.AsNoTracking().Where(b => b.PropertyId == propertyId)
            .Where(b => owing.Contains(b.Status) && b.TotalAmount > b.PaidAmount)
            .Select(b => new { b.CheckIn, Balance = b.TotalAmount - b.PaidAmount })
            .ToListAsync(ct);
        var outstanding = balances.Sum(b => b.Balance);
        var aging = balances
            .GroupBy(b => Span(b.CheckIn, day))
            .ToDictionary(g => g.Key, g => new DashboardAgingBucket(g.Key, g.Sum(b => b.Balance), g.Count()));

        var pending = await db.Payments.AsNoTracking().Where(p => p.PropertyId == propertyId)
            .CountAsync(p => p.Status == PaymentStatus.Pending, ct);

        var weekStart = StartUtc(day.AddDays(1 - TrendDays));
        var week = (await db.Payments.AsNoTracking().Where(p => p.PropertyId == propertyId && p.PaymentType != PaymentType.Tip)
                .Where(p => (p.Status == PaymentStatus.Succeeded || p.Status == PaymentStatus.Refunded) && p.PaidAtUtc >= weekStart && p.PaidAtUtc < to)
                .Select(p => new { p.PaymentType, p.Amount, p.PaidAtUtc })
                .ToListAsync(ct))
            .GroupBy(p => LocalDay(p.PaidAtUtc))
            .ToDictionary(g => g.Key, g => g.Sum(p => Signed(p.PaymentType, p.Amount)));

        return new DashboardCollections(
            settledToday.Sum(r => Signed(r.PaymentType, r.Amount)),
            settledYesterday.Sum(r => Signed(r.PaymentType, r.Amount)),
            byMethod,
            outstanding,
            pending,
            rows.Count(r => r.PaidAtUtc >= midnight && r.Status == PaymentStatus.Failed),
            Days(day, TrendDays, d => week.GetValueOrDefault(d)),
            [.. Enum.GetValues<DashboardAgingSpan>().Select(s => aging.GetValueOrDefault(s) ?? new DashboardAgingBucket(s, 0m, 0))]);
    }

    /// <summary>
    /// El tramo de una reserva con saldo según su llegada: ya pasó (huésped en
    /// casa o llegada sin cobrar), hoy, en una semana, en un mes o después.
    /// </summary>
    public static DashboardAgingSpan Span(DateOnly checkIn, DateOnly today) => (checkIn.DayNumber - today.DayNumber) switch
    {
        < 0 => DashboardAgingSpan.Overdue,
        0 => DashboardAgingSpan.Today,
        <= 7 => DashboardAgingSpan.NextWeek,
        <= 30 => DashboardAgingSpan.NextMonth,
        _ => DashboardAgingSpan.Later
    };

    private async Task<DashboardSales> SalesAsync(AppDbContext db, Guid propertyId, DateOnly day, CancellationToken ct)
    {
        var from = StartUtc(day);
        var to = StartUtc(day.AddDays(1));

        var created = await db.Bookings.AsNoTracking().Where(b => b.PropertyId == propertyId)
            .Where(b => b.CreatedAtUtc >= from && b.CreatedAtUtc < to && b.Status != BookingStatus.Cancelled)
            .Select(b => new { b.Source, b.TotalAmount })
            .ToListAsync(ct);

        var cancellations = await db.BookingStatusHistory.AsNoTracking()
            .Where(h => h.ToStatus == BookingStatus.Cancelled && h.ChangedAtUtc >= from && h.ChangedAtUtc < to)
            .Where(h => db.Bookings.Any(b => b.Id == h.BookingId && b.PropertyId == propertyId))
            .Select(h => h.BookingId)
            .Distinct()
            .CountAsync(ct);

        var weekEnd = day.AddDays(WeekNights);
        var unconfirmed = await db.Bookings.AsNoTracking().Where(b => b.PropertyId == propertyId)
            .CountAsync(b => b.Status == BookingStatus.Pending && b.CheckIn >= day && b.CheckIn < weekEnd, ct);

        var monthEnd = day.AddDays(NextMonthDays);
        var onTheBooks = await db.Bookings.AsNoTracking().Where(b => b.PropertyId == propertyId)
            .Where(b => (b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed) && b.CheckIn > day && b.CheckIn <= monthEnd)
            .SumAsync(b => b.TotalAmount, ct);

        var bySource = created
            .GroupBy(b => b.Source)
            .Select(g => new DashboardSourceCount(g.Key, g.Count(), g.Sum(b => b.TotalAmount)))
            .OrderByDescending(s => s.Count)
            .ToList();

        var weekStart = StartUtc(day.AddDays(1 - TrendDays));
        var sold = (await db.Bookings.AsNoTracking().Where(b => b.PropertyId == propertyId)
                .Where(b => b.CreatedAtUtc >= weekStart && b.CreatedAtUtc < to && b.Status != BookingStatus.Cancelled)
                .Select(b => new { b.CreatedAtUtc, b.TotalAmount })
                .ToListAsync(ct))
            .GroupBy(b => LocalDay(b.CreatedAtUtc))
            .ToDictionary(g => g.Key, g => g.Sum(b => b.TotalAmount));

        return new DashboardSales(created.Count, created.Sum(b => b.TotalAmount), cancellations, bySource, unconfirmed, onTheBooks,
            Days(day, TrendDays, d => sold.GetValueOrDefault(d)));
    }

    private static async Task<DashboardRestaurant> RestaurantAsync(AppDbContext db, Guid propertyId, DateOnly day, CancellationToken ct)
    {
        var rows = await (
            from r in db.RestaurantReservations.AsNoTracking()
            join place in db.Restaurants.AsNoTracking() on r.RestaurantId equals place.Id
            where place.PropertyId == propertyId && r.ReservationDate == day && r.Status != TableStatus.Waiting && r.JoinedIntoId == null
            orderby r.TimeSlot, r.GuestName
            select new DashboardTable(r.Id, place.Name, r.TimeSlot, r.GuestName, r.PartySize, r.Status, r.BookingId != null, r.DietaryNotes))
            .ToListAsync(ct);

        var live = rows.Where(r => r.Status is not (TableStatus.Cancelled or TableStatus.NoShow)).ToList();

        return new DashboardRestaurant(
            live.Count,
            live.Sum(r => r.PartySize),
            rows.Count(r => r.Status == TableStatus.Seated),
            rows.Count(r => r.Status == TableStatus.Pending),
            rows.Count(r => r.Status == TableStatus.NoShow),
            rows.Count(r => r.Status == TableStatus.Cancelled),
            live.Where(r => r.Status is not (TableStatus.Seated or TableStatus.Released)).OrderByDescending(r => r.Status == TableStatus.Pending).ThenBy(r => r.Time).Take(UpcomingTables).ToList());
    }

    private async Task<DashboardEvents> EventsAsync(AppDbContext db, Guid propertyId, DateOnly day, CancellationToken ct)
    {
        var activities = await db.ResortActivities.AsNoTracking().Where(a => a.PropertyId == propertyId)
            .Where(a => a.ActivityDate == day)
            .OrderBy(a => a.StartTime)
            .Select(a => new DashboardActivity(a.Id, a.Title, a.StartTime, a.EndTime, a.Location, a.Capacity, a.IsPublished))
            .ToListAsync(ct);

        var inquiries = await db.PrivateEventInquiries.AsNoTracking().Where(i => i.PropertyId == propertyId)
            .GroupBy(i => i.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        var horizon = day.AddDays(UpcomingEventsDays);
        var upcoming = await db.PrivateEventInquiries.AsNoTracking().Where(i => i.PropertyId == propertyId)
            .Where(i => i.Status == InquiryStatus.Confirmed && i.DesiredDate >= day && i.DesiredDate <= horizon)
            .OrderBy(i => i.DesiredDate)
            .Take(UpcomingEvents)
            .Select(i => new DashboardPrivateEvent(i.Id, i.Title, i.EventType, i.DesiredDate, i.EstimatedGuests, i.ClientName))
            .ToListAsync(ct);

        var firstWeek = day.AddDays(-7 * (TrendWeeks - 1) - ((int)day.DayOfWeek + 6) % 7);
        var since = StartUtc(firstWeek);
        var received = (await db.PrivateEventInquiries.AsNoTracking().Where(i => i.PropertyId == propertyId)
                .Where(i => i.CreatedAtUtc >= since)
                .Select(i => i.CreatedAtUtc)
                .ToListAsync(ct))
            .Select(LocalDay)
            .ToList();

        var weeks = Enumerable.Range(0, TrendWeeks).Select(w =>
        {
            var start = firstWeek.AddDays(7 * w);
            var end = start.AddDays(7);
            return new DashboardPoint($"Semana del {start.ToString("d MMM", DashboardText.Spanish)}",
                received.Count(d => d >= start && d < end), day >= start && day < end);
        }).ToList();

        return new DashboardEvents(
            activities,
            inquiries.FirstOrDefault(i => i.Status == InquiryStatus.New)?.Count ?? 0,
            inquiries.FirstOrDefault(i => i.Status == InquiryStatus.InReview)?.Count ?? 0,
            upcoming,
            weeks);
    }

    /// <summary>
    /// Las metas del mes, leídas por el servicio de Metas del personal para que
    /// el promedio y el estado sean los mismos que en su pantalla.
    /// </summary>
    private async Task<DashboardTeam> TeamAsync(DateOnly day, CancellationToken ct)
    {
        var goalsService = services.GetRequiredService<StaffGoalService>();
        var month = new DateOnly(day.Year, day.Month, 1);
        var members = await goalsService.MembersAsync(ct);
        var goals = (await goalsService.GoalsAsync(month, ct)).Where(g => g.ActiveIn(month)).ToList();

        var people = members
            .Select(m => new { Member = m, Goals = goals.Where(g => g.MemberId == m.Id).ToList() })
            .Where(x => x.Goals.Count > 0)
            .Select(x => new DashboardTeamMember(
                x.Member.Id, x.Member.Name, x.Member.AreaLabel, x.Member.Role, x.Goals.Count,
                x.Goals.Count(g => g.Status == GoalStatus.Achieved), Math.Round(TeamGoalRules.Average(x.Goals), 1)))
            .OrderBy(m => m.Average)
            .ThenBy(m => m.Name)
            .ToList();

        var names = members.ToDictionary(m => m.Id);
        var rows = goals
            .Where(g => names.ContainsKey(g.MemberId))
            .Select(g => new DashboardGoal(
                g.Id, g.MemberId, g.Title, names[g.MemberId].Name, names[g.MemberId].AreaLabel, g.Unit,
                g.Target, g.Actual, Math.Round(g.Progress, 1), g.Priority == GoalPriority.High, g.Rule == GoalRule.Maximum, g.End))
            .OrderBy(g => g.Progress)
            .ThenByDescending(g => g.HighPriority)
            .ThenBy(g => g.End)
            .ToList();

        return new DashboardTeam(
            goals.Count,
            goals.Count(g => g.Status == GoalStatus.Achieved),
            goals.Count(g => g.Status == GoalStatus.AtRisk),
            goals.Count(g => g.Status == GoalStatus.OffTarget),
            Math.Round(TeamGoalRules.Average(goals), 1),
            people,
            rows);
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
