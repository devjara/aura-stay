using AuraStay.Web.Features.Hospitality.Bookings.Models;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Reporting.Models;

/// <summary>Ventana de tiempo que mira el reporte.</summary>
public enum ReportPeriod
{
    Today,
    Last7Days,
    ThisMonth,
    LastMonth,
    Last90Days,
    Custom
}

public static class ReportPeriodText
{
    public static string Label(this ReportPeriod period) => period switch
    {
        ReportPeriod.Today => "Hoy",
        ReportPeriod.Last7Days => "Últimos 7 días",
        ReportPeriod.ThisMonth => "Este mes",
        ReportPeriod.LastMonth => "Mes anterior",
        ReportPeriod.Last90Days => "Últimos 90 días",
        ReportPeriod.Custom => "Personalizado",
        _ => period.ToString()
    };

    /// <summary>Trozo de nombre de fichero. Sin acentos ni espacios.</summary>
    public static string Slug(this ReportPeriod period) => period switch
    {
        ReportPeriod.Today => "hoy",
        ReportPeriod.Last7Days => "ultimos-7-dias",
        ReportPeriod.ThisMonth => "este-mes",
        ReportPeriod.LastMonth => "mes-anterior",
        ReportPeriod.Last90Days => "ultimos-90-dias",
        ReportPeriod.Custom => "personalizado",
        _ => "periodo"
    };
}

/// <summary>
/// Un tramo de noches, con los dos extremos dentro.
/// </summary>
public readonly record struct DateRange(DateOnly From, DateOnly To)
{
    /// <summary>Noches del tramo. Nunca negativo.</summary>
    public int Nights => Math.Max(0, To.DayNumber - From.DayNumber + 1);

    public bool Contains(DateOnly day) => day >= From && day <= To;

    /// <summary>
    /// El tramo de la misma longitud que termina justo antes de este, que es
    /// contra el que se compara el indicador de ingresos.
    /// </summary>
    public DateRange Previous
    {
        get
        {
            var end = From.AddDays(-1);
            return new DateRange(end.AddDays(-(Nights - 1)), end);
        }
    }

    public string Label() =>
        From == To
            ? From.ToString("dd MMM yyyy", Money.Culture)
            : $"{From.ToString("dd MMM", Money.Culture)} – {To.ToString("dd MMM yyyy", Money.Culture)}";
}

/// <summary>
/// Lo que la barra de filtros pide. Sin estado: la pantalla emite uno nuevo
/// en cada cambio, igual que en las otras vistas del módulo.
/// </summary>
public sealed record ReportFilter
{
    public ReportPeriod Period { get; init; } = ReportPeriod.ThisMonth;

    /// <summary>Solo se leen cuando <see cref="Period"/> es Custom.</summary>
    public DateOnly? CustomFrom { get; init; }

    public DateOnly? CustomTo { get; init; }

    public Guid? CategoryId { get; init; }

    public D.BookingSource? Channel { get; init; }

    /// <summary>
    /// Si hay algo que restablecer.
    /// </summary>
    public bool HasAnyFilter =>
        Period != ReportPeriod.ThisMonth || CategoryId is not null || Channel is not null;

    /// <summary>
    /// Traduce el periodo a noches concretas.
    /// </summary>
    public DateRange Resolve(DateOnly today) => Period switch
    {
        ReportPeriod.Today => new DateRange(today, today),

        ReportPeriod.Last7Days => new DateRange(today.AddDays(-6), today),

        ReportPeriod.ThisMonth => new DateRange(new DateOnly(today.Year, today.Month, 1), today),

        ReportPeriod.LastMonth => LastMonthOf(today),

        ReportPeriod.Last90Days => new DateRange(today.AddDays(-89), today),

        ReportPeriod.Custom => Straighten(CustomFrom ?? today, CustomTo ?? today),

        _ => new DateRange(today, today)
    };

    private static DateRange LastMonthOf(DateOnly today)
    {
        var firstOfThis = new DateOnly(today.Year, today.Month, 1);
        var firstOfLast = firstOfThis.AddMonths(-1);

        return new DateRange(firstOfLast, firstOfThis.AddDays(-1));
    }

    private static DateRange Straighten(DateOnly a, DateOnly b) =>
        a <= b ? new DateRange(a, b) : new DateRange(b, a);
}

/// <summary>Nombre, icono y color de cada canal de venta.</summary>
public static class ChannelText
{
    /// <summary>Todos, en el orden en que se enseñan.</summary>
    public static readonly IReadOnlyList<D.BookingSource> All =
    [
        D.BookingSource.WebDirect,
        D.BookingSource.BookingIcal,
        D.BookingSource.AirbnbIcal,
        D.BookingSource.Expedia,
        D.BookingSource.Manual
    ];

    public static string Label(this D.BookingSource source) => source switch
    {
        D.BookingSource.WebDirect => "Web directa",
        D.BookingSource.BookingIcal => "Booking",
        D.BookingSource.AirbnbIcal => "Airbnb",
        D.BookingSource.Expedia => "Expedia",
        D.BookingSource.Manual => "Manual",
        _ => source.ToString()
    };

    public static string Icon(this D.BookingSource source) => source switch
    {
        D.BookingSource.WebDirect => "ti ti-world-www",
        D.BookingSource.BookingIcal => "ti ti-building-skyscraper",
        D.BookingSource.AirbnbIcal => "ti ti-home-heart",
        D.BookingSource.Expedia => "ti ti-plane",
        D.BookingSource.Manual => "ti ti-pencil",
        _ => "ti ti-point"
    };

    public static string BarClass(this D.BookingSource source) => source switch
    {
        D.BookingSource.WebDirect => "bg-primary",
        D.BookingSource.BookingIcal => "bg-info",
        D.BookingSource.AirbnbIcal => "bg-danger",
        D.BookingSource.Expedia => "bg-warning",
        D.BookingSource.Manual => "bg-secondary",
        _ => "bg-light"
    };

    /// <summary>
    /// Si el canal cobra comisión.
    /// </summary>
    public static bool ChargesCommission(this D.BookingSource source) =>
        source is D.BookingSource.BookingIcal or D.BookingSource.AirbnbIcal or D.BookingSource.Expedia;
}
