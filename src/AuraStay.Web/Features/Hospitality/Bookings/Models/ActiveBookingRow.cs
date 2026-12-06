using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Bookings.Models;

/// <summary>Qué le toca a una reserva en un día dado.</summary>
public enum DayMovement
{
    /// <summary>Llega ese día.</summary>
    Arrival,

    /// <summary>Sale ese día.</summary>
    Departure,

    /// <summary>Ni llega ni sale: duerme aquí esa noche.</summary>
    InHouse,

    /// <summary>Llega otro día, más adelante.</summary>
    Upcoming
}

/// <summary>
/// Una fila del padrón de reservas activas: lo que hace falta para atender
/// la reserva con una hoja de cálculo si el sistema no está disponible.
/// </summary>
/// <remarks>
/// El estado es el del dominio y no el <see cref="BookingStatus"/> de la
/// vista: el padrón se arma directo de la base.
/// </remarks>
public sealed record ActiveBookingRow(
    string BookingCode,
    string Guest,
    string? Phone,
    string Unit,
    DayMovement Movement,
    D.BookingStatus Status,
    DateOnly CheckIn,
    DateOnly CheckOut,
    TimeOnly CheckInTime,
    TimeOnly CheckOutTime,
    int Adults,
    int Children,
    decimal Balance,
    string Currency,
    string? SpecialRequests);

/// <summary>Los textos del padrón, en castellano llano.</summary>
public static class ActiveBookingLabels
{
    public static string Movement(DayMovement movement) => movement switch
    {
        DayMovement.Arrival => "Llegada",
        DayMovement.Departure => "Salida",
        DayMovement.InHouse => "En casa",
        _ => "Próxima"
    };

    public static string Status(D.BookingStatus status) => status switch
    {
        D.BookingStatus.Pending => "Pendiente",
        D.BookingStatus.Confirmed => "Confirmada",
        D.BookingStatus.CheckedIn => "Hospedado",
        D.BookingStatus.CheckedOut => "Ya salió",
        _ => "Cancelada"
    };
}
