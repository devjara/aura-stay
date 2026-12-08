using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>Requisitos de cobro antes de dar entrada o salida a una estancia.</summary>
public static class BookingPaymentRules
{
    public static string? TransitionError(BookingStatus target, decimal paid, decimal total) => target switch
    {
        BookingStatus.CheckedIn when total - paid > 0.004m =>
            "Liquida el total de la reserva antes de hacer el check-in; un anticipo no es suficiente.",
        BookingStatus.CheckedOut when total - paid > 0.004m =>
            $"Liquida el saldo pendiente de {Money.FormatExact(total - paid)} antes de hacer el check-out.",
        _ => null
    };

    public static string? TransitionError(Booking booking, BookingStatus target)
        => TransitionError(target, booking.Paid, booking.Total);

    public static void RequirePayment(BookingStatus target, decimal paid, decimal total)
    {
        if (TransitionError(target, paid, total) is { } error) throw new InvalidOperationException(error);
    }
}
