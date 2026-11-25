namespace AuraStay.Web.Features.Hospitality.Bookings.Models;

/// <summary>
/// Criterios de la barra de filtros. Inmutable: la barra emite un filtro nuevo
/// y la página lo guarda, en vez de que varios componentes muten el mismo objeto.
/// </summary>
public sealed record BookingFilter
{
    public string? Search { get; init; }
    public DateRangePreset Preset { get; init; } = DateRangePreset.ThisMonth;
    public DateOnly? CustomFrom { get; init; }
    public DateOnly? CustomTo { get; init; }
    public BookingStatus? Status { get; init; }
    public BookingSource? Source { get; init; }
    public string? UnitName { get; init; }

    /// <summary>Convierte el preset en un rango concreto. <paramref name="today"/> se inyecta para poder testearlo.</summary>
    public (DateOnly From, DateOnly To) ResolveRange(DateOnly today) => Preset switch
    {
        DateRangePreset.Today => (today, today),

        // Semana de lunes a domingo.
        DateRangePreset.ThisWeek => StartOfWeek(today) is var monday
            ? (monday, monday.AddDays(6))
            : default,

        DateRangePreset.ThisMonth => (
            new DateOnly(today.Year, today.Month, 1),
            new DateOnly(today.Year, today.Month, DateTime.DaysInMonth(today.Year, today.Month))),

        DateRangePreset.Custom => (
            CustomFrom ?? today.AddYears(-5),
            CustomTo ?? today.AddYears(5)),

        _ => (today.AddYears(-5), today.AddYears(5))
    };

    public bool HasAnyFilter =>
        !string.IsNullOrWhiteSpace(Search) ||
        Status is not null ||
        Source is not null ||
        !string.IsNullOrWhiteSpace(UnitName) ||
        Preset != DateRangePreset.ThisMonth;

    private static DateOnly StartOfWeek(DateOnly date)
    {
        var delta = ((int)date.DayOfWeek + 6) % 7; // lunes = 0
        return date.AddDays(-delta);
    }
}

/// <summary>Indicadores de la tira superior, recalculados con cada cambio de filtro.</summary>
public sealed record BookingKpis(
    int CheckInsToday,
    int Confirmed,
    int PendingPayment,
    decimal OutstandingBalance)
{
    public static readonly BookingKpis Empty = new(0, 0, 0, 0m);
}
