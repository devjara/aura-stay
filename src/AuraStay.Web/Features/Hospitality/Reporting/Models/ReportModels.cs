using AuraStay.Web.Features.Hospitality.Bookings.Models;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Reporting.Models;

/// <summary>
/// Una noche vendida, con su dinero ya repartido. El grano de todo el reporte.
/// </summary>
/// <remarks>
/// <para>
/// Todo se mide por noche y no por reserva, y esa es la decisión que sostiene
/// la pantalla entera. Una estancia del 28 de noviembre al 2 de diciembre no
/// pertenece a noviembre ni a diciembre: aporta tres noches a uno y dos al
/// otro. Colgarla entera de su fecha de entrada —que es lo barato— inflaría
/// un mes y vaciaría el siguiente, y los dos números serían falsos.
/// </para>
/// <para>
/// El hospedaje es exacto: sale de <c>core.BookingNightlyRates</c>, que ya
/// guarda el importe de cada noche con la regla de tarifa que ganó. Los
/// extras y el descuento no tienen fecha propia —cuelgan de la reserva, no de
/// la noche—, así que se reparten a partes iguales entre las noches de su
/// estancia. Es una aproximación, y está dicha en la pantalla: a cambio, las
/// cifras de dos periodos contiguos suman exactamente el total de la reserva,
/// que es la propiedad que hace que un reporte sirva para cuadrar.
/// </para>
/// </remarks>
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
    /// <remarks>
    /// Solo hospedaje, y es lo estándar: meter los extras subiría el ADR sin
    /// que nadie hubiera subido una tarifa, y dejaría de poder compararse con
    /// el del año pasado o con el de la competencia.
    /// </remarks>
    public decimal Adr => NightsSold == 0 ? 0m : Math.Round(Lodging / NightsSold, 2);

    /// <summary>
    /// Ingreso por noche disponible.
    /// </summary>
    /// <remarks>
    /// El que de verdad manda: el ADR puede ser altísimo vendiendo dos noches
    /// al mes. Este reparte entre todo el inventario, así que castiga lo
    /// vacío y premia llenar.
    /// </remarks>
    public decimal RevPar => NightsAvailable == 0 ? 0m : Math.Round(Lodging / NightsAvailable, 2);

    public double DirectPct =>
        TotalBookings == 0 ? 0 : Math.Round(DirectBookings * 100d / TotalBookings, 1);

    public decimal CommissionSaved => Math.Round(DirectRevenue * OtaCommission, 2);

    /// <summary>
    /// Variación contra el periodo anterior.
    /// </summary>
    /// <remarks>
    /// <c>null</c> cuando el periodo anterior fue cero, y no 100 %: crecer
    /// desde nada no es un porcentaje, es estrenar. La tarjeta lo dice con
    /// palabras en vez de inventar una cifra.
    /// </remarks>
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
/// <remarks>
/// Mezcla dos formas de contar y por eso lleva su propia advertencia en
/// pantalla. <see cref="Collected"/> y <see cref="Refunded"/> son <b>caja</b>:
/// salen de <c>core.Payments</c> por fecha de cobro, y cuadran con la vista de
/// Pagos. <see cref="Outstanding"/> y <see cref="Discounts"/> son
/// <b>devengado</b>: salen de las reservas.
///
/// No suman entre sí, y es correcto que no sumen: un anticipo cobrado en
/// octubre por una estancia de diciembre es caja de octubre e ingreso de
/// diciembre. Fingir que cuadran sería el error.
/// </remarks>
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
    /// <remarks>
    /// Los cortes son los de la industria: por debajo de la mitad una unidad
    /// está parada, y por encima de tres cuartos va bien. Lo de en medio es
    /// lo que hay que mirar, que es justo lo que hace el ámbar.
    /// </remarks>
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
/// <remarks>
/// Se pide con su propia fecha y NO obedece a la barra de filtros de arriba.
/// Es deliberado: esta hoja se imprime para tenerla en el mostrador si se cae
/// internet, y una hoja de llegadas recortada por «Airbnb» o por «últimos 90
/// días» sería una hoja incompleta sin que nadie se diera cuenta. El día es
/// el único filtro que tiene sentido aquí, y lo pide ella.
/// </remarks>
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
/// <remarks>
/// Un único objeto y no ocho llamadas sueltas: así las cuatro pestañas
/// enseñan siempre el mismo periodo. Con llamadas independientes bastaría que
/// una fallara o llegara tarde para que la gráfica y la tabla de abajo
/// hablaran de semanas distintas sin avisar.
/// </remarks>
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
