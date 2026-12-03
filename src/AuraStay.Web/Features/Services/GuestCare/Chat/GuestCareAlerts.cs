using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>
/// Qué avisos del chat merecen una notificación al personal, y con qué texto.
/// </summary>
/// <remarks>
/// <para>
/// Reglas puras, sin base y sin pantalla, para que se puedan probar solas.
/// </para>
/// <para>
/// <b>Aquí no entra el texto del huésped.</b> El aviso dice la unidad y el
/// folio, y el mensaje se lee en Atención al huésped. Copiarlo a
/// <c>notify.Notifications</c> sacaría un dato personal de las reglas de
/// retención del chat (<c>guestcarechat.md</c>, sección 2).
/// </para>
/// </remarks>
public static class GuestCareAlerts
{
    /// <summary>El huésped escribió en el chat.</summary>
    public const string MessageEvent = "guestcare.message_received";

    /// <summary>El huésped pidió un servicio desde el portal.</summary>
    public const string ServiceEvent = "guestcare.service_requested";

    /// <summary>
    /// Los dos eventos del chat, para acotar la campana de quien solo atiende huéspedes.
    /// </summary>
    /// <remarks>
    /// Recepción tiene <c>bookings</c> y puede no tener <c>notifications</c>.
    /// Sin esto, o no oía lo que el huésped pide —lo que vacía de sentido el
    /// aviso— o había que darle la campana entera, con los pagos y los errores
    /// de iCal de los demás módulos. Con esto oye lo suyo y solo lo suyo.
    /// </remarks>
    public static readonly string[] Events = [MessageEvent, ServiceEvent];

    /// <summary>
    /// A dónde lleva el aviso: al hilo de esa estancia, no a la pantalla a secas.
    /// </summary>
    /// <remarks>
    /// <para>
    /// La fila de <c>notify.Notifications</c> ya guarda la reserva en
    /// <c>RelatedEntityId</c> —la escribe <c>GuestCareAlertService</c> y la usa
    /// para no repetir avisos sin leer—, así que el destino se arma con ella en
    /// vez de dejar a recepción buscando a mano en la bandeja cuál de las
    /// conversaciones era.
    /// </para>
    /// <para>
    /// <paramref name="fallback"/> es el destino del catálogo, y es lo que sale
    /// cuando no hay reserva que abrir. Un aviso de prueba, por ejemplo, no la
    /// tiene.
    /// </para>
    /// <para>
    /// <b>El aviso de un pedido abre el pedido</b> con <c>&amp;orderId=…</c>,
    /// que la pantalla ya sabe leer. Desde que los pedidos viven en
    /// <c>ops.ServiceOrders</c> su id no cambia al reiniciar; quien llama lo
    /// resuelve por el folio. Sin él, el aviso abre solo la pestaña.
    /// </para>
    /// </remarks>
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
    /// <returns><c>null</c> cuando no hay nada que notificar al personal.</returns>
    /// <remarks>
    /// Solo lo que nace del huésped. Un mensaje del personal, una nota interna,
    /// un pedido que recepción mueve y un PIN revocado no suenan: el personal
    /// ya sabe lo que acaba de hacer.
    /// </remarks>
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
