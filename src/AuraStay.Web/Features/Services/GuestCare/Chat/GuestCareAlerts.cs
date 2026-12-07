using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>
/// Qué avisos del chat merecen una notificación al personal, y con qué texto.
/// </summary>
public static class GuestCareAlerts
{
    /// <summary>El huésped escribió en el chat.</summary>
    public const string MessageEvent = "guestcare.message_received";

    /// <summary>El huésped pidió un servicio desde el portal.</summary>
    public const string ServiceEvent = "guestcare.service_requested";

    /// <summary>
    /// Los dos eventos del chat, para acotar la campana de quien solo atiende huéspedes.
    /// </summary>
    public static readonly string[] Events = [MessageEvent, ServiceEvent];

    /// <summary>
    /// A dónde lleva el aviso: al hilo de esa estancia, no a la pantalla a secas.
    /// </summary>
    public static string Destination(string eventKey, string fallback, Guid? bookingId, Guid? orderId = null)
    {
        if (bookingId is not { } id || id == Guid.Empty) return fallback;
        if (eventKey != MessageEvent && eventKey != ServiceEvent) return fallback;

        var thread = $"{fallback}?bookingId={id:D}";
        if (eventKey != ServiceEvent) return thread;

        return orderId is { } order && order != Guid.Empty
            ? $"{thread}&tab=orders&orderId={order:D}"
            : $"{thread}&tab=orders";
    }

    /// <summary>
    /// Qué evento del catálogo le toca a un aviso del chat.
    /// </summary>
    public static string? EventKeyFor(ChatEvent chatEvent) => chatEvent switch
    {
        { Kind: ChatEventKind.Message, Author: ChatAuthor.Guest, IsInternal: false } => MessageEvent,
        { Kind: ChatEventKind.OrderPlaced } => ServiceEvent,
        _ => null
    };

    /// <summary>Si ese aviso tiene que sonar en el panel.</summary>
    public static bool ShouldChime(ChatEvent chatEvent) => EventKeyFor(chatEvent) is not null;

    /// <summary>El título que ve el personal en la campana.</summary>
    public static string Title(string eventKey, string unit) => eventKey == ServiceEvent
        ? $"Servicio pedido · {unit}"
        : $"Mensaje del huésped · {unit}";

    /// <summary>El cuerpo del aviso. Dice dónde está el detalle, no lo repite.</summary>
    public static string Body(string eventKey, string unit, string bookingCode) => eventKey == ServiceEvent
        ? $"{unit} pidió un servicio desde el portal. El detalle está en Atención al huésped, reserva {bookingCode}."
        : $"{unit} escribió en el chat. El mensaje está en Atención al huésped, reserva {bookingCode}.";
}
