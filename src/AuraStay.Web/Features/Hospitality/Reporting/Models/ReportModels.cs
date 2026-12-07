using AuraStay.Web.Features.Hospitality.Bookings.Models;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Reporting.Models;

/// <summary>
/// Una noche vendida, con su dinero ya repartido. El grano de todo el reporte.
/// </summary>
public sealed record StayNight(
    DateOnly Date,
    Guid UnitId,
    string UnitName,
    Guid CategoryId,
    string CategoryName,
    D.BookingSource Channel,
    Guid BookingId,
    decimal Lodging,
    decimal Addons,
    decimal Discount)
{
    /// <summary>Lo que la noche deja: hospedaje más extras, menos su parte del cupón.</summary>
    public decimal Net => Lodging + Addons - Discount;
}

/// <summary>Los cuatro indicadores de la cabecera.</summary>
public readonly record struct ReportKpis(
    decimal Revenue,
    decimal PreviousRevenue,
    decimal Lodging,
    int NightsSold,
    int NightsAvailable,
    int DirectBookings,
    int TotalBookings,
    decimal DirectRevenue)
{
    /// <summary>Comisión que se ahorra una venta que no pasó por una OTA.</summary>
    public const decimal OtaCommission = 0.15m;

    public static readonly ReportKpis Empty = new(0m, 0m, 0m, 0, 0, 0, 0, 0m);

    public double OccupancyPct =>
        NightsAvailable == 0 ? 0 : Math.Round(NightsSold * 100d / NightsAvailable, 1);

    /// <summary>
    /// Tarifa media diaria.
    /// </summary>
    public decimal Adr => NightsSold == 0 ? 0m : Math.Round(Lodging / NightsSold, 2);

    /// <summary>
    /// Ingreso por noche disponible.
    /// </summary>
    public decimal RevPar => NightsAvailable == 0 ? 0m : Math.Round(Lodging / NightsAvailable, 2);

    public double DirectPct =>
        TotalBookings == 0 ? 0 : Math.Round(DirectBookings * 100d / TotalBookings, 1);

    public decimal CommissionSaved => Math.Round(DirectRevenue * OtaCommission, 2);

    /// <summary>
    /// Variación contra el periodo anterior.
    /// </summary>
    public double? DeltaPct =>
        PreviousRevenue == 0m
            ? null
            : Math.Round((double)((Revenue - PreviousRevenue) / PreviousRevenue) * 100d, 1);

    public bool HasNights => NightsSold > 0;
}

/// <summary>Una barra de la gráfica: hospedaje y extras de un tramo.</summary>
public readonly record struct RevenueBucket(string Label, string Hint, decimal Lodging, decimal Addons)
{
    public decimal Total => Lodging + Addons;
}

/// <summary>Cómo se agrupan las barras, según lo largo que sea el periodo.</summary>
public enum BucketSize
{
    Daily,
    Weekly,
    Monthly
}

/// <summary>Participación de un método de pago en lo cobrado.</summary>
public readonly record struct MethodShare(
    D.PaymentProvider Provider,
    string Label,
    string Icon,
    decimal Net,
    int Count)
{
    public double Pct { get; init; }

    public string NetLabel => Money.Format(Net);

    public string CountLabel => Count switch
    {
        0 => "Sin movimientos",
        1 => "1 movimiento",
        _ => $"{Count:N0} movimientos"
    };
}

/// <summary>
/// El bloque de abajo de la pestaña de finanzas.
/// </summary>
public readonly record struct FinanceSummary(
    decimal Collected,
    decimal Refunded,
    decimal Outstanding,
    decimal Discounts,
    int CouponBookings)
{
    public static readonly FinanceSummary Empty = new(0m, 0m, 0m, 0m, 0);

    public decimal NetCollected => Collected - Refunded;
}

/// <summary>Una fila de la tabla de ocupación por unidad.</summary>
public sealed record UnitPerformance(
    Guid UnitId,
    string UnitName,
    string CategoryName,
    int NightsSold,
    int Bookings,
    int NightsBlocked,
    int NightsAvailable,
    decimal Lodging,
    decimal Addons,
    decimal Discount)
{
    public decimal Revenue => Lodging + Addons - Discount;

    public double OccupancyPct =>
        NightsAvailable == 0 ? 0 : Math.Round(NightsSold * 100d / NightsAvailable, 1);

    public decimal Adr => NightsSold == 0 ? 0m : Math.Round(Lodging / NightsSold, 2);

    /// <summary>
    /// Verde, ámbar o rojo según lo llena que esté.
    /// </summary>
    public string BarClass => OccupancyPct switch
    {
        >= 75 => "bg-success",
        >= 50 => "bg-warning",
        _ => "bg-danger"
    };

    public string BookingsLabel => Bookings == 1 ? "1 reserva" : $"{Bookings:N0} reservas";
}

/// <summary>Totales al pie de la tabla de unidades.</summary>
public readonly record struct UnitTotals(
    int NightsSold,
    int Bookings,
    int NightsBlocked,
    int NightsAvailable,
    decimal Lodging,
    decimal Revenue)
{
    public double OccupancyPct =>
        NightsAvailable == 0 ? 0 : Math.Round(NightsSold * 100d / NightsAvailable, 1);

    public decimal Adr => NightsSold == 0 ? 0m : Math.Round(Lodging / NightsSold, 2);

    public static UnitTotals From(IEnumerable<UnitPerformance> rows)
    {
        var list = rows as IReadOnlyList<UnitPerformance> ?? [.. rows];

        return new UnitTotals(
            list.Sum(r => r.NightsSold),
            list.Sum(r => r.Bookings),
            list.Sum(r => r.NightsBlocked),
            list.Sum(r => r.NightsAvailable),
            list.Sum(r => r.Lodging),
            list.Sum(r => r.Revenue));
    }
}

/// <summary>Una fila de la tabla de canales.</summary>
public sealed record ChannelPerformance(
    D.BookingSource Channel,
    int Bookings,
    int Nights,
    decimal Revenue)
{
    public string Label => Channel.Label();
    public string Icon => Channel.Icon();
    public string BarClass => Channel.BarClass();

    /// <summary>Participación sobre el total del periodo. La pone el servicio.</summary>
    public double Pct { get; init; }

    /// <summary>Lo que se habría llevado la OTA. Cero en web y manual.</summary>
    public decimal Commission =>
        Channel.ChargesCommission()
            ? Math.Round(Revenue * ReportKpis.OtaCommission, 2)
            : 0m;
}

/// <summary>Una entrada de las dos listas de «lo más vendido».</summary>
public sealed record TopItem(string Name, string Detail, int Count, decimal Amount);

/// <summary>Una llegada del día, para la hoja de recepción.</summary>
public sealed record ArrivalRow(
    string BookingCode,
    string GuestName,
    string UnitName,
    int Adults,
    int Children,
    decimal Balance,
    string? Notes,
    IReadOnlyList<string> Addons)
{
    public string PartyLabel =>
        Children == 0
            ? $"{Adults} adulto{(Adults == 1 ? "" : "s")}"
            : $"{Adults} adulto{(Adults == 1 ? "" : "s")} · {Children} menor{(Children == 1 ? "" : "es")}";

    public bool IsSettled => Balance <= 0m;

    public string BalanceLabel => IsSettled ? "Liquidado" : Money.Format(Balance);
}

/// <summary>Una salida del día.</summary>
public sealed record DepartureRow(
    string BookingCode,
    string GuestName,
    string UnitName,
    decimal Balance)
{
    public bool IsSettled => Balance <= 0m;

    public string BalanceLabel => IsSettled ? "Liquidado" : Money.Format(Balance);
}

/// <summary>Una unidad ocupada esta noche.</summary>
public sealed record InHouseRow(
    string BookingCode,
    string GuestName,
    string UnitName,
    DateOnly CheckOut,
    int Adults,
    int Children,
    IReadOnlyList<string> Addons)
{
    public string PartyLabel =>
        Children == 0
            ? $"{Adults} adulto{(Adults == 1 ? "" : "s")}"
            : $"{Adults} + {Children}";

    public string LeavesLabel => CheckOut.ToString("dd MMM", Money.Culture);
}

/// <summary>
/// La hoja del día de recepción.
/// </summary>
public sealed record DaySheet(
    DateOnly Day,
    IReadOnlyList<ArrivalRow> Arrivals,
    IReadOnlyList<DepartureRow> Departures,
    IReadOnlyList<InHouseRow> InHouse)
{
    public static DaySheet Empty(DateOnly day) => new(day, [], [], []);

    public bool IsQuiet => Arrivals.Count == 0 && Departures.Count == 0 && InHouse.Count == 0;

    public decimal ArrivalsPending => Arrivals.Where(a => !a.IsSettled).Sum(a => a.Balance);

    public decimal DeparturesPending => Departures.Where(d => !d.IsSettled).Sum(d => d.Balance);
}

/// <summary>
/// Todo lo que la pantalla necesita, resuelto de una sola vez.
/// </summary>
public sealed record ReportData(
    DateRange Range,
    ReportKpis Kpis,
    BucketSize Bucket,
    IReadOnlyList<RevenueBucket> Buckets,
    IReadOnlyList<MethodShare> Methods,
    FinanceSummary Finance,
    IReadOnlyList<UnitPerformance> Units,
    IReadOnlyList<ChannelPerformance> Channels,
    IReadOnlyList<TopItem> TopAddons,
    IReadOnlyList<TopItem> TopCoupons)
{
    public static ReportData Empty(DateRange range) =>
        new(range, ReportKpis.Empty, BucketSize.Daily, [], [], FinanceSummary.Empty, [], [], [], []);

    public UnitTotals Totals => UnitTotals.From(Units);
}
