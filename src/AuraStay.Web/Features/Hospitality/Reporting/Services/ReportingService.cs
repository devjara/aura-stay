// Solo Money, con alias: importar Bookings.Models entero dejaría ambiguo
// BookingStatus, que existe con ese nombre en el dominio y en el mock.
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
/// <remarks>
/// <para>
/// Va contra SQL como Pagos, Cupones, Extras, Propiedad y Unidades, pero es
/// el único servicio del módulo que <b>solo lee</b>: no hay migración, no hay
/// entidad propia y no escribe una sola fila. Un reporte que modificara algo
/// sería un reporte roto.
/// </para>
/// <para>
/// El aislamiento por propiedad y el borrado lógico los pone el
/// <see cref="AppDbContext"/> con sus filtros globales, así que aquí no se
/// repite ni un <c>WHERE PropertyId</c>. Lo que sí se repite, a propósito, es
/// la conversión de día local a UTC para los pagos: el periodo que elige el
/// usuario son días de calendario suyos, y <c>core.Payments</c> guarda
/// instantes en UTC.
/// </para>
/// </remarks>
public sealed class ReportingService(AppDbContext db)
{
    /// <summary>
    /// Estados que ocupan inventario.
    /// </summary>
    /// <remarks>
    /// Todos menos la cancelada. Una reserva pendiente de pago sigue teniendo
    /// la unidad retenida y nadie más puede venderla, así que para ocupación
    /// cuenta; dejarla fuera haría parecer libre algo que no se puede vender.
    /// </remarks>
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

    /// <summary>
    /// Una consulta a la vez sobre el contexto del circuito.
    /// </summary>
    /// <remarks>
    /// <para>
    /// En Blazor Server un manejador que espera a SQL deja pasar el siguiente
    /// evento. Cambiar dos filtros seguidos lanzaba dos <see cref="BuildAsync"/>
    /// sobre el mismo <see cref="AppDbContext"/>, y EF rechaza el segundo con
    /// «A second operation was started on this context instance».
    /// </para>
    /// <para>
    /// Esperar el turno basta: la pantalla lee el filtro cuando le toca, así que
    /// el último cambio es el que acaba pintándose. Sin <c>Dispose</c>: un
    /// <see cref="SemaphoreSlim"/> que nunca pidió su <c>WaitHandle</c> no
    /// retiene nada del sistema.
    /// </para>
    /// </remarks>
    private readonly SemaphoreSlim _gate = new(1, 1);

    private async Task<T> OneAtATimeAsync<T>(Func<Task<T>> work, CancellationToken ct)
    {
        await _gate.WaitAsync(ct);
        try
        {
            return await work();
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>Las categorías que existen, para el desplegable.</summary>
    public Task<IReadOnlyList<CategoryOption>> CategoriesAsync(CancellationToken ct = default) =>
        OneAtATimeAsync(() => CategoriesCoreAsync(ct), ct);

    /// <summary>Todo el reporte de un tirón. Ver <see cref="BuildCoreAsync"/>.</summary>
    public Task<ReportData> BuildAsync(ReportFilter filter, DateOnly today, CancellationToken ct = default) =>
        OneAtATimeAsync(() => BuildCoreAsync(filter, today, ct), ct);

    /// <summary>La hoja del día. Ver <see cref="DaySheetCoreAsync"/>.</summary>
    public Task<DaySheet> DaySheetAsync(DateOnly day, CancellationToken ct = default) =>
        OneAtATimeAsync(() => DaySheetCoreAsync(day, ct), ct);

    private async Task<IReadOnlyList<CategoryOption>> CategoriesCoreAsync(CancellationToken ct) =>
        await db.UnitCategories
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .Select(c => new CategoryOption(c.Id, c.Name))
            .ToListAsync(ct);

    /// <summary>
    /// Todo el reporte de un tirón.
    /// </summary>
    /// <remarks>
    /// Cinco consultas y el resto en memoria. Son ocho unidades y unos cientos
    /// de noches: traerlas y agregarlas aquí cuesta menos que cinco viajes más
    /// a SQL, y deja que las cuatro pestañas salgan del mismo juego de datos,
    /// que es lo que garantiza que no se contradigan.
    /// </remarks>
    private async Task<ReportData> BuildCoreAsync(
        ReportFilter filter, DateOnly today, CancellationToken ct)
    {
        var range = filter.Resolve(today);

        if (range.Nights <= 0)
            return ReportData.Empty(range);

        var nights = await NightsAsync(range, filter, ct);
        var previous = await NightsAsync(range.Previous, filter, ct);

        // El inventario NO obedece al filtro de canal, y sí al de categoría.
        // Una categoría es inventario —si solo miras las cabañas, el
        // denominador son las cabañas—, pero un canal no posee habitaciones:
        // restarle inventario a Airbnb porque se filtró por Airbnb daría una
        // ocupación del 100 % en cuanto vendiera una noche.
        var unitsInScope = await UnitsAsync(filter.CategoryId, ct);
        var nightsAvailable = unitsInScope.Count * range.Nights;

        var blocked = await BlockedNightsAsync(range, unitsInScope.Select(u => u.Id).ToList(), ct);
        var payments = await PaymentRowsAsync(range, ct);
        var outstanding = await OutstandingAsync(filter, ct);

        var bookingIds = nights.Select(n => n.BookingId).Distinct().ToList();

        return new ReportData(
            range,
            BuildKpis(nights, previous, nightsAvailable),
            PickBucket(range),
            BuildBuckets(nights, range),
            BuildMethods(payments),
            BuildFinance(payments, nights, outstanding, await CouponBookingsAsync(bookingIds, ct)),
            BuildUnits(nights, unitsInScope, blocked, range),
            BuildChannels(nights),
            await TopAddonsAsync(bookingIds, ct),
            await TopCouponsAsync(bookingIds, ct));
    }

    // ───────────────────────────── consultas ──────────────────────────────

    /// <summary>
    /// Las noches vendidas del tramo, con su dinero ya repartido.
    /// </summary>
    /// <remarks>
    /// El hospedaje viene exacto de la tabla de tarifas por noche. Los extras
    /// y el descuento cuelgan de la reserva y no tienen fecha, así que se
    /// dividen entre las noches de la estancia <b>completa</b> —no entre las
    /// que caen dentro del periodo—: si no, una estancia a caballo entre dos
    /// meses cobraría el extra entero en cada uno.
    /// </remarks>
    private async Task<List<StayNight>> NightsAsync(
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
                // Nunca cero: una reserva sin noches no tendría filas de
                // tarifa y no estaría aquí, pero dividir a ciegas por un dato
                // que viene de la base es cómo se cuelan los NaN.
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
    /// <remarks>
    /// Se excluyen las inactivas y se incluyen las que están en
    /// mantenimiento. Una unidad retirada de la venta no debería diluir la
    /// ocupación de las demás; una en mantenimiento sí, porque existe, se
    /// podría estar vendiendo y no se está. Esa pérdida es justo lo que la
    /// columna de noches bloqueadas enseña al lado.
    /// </remarks>
    private async Task<List<UnitRef>> UnitsAsync(Guid? categoryId, CancellationToken ct)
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
    /// <remarks>
    /// <c>EndDate</c> es exclusiva en la tabla, igual que el <c>CheckOut</c> de
    /// una reserva: quien libera el día 23 no tuvo bloqueada la noche del 23.
    /// Un bloqueo ya liberado no cuenta.
    /// </remarks>
    private async Task<Dictionary<Guid, int>> BlockedNightsAsync(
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
    /// <remarks>
    /// Esta es la única consulta que cambia de unidad de medida: todo lo demás
    /// se mide por noche de estancia y esto se mide por fecha de cobro. El
    /// periodo son días locales del usuario y la columna guarda UTC, así que
    /// el tramo se convierte a instantes antes de comparar; comparar la fecha
    /// en UTC movería el corte varias horas y las madrugadas caerían en el día
    /// equivocado.
    /// </remarks>
    private async Task<List<PaymentRow>> PaymentRowsAsync(DateRange range, CancellationToken ct)
    {
        var fromUtc = LocalMidnightToUtc(range.From);
        var toUtc = LocalMidnightToUtc(range.To.AddDays(1));

        return await db.Payments
            .Where(p => p.Status == PaymentStatus.Succeeded
                     && p.PaidAtUtc >= fromUtc
                     && p.PaidAtUtc < toUtc)
            .Select(p => new PaymentRow(p.Provider, p.PaymentType, p.Amount))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Lo que está pendiente de cobrar.
    /// </summary>
    /// <remarks>
    /// No obedece al periodo, y la tarjeta lo advierte: un saldo es un
    /// <b>stock</b>, no un flujo. «Cuánto me deben» no cambia porque mire
    /// últimos 7 días. Categoría y canal sí lo recortan, porque esos sí
    /// parten la cartera en trozos con sentido.
    /// </remarks>
    private async Task<decimal> OutstandingAsync(ReportFilter filter, CancellationToken ct)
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

    private async Task<int> CouponBookingsAsync(List<Guid> bookingIds, CancellationToken ct) =>
        bookingIds.Count == 0
            ? 0
            : await db.Bookings
                .Where(b => bookingIds.Contains(b.Id) && b.PromoCodeId != null)
                .CountAsync(ct);

    /// <summary>Los tres extras más vendidos entre las reservas del periodo.</summary>
    /// <summary>
    /// Techo de las dos listas de ranking.
    /// </summary>
    /// <remarks>
    /// Antes era un «top 3» y la pantalla lo pintaba entero. Ahora la
    /// pantalla pagina, así que el corte vive aquí y no allí: trae lo que
    /// una propiedad real puede tener en catálogo sin que la consulta se
    /// vuelva ilimitada, que es lo que pasaría sin tope el día que alguien
    /// pida el reporte de un año entero.
    /// </remarks>
    private const int TopListCap = 50;

    private async Task<IReadOnlyList<TopItem>> TopAddonsAsync(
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
    private async Task<IReadOnlyList<TopItem>> TopCouponsAsync(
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

    // ───────────────────────────── agregados ──────────────────────────────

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
    /// <remarks>
    /// Los cortes están puestos para que nunca salgan ni dos barras ni
    /// cuarenta: un trimestre en barras diarias es ilegible y una semana en
    /// barras mensuales es una sola barra, que no compara nada.
    /// </remarks>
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

        // Se siembran todos los tramos del periodo, incluso los vacíos: un
        // hueco en la serie es información —esa semana no se vendió nada— y
        // saltárselo dibujaría una gráfica continua que miente sobre el ritmo.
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

            // El reembolso resta del canal por el que salió el dinero, que es
            // el mismo por el que entró: devolver por Stripe no es un cobro en
            // efectivo negativo.
            var net = rows.Sum(p => p.Concept == PaymentType.Refund ? -p.Amount : p.Amount);

            shares.Add(new MethodShare(
                provider, provider.Label(), provider.Icon(), net, rows.Count));
        }

        // El porcentaje se reparte sobre lo positivo. Un canal en negativo
        // —más devuelto que cobrado— no tiene participación: restaría puntos a
        // los demás y la suma dejaría de dar cien.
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

        // Se recorren las unidades y no las noches: así una unidad que no
        // vendió nada sale igualmente, con sus ceros. Es la fila más útil de
        // la tabla y agrupando por noche desaparecería.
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

    // ────────────────────────── hoja de recepción ──────────────────────────

    /// <summary>
    /// Llegadas, salidas y quién duerme en casa un día concreto.
    /// </summary>
    /// <remarks>
    /// No recibe el filtro, solo el día: es la hoja que recepción imprime cada
    /// mañana, y recortarla por canal o por categoría la dejaría incompleta
    /// justo el día que se cae internet y es lo único que hay.
    /// </remarks>
    private async Task<DaySheet> DaySheetCoreAsync(DateOnly day, CancellationToken ct)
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

        // Duerme aquí quien entró hoy o antes y se va después de hoy. Quien se
        // va hoy ya no duerme esta noche: el día de salida es exclusivo.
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
    /// <remarks>
    /// El mismo criterio que usa el alta de pagos, y por el mismo motivo: el
    /// usuario piensa en días de su calendario y la columna guarda instantes.
    /// </remarks>
    private static DateTime LocalMidnightToUtc(DateOnly day) =>
        DateTime.SpecifyKind(day.ToDateTime(TimeOnly.MinValue), DateTimeKind.Local).ToUniversalTime();
}
