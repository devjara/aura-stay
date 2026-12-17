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
        var delta = ((int)date.DayOfWeek + 6) % 7;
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

    /// <summary>Llegadas de hoy que ya hicieron check-in.</summary>
    public int ArrivedToday { get; init; }

    /// <summary>Reservas activas del rango que aún esperan confirmación.</summary>
    public int AwaitingConfirmation { get; init; }

    /// <summary>Reservas activas del rango con el huésped en casa.</summary>
    public int InHouse { get; init; }

    /// <summary>Con saldo abierto y sin ningún pago todavía.</summary>
    public int WithoutDeposit { get; init; }

    /// <summary>Saldo de las estancias en curso: se cobra antes de la salida.</summary>
    public decimal BalanceInHouse { get; init; }

    /// <summary>Saldo de las que llegan en los próximos siete días.</summary>
    public decimal BalanceArrivingThisWeek { get; init; }

    /// <summary>Llegadas de hoy que faltan por entrar.</summary>
    public int ExpectedToday => Math.Max(0, CheckInsToday - ArrivedToday);

    /// <summary>Confirmadas que todavía no llegan.</summary>
    public int ConfirmedAhead => Math.Max(0, Confirmed - AwaitingConfirmation - InHouse);

    /// <summary>Con saldo abierto y algún pago ya hecho.</summary>
    public int PartiallyPaid => Math.Max(0, PendingPayment - WithoutDeposit);

    /// <summary>El saldo de las llegadas más allá de la semana.</summary>
    public decimal BalanceLater => OutstandingBalance - BalanceInHouse - BalanceArrivingThisWeek;

    /// <summary>
    /// La tira a partir de las reservas que el filtro deja ver y de las llegadas de
    /// hoy, que no dependen del filtro.
    /// </summary>
    public static BookingKpis From(IReadOnlyList<Booking> scope, DateOnly today, int checkInsToday, int arrivedToday)
    {
        var active = scope.Where(b => b.IsActive).ToList();
        var owing = active.Where(b => !b.IsFullyPaid).ToList();
        var weekEnd = today.AddDays(7);

        return new BookingKpis(
            CheckInsToday: checkInsToday,
            Confirmed: active.Count,
            PendingPayment: owing.Count,
            OutstandingBalance: active.Sum(b => b.Balance))
        {
            ArrivedToday = Math.Min(arrivedToday, checkInsToday),
            AwaitingConfirmation = active.Count(b => b.Status == BookingStatus.Pending),
            InHouse = active.Count(b => b.Status == BookingStatus.CheckedIn),
            WithoutDeposit = owing.Count(b => b.Paid <= 0m),
            BalanceInHouse = active.Where(b => b.Status == BookingStatus.CheckedIn).Sum(b => b.Balance),
            BalanceArrivingThisWeek = active
                .Where(b => b.Status != BookingStatus.CheckedIn && b.CheckIn <= weekEnd)
                .Sum(b => b.Balance)
        };
    }
}
