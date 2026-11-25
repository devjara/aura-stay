using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>Una transición permitida, ya resuelta a etiqueta e icono para la UI.</summary>
public sealed record BookingTransition(
    BookingStatus Target,
    string Label,
    string Icon,
    string ButtonClass);

/// <summary>
/// Máquina de estados de la reserva. Es la versión mock de
/// <c>BookingLifecycleService</c>: la UI nunca decide qué botones mostrar,
/// solo pinta lo que esto devuelve.
/// </summary>
public static class BookingLifecycle
{
    public static IReadOnlyList<BookingTransition> AllowedFrom(BookingStatus status) => status switch
    {
        BookingStatus.Pending =>
        [
            new(BookingStatus.Confirmed, "Confirmar reserva", "ti ti-circle-check", "btn-success"),
            new(BookingStatus.Cancelled, "Cancelar", "ti ti-ban", "btn-outline-danger")
        ],

        BookingStatus.Confirmed =>
        [
            new(BookingStatus.CheckedIn, "Registrar Check-in", "ti ti-login", "btn-primary"),
            new(BookingStatus.Cancelled, "Cancelar", "ti ti-ban", "btn-outline-danger")
        ],

        BookingStatus.CheckedIn =>
        [
            new(BookingStatus.CheckedOut, "Registrar Check-out", "ti ti-logout", "btn-secondary")
        ],

        // Estados terminales.
        BookingStatus.CheckedOut => [],
        BookingStatus.Cancelled => [],
        _ => []
    };

    public static bool CanTransition(BookingStatus from, BookingStatus to) =>
        AllowedFrom(from).Any(t => t.Target == to);

    /// <summary>Siguiente transición "natural", para el menú rápido (...) de la tabla.</summary>
    public static BookingTransition? NextSuggested(BookingStatus status) =>
        AllowedFrom(status).FirstOrDefault();

    public static bool IsTerminal(BookingStatus status) => AllowedFrom(status).Count == 0;
}
