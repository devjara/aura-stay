namespace AuraStay.Web.Features.Hospitality.Bookings.Models;

/// <summary>Estados del ciclo de vida de una reserva (ver <see cref="Services.BookingLifecycle"/>).</summary>
public enum BookingStatus
{
    Pending = 0,
    Confirmed = 1,
    CheckedIn = 2,
    CheckedOut = 3,
    Cancelled = 4
}

/// <summary>Canal por el que entró la reserva.</summary>
public enum BookingSource
{
    WebDirect = 0,
    BookingIcal = 1,
    AirbnbIcal = 2,
    Manual = 3,
    Expedia = 4
}

public enum PaymentMethod
{
    Cash = 0,
    Transfer = 1,
    CardTerminal = 2,
    OnlineGateway = 3
}

/// <summary>Presets del filtro de rango de fechas.</summary>
public enum DateRangePreset
{
    Today = 0,
    ThisWeek = 1,
    ThisMonth = 2,
    Custom = 3
}

/// <summary>
/// Traducción de enums a etiquetas y clases CSS del tema.
/// Vive aquí y no en el markup para que las vistas no repitan switches
/// y un cambio de etiqueta sea un solo sitio.
/// </summary>
public static class BookingDisplay
{
    public static string Label(this BookingStatus status) => status switch
    {
        BookingStatus.Pending => "Pendiente",
        BookingStatus.Confirmed => "Confirmada",
        BookingStatus.CheckedIn => "Check-in",
        BookingStatus.CheckedOut => "Check-out",
        BookingStatus.Cancelled => "Cancelada",
        _ => status.ToString()
    };

    /// <summary>Pill semántica de Vyzor para el estado.</summary>
    public static string PillClass(this BookingStatus status) => status switch
    {
        BookingStatus.Pending => "bg-warning-transparent",
        BookingStatus.Confirmed => "bg-success-transparent",
        BookingStatus.CheckedIn => "bg-info-transparent",
        BookingStatus.CheckedOut => "bg-secondary-transparent",
        BookingStatus.Cancelled => "bg-danger-transparent",
        _ => "bg-light text-default"
    };

    public static string Icon(this BookingStatus status) => status switch
    {
        BookingStatus.Pending => "ti ti-clock",
        BookingStatus.Confirmed => "ti ti-circle-check",
        BookingStatus.CheckedIn => "ti ti-login",
        BookingStatus.CheckedOut => "ti ti-logout",
        BookingStatus.Cancelled => "ti ti-ban",
        _ => "ti ti-point"
    };

    public static string Label(this BookingSource source) => source switch
    {
        BookingSource.WebDirect => "Web Directa",
        BookingSource.BookingIcal => "Booking",
        BookingSource.AirbnbIcal => "Airbnb",
        BookingSource.Manual => "Manual",
        BookingSource.Expedia => "Expedia",
        _ => source.ToString()
    };

    public static string BadgeClass(this BookingSource source) => source switch
    {
        BookingSource.WebDirect => "bg-primary-transparent",
        BookingSource.BookingIcal => "bg-info-transparent",
        BookingSource.AirbnbIcal => "bg-pink-transparent",
        BookingSource.Manual => "bg-light text-default",
        BookingSource.Expedia => "bg-purple-transparent",
        _ => "bg-light text-default"
    };

    public static string Icon(this BookingSource source) => source switch
    {
        BookingSource.WebDirect => "ti ti-world",
        BookingSource.BookingIcal => "ti ti-calendar-share",
        BookingSource.AirbnbIcal => "ti ti-calendar-share",
        BookingSource.Manual => "ti ti-pencil",
        BookingSource.Expedia => "ti ti-plane",
        _ => "ti ti-point"
    };

    public static string Label(this PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "Efectivo",
        PaymentMethod.Transfer => "Transferencia",
        PaymentMethod.CardTerminal => "Terminal",
        PaymentMethod.OnlineGateway => "Pasarela online",
        _ => method.ToString()
    };

    public static string Icon(this PaymentMethod method) => method switch
    {
        PaymentMethod.Cash => "ti ti-cash",
        PaymentMethod.Transfer => "ti ti-building-bank",
        PaymentMethod.CardTerminal => "ti ti-credit-card",
        PaymentMethod.OnlineGateway => "ti ti-world-bolt",
        _ => "ti ti-point"
    };

    public static string Label(this DateRangePreset preset) => preset switch
    {
        DateRangePreset.Today => "Hoy",
        DateRangePreset.ThisWeek => "Esta semana",
        DateRangePreset.ThisMonth => "Este mes",
        DateRangePreset.Custom => "Personalizado",
        _ => preset.ToString()
    };
}
