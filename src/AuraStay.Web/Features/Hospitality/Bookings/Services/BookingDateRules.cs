using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>Fechas que admite una reserva: al crearla, llegada desde hoy y salida posterior; al dar la entrada, no antes de su día.</summary>
public static class BookingDateRules
{
    public static bool CanCreate(DateOnly from, DateOnly to, DateOnly today) =>
        from >= today && to > from;

    /// <summary>Por qué todavía no se puede dar la entrada, o <c>null</c> si ya llegó el día.</summary>
    public static string? ArrivalError(BookingStatus target, DateOnly checkIn, DateOnly today) =>
        target == BookingStatus.CheckedIn && checkIn > today
            ? $"La reserva llega el {checkIn.ToString("d 'de' MMMM 'de' yyyy", Money.Culture)}. El check-in se registra a partir de ese día."
            : null;

    public static void RequireArrivalDay(BookingStatus target, DateOnly checkIn, DateOnly today)
    {
        if (ArrivalError(target, checkIn, today) is { } error)
            throw new InvalidOperationException(error);
    }

    public static void RequireNewStay(DateOnly from, DateOnly to, DateOnly today)
    {
        if (from < today)
            throw new InvalidOperationException("No se pueden crear reservas en fechas pasadas.");
        if (to <= from)
            throw new InvalidOperationException("La salida debe ser posterior a la llegada.");
    }
}
