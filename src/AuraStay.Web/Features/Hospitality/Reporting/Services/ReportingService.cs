using Money = AuraStay.Web.Features.Hospitality.Bookings.Models.Money;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Hospitality.Reporting.Services;

/// <summary>Una categoría para el desplegable de la barra de filtros.</summary>
public sealed record CategoryOption(Guid Id, string Name);

/// <summary>
/// Las cifras del panel, agregadas desde las tablas que ya existen.
/// </summary>
public sealed class ReportingService(IDbContextFactory<AppDbContext> dbFactory)
{
    /// <summary>
    /// Estados que ocupan inventario.
    /// </summary>
    private static readonly BookingStatus[] OccupyingStatuses =
    [
        BookingStatus.Pending,
        BookingStatus.Confirmed,
        BookingStatus.CheckedIn,
        BookingStatus.CheckedOut
    ];

    /// <summary>Reservas que todavía deben dinero.</summary>
    private static readonly BookingStatus[] OwingStatuses =
    [
        BookingStatus.Pending,
        BookingStatus.Confirmed,
        BookingStatus.CheckedIn
    ];

    /// <summary>Las categorías que existen, para el desplegable.</summary>
    public async Task<IReadOnlyList<CategoryOption>> CategoriesAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await CategoriesCoreAsync(db, ct);
    }

    /// <summary>Todo el reporte de un tirón. Ver <see cref="BuildCoreAsync"/>.</summary>
    public async Task<ReportData> BuildAsync(ReportFilter filter, DateOnly today, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await BuildCoreAsync(db, filter, today, ct);
    }

    /// <summary>La hoja del día. Ver <see cref="DaySheetCoreAsync"/>.</summary>
    public async Task<DaySheet> DaySheetAsync(DateOnly day, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await DaySheetCoreAsync(db, day, ct);
    }

    private async Task<IReadOnlyList<CategoryOption>> CategoriesCoreAsync(AppDbContext db, CancellationToken ct) =>
        await db.UnitCategories
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new CategoryOption(c.Id, c.Name))
            .ToListAsync(ct);

    /// <summary>
    /// Todo el reporte de un tirón.
    /// </summary>
    private async Task<ReportData> BuildCoreAsync(AppDbContext db,
        ReportFilter filter, DateOnly today, CancellationToken ct)
    {
        var range = filter.Resolve(today);

        if (range.Nights <= 0)
            return ReportData.Empty(range);

        var nights = await NightsAsync(db, range, filter, ct);
        var previous = await NightsAsync(db, range.Previous, filter, ct);

        var unitsInScope = await UnitsAsync(db, filter.CategoryId, ct);
        var nightsAvailable = unitsInScope.Count * range.Nights;

        var blocked = await BlockedNightsAsync(db, range, unitsInScope.Select(u => u.Id).ToList(), ct);
        var payments = await PaymentRowsAsync(db, range, ct);
        var outstanding = await OutstandingAsync(db, filter, ct);

        var bookingIds = nights.Select(n => n.BookingId).Distinct().ToList();

        return new ReportData(
            range,
            BuildKpis(nights, previous, nightsAvailable),
            PickBucket(range),
            BuildBuckets(nights, range),
            BuildMethods(payments),
            BuildFinance(payments, nights, outstanding, await CouponBookingsAsync(db, bookingIds, ct)),
            BuildUnits(nights, unitsInScope, blocked, range),
            BuildChannels(nights),
            await TopAddonsAsync(db, bookingIds, ct),
            await TopCouponsAsync(db, bookingIds, ct));
    }

    /// <summary>
    /// Las noches vendidas del tramo, con su dinero ya repartido.
    /// </summary>
    private async Task<List<StayNight>> NightsAsync(AppDbContext db,
        DateRange range, ReportFilter filter, CancellationToken ct)
    {
        var query =
            from rate in db.BookingNightlyRates
            join booking in db.Bookings on rate.BookingId equals booking.Id
            join unit in db.Units on booking.UnitId equals unit.Id
            join category in db.UnitCategories on unit.UnitCategoryId equals category.Id
            where rate.StayDate >= range.From
               && rate.StayDate <= range.To
               && OccupyingStatuses.Contains(booking.Status)
            select new
            {
                rate.StayDate,
                rate.RateAmount,
                booking.Id,
                booking.Source,
                booking.AddonsAmount,
                booking.DiscountAmount,
                booking.CheckIn,
                booking.CheckOut,
                UnitId = unit.Id,
                UnitName = unit.Name,
                CategoryId = category.Id,
                CategoryName = category.Name
            };

        if (filter.CategoryId is { } categoryId)
            query = query.Where(r => r.CategoryId == categoryId);

        if (filter.Channel is { } channel)
            query = query.Where(r => r.Source == channel);

        var rows = await query.ToListAsync(ct);

        return
        [
            .. rows.Select(r =>
            {
                var stayNights = Math.Max(1, r.CheckOut.DayNumber - r.CheckIn.DayNumber);

                return new StayNight(
                    r.StayDate,
                    r.UnitId,
                    r.UnitName,
                    r.CategoryId,
                    r.CategoryName,
                    r.Source,
                    r.Id,
                    r.RateAmount,
                    r.AddonsAmount / stayNights,
                    r.DiscountAmount / stayNights);
            })
        ];
    }

    private sealed record UnitRef(Guid Id, string Name, string CategoryName);

    /// <summary>
    /// El inventario que cuenta como vendible.
    /// </summary>
    private async Task<List<UnitRef>> UnitsAsync(AppDbContext db, Guid? categoryId, CancellationToken ct)
    {
        var query =
            from unit in db.Units
            join category in db.UnitCategories on unit.UnitCategoryId equals category.Id
            where unit.Status != UnitStatus.Inactive
            select new { unit.Id, unit.Name, CategoryId = category.Id, CategoryName = category.Name };

        if (categoryId is { } id)
            query = query.Where(u => u.CategoryId == id);

        return await query
            .OrderBy(u => u.Name)
            .Select(u => new UnitRef(u.Id, u.Name, u.CategoryName))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Noches fuera de venta por bloqueo, recortadas al periodo y por unidad.
    /// </summary>
    private async Task<Dictionary<Guid, int>> BlockedNightsAsync(AppDbContext db,
        DateRange range, List<Guid> unitIds, CancellationToken ct)
    {
        var endExclusive = range.To.AddDays(1);

        var blocks = await db.ManualBlocks
            .Where(b => b.ReleasedAtUtc == null
                     && unitIds.Contains(b.UnitId)
                     && b.StartDate < endExclusive
                     && b.EndDate > range.From)
            .Select(b => new { b.UnitId, b.StartDate, b.EndDate })
            .ToListAsync(ct);

        var byUnit = new Dictionary<Guid, int>();

        foreach (var block in blocks)
        {
            var start = block.StartDate < range.From ? range.From : block.StartDate;
            var stop = block.EndDate > endExclusive ? endExclusive : block.EndDate;
            var count = Math.Max(0, stop.DayNumber - start.DayNumber);

            if (count == 0)
                continue;

            byUnit[block.UnitId] = byUnit.GetValueOrDefault(block.UnitId) + count;
        }

        return byUnit;
    }

    private sealed record PaymentRow(PaymentProvider Provider, PaymentType Concept, decimal Amount);

    /// <summary>
    /// Los cobros del periodo, en caja.
    /// </summary>
    private async Task<List<PaymentRow>> PaymentRowsAsync(AppDbContext db, DateRange range, CancellationToken ct)
    {
        var fromUtc = LocalMidnightToUtc(range.From);
        var toUtc = LocalMidnightToUtc(range.To.AddDays(1));

        return await db.Payments
            .Where(p => p.Status == PaymentStatus.Succeeded
                     && p.PaymentType != PaymentType.Tip
                     && p.PaidAtUtc >= fromUtc
                     && p.PaidAtUtc < toUtc)
            .Select(p => new PaymentRow(p.Provider, p.PaymentType, p.Amount))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Lo que está pendiente de cobrar.
    /// </summary>
    private async Task<decimal> OutstandingAsync(AppDbContext db, ReportFilter filter, CancellationToken ct)
    {
        var query =
            from booking in db.Bookings
            join unit in db.Units on booking.UnitId equals unit.Id
            where OwingStatuses.Contains(booking.Status)
               && booking.TotalAmount > booking.PaidAmount
            select new { booking.TotalAmount, booking.PaidAmount, booking.Source, unit.UnitCategoryId };

        if (filter.CategoryId is { } categoryId)
            query = query.Where(b => b.UnitCategoryId == categoryId);

        if (filter.Channel is { } channel)
            query = query.Where(b => b.Source == channel);

        return await query.SumAsync(b => (decimal?)(b.TotalAmount - b.PaidAmount), ct) ?? 0m;
    }

    private async Task<int> CouponBookingsAsync(AppDbContext db, List<Guid> bookingIds, CancellationToken ct) =>
        bookingIds.Count == 0
            ? 0
            : await db.Bookings
                .Where(b => bookingIds.Contains(b.Id) && b.PromoCodeId != null)
                .CountAsync(ct);

    /// <summary>Los tres extras más vendidos entre las reservas del periodo.</summary>
    private const int TopListCap = 50;

    private async Task<IReadOnlyList<TopItem>> TopAddonsAsync(AppDbContext db,
        List<Guid> bookingIds, CancellationToken ct)
    {
        if (bookingIds.Count == 0)
            return [];

        var rows = await db.BookingAddons
            .Where(a => bookingIds.Contains(a.BookingId))
            .GroupBy(a => a.AddonNameSnapshot)
            .Select(g => new
            {
                Name = g.Key,
                Units = g.Sum(a => a.Quantity),
                Amount = g.Sum(a => a.LineTotal)
            })
            .OrderByDescending(g => g.Amount)
            .Take(TopListCap)
            .ToListAsync(ct);

        return
        [
            .. rows.Select(r => new TopItem(
                r.Name,
                r.Units == 1 ? "1 unidad vendida" : $"{r.Units:N0} unidades vendidas",
                r.Units,
                r.Amount))
        ];
    }

    /// <summary>Los tres cupones más redimidos entre las reservas del periodo.</summary>
    private async Task<IReadOnlyList<TopItem>> TopCouponsAsync(AppDbContext db,
        List<Guid> bookingIds, CancellationToken ct)
    {
        if (bookingIds.Count == 0)
            return [];

        var rows = await (
            from booking in db.Bookings
            join promo in db.PromoCodes on booking.PromoCodeId equals promo.Id
            where bookingIds.Contains(booking.Id)
            group booking by promo.Code into g
            select new
            {
                Code = g.Key,
                Uses = g.Count(),
                Amount = g.Sum(b => b.DiscountAmount)
            })
            .OrderByDescending(g => g.Amount)
            .Take(TopListCap)
            .ToListAsync(ct);

        return
        [
            .. rows.Select(r => new TopItem(
                r.Code,
                r.Uses == 1 ? "1 reserva" : $"{r.Uses:N0} reservas",
                r.Uses,
                r.Amount))
        ];
    }

    private static ReportKpis BuildKpis(
        List<StayNight> nights, List<StayNight> previous, int nightsAvailable)
    {
        var bookings = nights.Select(n => n.BookingId).Distinct().Count();

        var directIds = nights
            .Where(n => n.Channel == BookingSource.WebDirect)
            .Select(n => n.BookingId)
            .Distinct()
            .Count();

        return new ReportKpis(
            Revenue: nights.Sum(n => n.Net),
            PreviousRevenue: previous.Sum(n => n.Net),
            Lodging: nights.Sum(n => n.Lodging),
            NightsSold: nights.Count,
            NightsAvailable: nightsAvailable,
            DirectBookings: directIds,
            TotalBookings: bookings,
            DirectRevenue: nights.Where(n => n.Channel == BookingSource.WebDirect).Sum(n => n.Net));
    }

    /// <summary>
    /// Cómo de gruesa es cada barra.
    /// </summary>
    private static BucketSize PickBucket(DateRange range) => range.Nights switch
    {
        <= 10 => BucketSize.Daily,
        <= 70 => BucketSize.Weekly,
        _ => BucketSize.Monthly
    };

    private static IReadOnlyList<RevenueBucket> BuildBuckets(List<StayNight> nights, DateRange range)
    {
        var size = PickBucket(range);
        var byKey = new Dictionary<DateOnly, (decimal Lodging, decimal Addons)>();

        foreach (var start in BucketStarts(range, size))
            byKey[start] = (0m, 0m);

        foreach (var night in nights)
        {
            var key = BucketStart(night.Date, size);

            if (!byKey.TryGetValue(key, out var acc))
                continue;

            byKey[key] = (acc.Lodging + night.Lodging, acc.Addons + night.Addons);
        }

        return
        [
            .. byKey.OrderBy(kv => kv.Key)
                .Select(kv => new RevenueBucket(
                    BucketLabel(kv.Key, size),
                    BucketHint(kv.Key, size),
                    kv.Value.Lodging,
                    kv.Value.Addons))
        ];
    }

    private static IEnumerable<DateOnly> BucketStarts(DateRange range, BucketSize size)
    {
        var cursor = BucketStart(range.From, size);

        while (cursor <= range.To)
        {
            yield return cursor;

            cursor = size switch
            {
                BucketSize.Daily => cursor.AddDays(1),
                BucketSize.Weekly => cursor.AddDays(7),
                _ => cursor.AddMonths(1)
            };
        }
    }

    /// <summary>El lunes de su semana, el día uno de su mes, o el día mismo.</summary>
    private static DateOnly BucketStart(DateOnly day, BucketSize size) => size switch
    {
        BucketSize.Daily => day,
        BucketSize.Weekly => day.AddDays(-(((int)day.DayOfWeek + 6) % 7)),
        _ => new DateOnly(day.Year, day.Month, 1)
    };

    private static string BucketLabel(DateOnly start, BucketSize size) => size switch
    {
        BucketSize.Daily => start.ToString("dd MMM", Money.Culture),
        BucketSize.Weekly => start.ToString("dd MMM", Money.Culture),
        _ => start.ToString("MMM yy", Money.Culture)
    };

    private static string BucketHint(DateOnly start, BucketSize size) => size switch
    {
        BucketSize.Daily => start.ToString("dddd dd 'de' MMMM", Money.Culture),
        BucketSize.Weekly => $"Semana del {start.ToString("dd 'de' MMMM", Money.Culture)}",
        _ => start.ToString("MMMM 'de' yyyy", Money.Culture)
    };

    private static IReadOnlyList<MethodShare> BuildMethods(List<PaymentRow> payments)
    {
        var shares = new List<MethodShare>();

        foreach (var provider in Enum.GetValues<PaymentProvider>())
        {
            var rows = payments.Where(p => p.Provider == provider).ToList();

            var net = rows.Sum(p => p.Concept == PaymentType.Refund ? -p.Amount : p.Amount);

            shares.Add(new MethodShare(
                provider, provider.Label(), provider.Icon(), net, rows.Count));
        }

        var positive = shares.Where(s => s.Net > 0m).Sum(s => s.Net);

        return
        [
            .. shares
                .Select(s => s with
                {
                    Pct = positive <= 0m || s.Net <= 0m
                        ? 0
                        : Math.Round((double)(s.Net / positive) * 100d, 1)
                })
                .OrderByDescending(s => s.Net)
        ];
    }

    private static FinanceSummary BuildFinance(
        List<PaymentRow> payments, List<StayNight> nights, decimal outstanding, int couponBookings) =>
        new(
            Collected: payments.Where(p => p.Concept != PaymentType.Refund).Sum(p => p.Amount),
            Refunded: payments.Where(p => p.Concept == PaymentType.Refund).Sum(p => p.Amount),
            Outstanding: outstanding,
            Discounts: nights.Sum(n => n.Discount),
            CouponBookings: couponBookings);

    private static IReadOnlyList<UnitPerformance> BuildUnits(
        List<StayNight> nights, List<UnitRef> units, Dictionary<Guid, int> blocked, DateRange range)
    {
        var byUnit = nights.GroupBy(n => n.UnitId).ToDictionary(g => g.Key, g => g.ToList());

        return
        [
            .. units
                .Select(unit =>
                {
                    var own = byUnit.GetValueOrDefault(unit.Id) ?? [];

                    return new UnitPerformance(
                        unit.Id,
                        unit.Name,
                        unit.CategoryName,
                        own.Count,
                        own.Select(n => n.BookingId).Distinct().Count(),
                        blocked.GetValueOrDefault(unit.Id),
                        range.Nights,
                        own.Sum(n => n.Lodging),
                        own.Sum(n => n.Addons),
                        own.Sum(n => n.Discount));
                })
                .OrderByDescending(u => u.Revenue)
                .ThenBy(u => u.UnitName)
        ];
    }

    private static IReadOnlyList<ChannelPerformance> BuildChannels(List<StayNight> nights)
    {
        var total = nights.Sum(n => n.Net);

        return
        [
            .. ChannelText.All
                .Select(channel =>
                {
                    var own = nights.Where(n => n.Channel == channel).ToList();
                    var revenue = own.Sum(n => n.Net);

                    return new ChannelPerformance(
                        channel,
                        own.Select(n => n.BookingId).Distinct().Count(),
                        own.Count,
                        revenue)
                    {
                        Pct = total <= 0m ? 0 : Math.Round((double)(revenue / total) * 100d, 1)
                    };
                })
                .OrderByDescending(c => c.Revenue)
        ];
    }

    /// <summary>
    /// Llegadas, salidas y quién duerme en casa un día concreto.
    /// </summary>
    private async Task<DaySheet> DaySheetCoreAsync(AppDbContext db, DateOnly day, CancellationToken ct)
    {
        var rows = await (
            from booking in db.Bookings
            join unit in db.Units on booking.UnitId equals unit.Id
            where OccupyingStatuses.Contains(booking.Status)
               && booking.CheckIn <= day
               && booking.CheckOut >= day
            select new
            {
                booking.Id,
                booking.BookingCode,
                booking.CheckIn,
                booking.CheckOut,
                booking.Adults,
                booking.Children,
                booking.TotalAmount,
                booking.PaidAmount,
                booking.SpecialRequests,
                UnitName = unit.Name,
                GuestFirst = booking.Guest!.FirstName,
                GuestLast = booking.Guest!.LastName
            })
            .ToListAsync(ct);

        if (rows.Count == 0)
            return DaySheet.Empty(day);

        var ids = rows.Select(r => r.Id).ToList();

        var addons = await db.BookingAddons
            .Where(a => ids.Contains(a.BookingId))
            .Select(a => new { a.BookingId, a.AddonNameSnapshot, a.Quantity })
            .ToListAsync(ct);

        var addonsByBooking = addons
            .GroupBy(a => a.BookingId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<string>)
                [
                    .. g.OrderBy(a => a.AddonNameSnapshot)
                        .Select(a => a.Quantity > 1
                            ? $"{a.AddonNameSnapshot} ×{a.Quantity}"
                            : a.AddonNameSnapshot)
                ]);

        string Name(string? first, string? last) =>
            string.IsNullOrWhiteSpace($"{first} {last}".Trim())
                ? "Sin huésped registrado"
                : $"{first} {last}".Trim();

        var arrivals = rows
            .Where(r => r.CheckIn == day)
            .OrderBy(r => r.UnitName)
            .Select(r => new ArrivalRow(
                r.BookingCode,
                Name(r.GuestFirst, r.GuestLast),
                r.UnitName,
                r.Adults,
                r.Children,
                Math.Max(0m, r.TotalAmount - r.PaidAmount),
                string.IsNullOrWhiteSpace(r.SpecialRequests) ? null : r.SpecialRequests,
                addonsByBooking.GetValueOrDefault(r.Id) ?? []))
            .ToList();

        var departures = rows
            .Where(r => r.CheckOut == day)
            .OrderBy(r => r.UnitName)
            .Select(r => new DepartureRow(
                r.BookingCode,
                Name(r.GuestFirst, r.GuestLast),
                r.UnitName,
                Math.Max(0m, r.TotalAmount - r.PaidAmount)))
            .ToList();

        var inHouse = rows
            .Where(r => r.CheckIn <= day && r.CheckOut > day)
            .OrderBy(r => r.UnitName)
            .Select(r => new InHouseRow(
                r.BookingCode,
                Name(r.GuestFirst, r.GuestLast),
                r.UnitName,
                r.CheckOut,
                r.Adults,
                r.Children,
                addonsByBooking.GetValueOrDefault(r.Id) ?? []))
            .ToList();

        return new DaySheet(day, arrivals, departures, inHouse);
    }

    /// <summary>
    /// Medianoche local de un día, en UTC.
    /// </summary>
    private static DateTime LocalMidnightToUtc(DateOnly day) =>
        DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime();
}
