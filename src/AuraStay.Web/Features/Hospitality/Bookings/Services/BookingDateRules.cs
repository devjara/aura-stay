namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>Fechas que admite una reserva nueva: llegada desde hoy y salida posterior a la llegada.</summary>
public static class BookingDateRules
{
    public static bool CanCreate(DateOnly from, DateOnly to, DateOnly today) =>
        from >= today && to > from;

    public static void RequireNewStay(DateOnly from, DateOnly to, DateOnly today)
    {
        if (from < today)
            throw new InvalidOperationException("No se pueden crear reservas en fechas pasadas.");
        if (to <= from)
            throw new InvalidOperationException("La salida debe ser posterior a la llegada.");
    }
}
