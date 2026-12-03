using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Xunit;

namespace AuraStay.Tests.Services;

/// <summary>
/// Qué avisos del chat llegan a la campana del personal, y qué dicen.
/// </summary>
/// <remarks>
/// La regla de fondo: suena lo que nace del huésped. Lo que hace el personal
/// no se le anuncia al personal.
/// </remarks>
public sealed class GuestCareAlertsTests
{
    private static readonly Guid Property = Guid.NewGuid();
    private static readonly Guid Booking = Guid.NewGuid();

    private static ChatEvent Event(ChatAuthor author, ChatEventKind kind, bool isInternal = false) =>
        new(Property, Booking, Guid.NewGuid(), author, isInternal, kind);

    /// <summary>Un mensaje del huésped es lo que tiene que sonar.</summary>
    [Fact]
    public void A_guest_message_asks_for_a_staff_alert()
    {
        var chatEvent = Event(ChatAuthor.Guest, ChatEventKind.Message);
        Assert.Equal(GuestCareAlerts.MessageEvent, GuestCareAlerts.EventKeyFor(chatEvent));
        Assert.True(GuestCareAlerts.ShouldChime(chatEvent));
    }

    /// <summary>
    /// Un pedido del portal también suena: puede llegar sin una sola palabra
    /// escrita, y alguien tiene que atenderlo.
    /// </summary>
    [Fact]
    public void A_service_requested_from_the_portal_asks_for_a_staff_alert()
    {
        var chatEvent = Event(ChatAuthor.System, ChatEventKind.OrderPlaced);
        Assert.Equal(GuestCareAlerts.ServiceEvent, GuestCareAlerts.EventKeyFor(chatEvent));
        Assert.True(GuestCareAlerts.ShouldChime(chatEvent));
    }

    /// <summary>
    /// La nota interna del personal no sale en el portal, y tampoco suena: la
    /// escribió quien oiría la campana.
    /// </summary>
    [Fact]
    public void An_internal_note_is_silent()
    {
        Assert.Null(GuestCareAlerts.EventKeyFor(Event(ChatAuthor.Staff, ChatEventKind.Message, isInternal: true)));
        Assert.Null(GuestCareAlerts.EventKeyFor(Event(ChatAuthor.Guest, ChatEventKind.Message, isInternal: true)));
    }

    /// <summary>La respuesta del personal no se le anuncia al personal.</summary>
    [Fact]
    public void A_staff_reply_is_silent()
    {
        var chatEvent = Event(ChatAuthor.Staff, ChatEventKind.Message);
        Assert.Null(GuestCareAlerts.EventKeyFor(chatEvent));
        Assert.False(GuestCareAlerts.ShouldChime(chatEvent));
    }

    /// <summary>
    /// Que recepción mueva o cancele un pedido no vuelve a sonar. Era el caso
    /// que no se podía distinguir antes de <c>ChatEventKind</c>: avanzar un
    /// pedido y revocar un PIN llegaban igual.
    /// </summary>
    [Fact]
    public void An_order_moved_by_the_front_desk_is_silent()
    {
        Assert.Null(GuestCareAlerts.EventKeyFor(Event(ChatAuthor.System, ChatEventKind.OrderUpdated)));
        Assert.Null(GuestCareAlerts.EventKeyFor(Event(ChatAuthor.System, ChatEventKind.Session)));
    }

    /// <summary>
    /// <b>El aviso no repite lo que escribió el huésped.</b> Dice la unidad y
    /// el folio, y manda a la pantalla. Copiar el texto a
    /// <c>notify.Notifications</c> lo sacaría de las reglas de retención del
    /// chat.
    /// </summary>
    [Fact]
    public void The_alert_points_at_the_thread_instead_of_repeating_it()
    {
        var title = GuestCareAlerts.Title(GuestCareAlerts.MessageEvent, "Cabaña Marea");
        var body = GuestCareAlerts.Body(GuestCareAlerts.MessageEvent, "Cabaña Marea", "AUR-2026-0010");

        Assert.Contains("Cabaña Marea", title);
        Assert.Contains("Cabaña Marea", body);
        Assert.Contains("AUR-2026-0010", body);
        Assert.Contains("Atención al huésped", body);

        var service = GuestCareAlerts.Body(GuestCareAlerts.ServiceEvent, "Cabaña Marea", "AUR-2026-0010");
        Assert.Contains("servicio", service);
        Assert.NotEqual(body, service);
    }

    /// <summary>
    /// Los dos eventos existen en el catálogo, porque si no el centro de
    /// notificaciones no sabría emitirlos.
    /// </summary>
    [Fact]
    public void Both_guest_care_events_live_in_the_catalog()
    {
        foreach (var key in new[] { GuestCareAlerts.MessageEvent, GuestCareAlerts.ServiceEvent })
        {
            var definition = NotificationCatalog.Find(key);
            Assert.NotNull(definition);
            Assert.True(definition.Panel, "El aviso del panel es el motivo de estos eventos.");
            Assert.False(definition.Webhook, "El webhook se emite dentro de la petición del huésped: llega apagado.");
            Assert.Equal("/services/guest-care", definition.Destination);
        }
    }

    /// <summary>
    /// <b>El aviso lleva al hilo de esa estancia</b>, y el del pedido a su pestaña.
    /// </summary>
    /// <remarks>
    /// La reserva ya estaba guardada en <c>RelatedEntityId</c> desde el primer
    /// día; lo que faltaba era proyectarla. Sin esto el aviso dejaba a
    /// recepción en la bandeja, buscando a mano cuál de las conversaciones era
    /// la que acababa de sonar.
    /// </remarks>
    [Fact]
    public void A_chat_alert_opens_the_thread_of_its_stay()
    {
        const string page = "/services/guest-care";
        var booking = Guid.NewGuid();

        Assert.Equal($"{page}?bookingId={booking:D}",
            GuestCareAlerts.Destination(GuestCareAlerts.MessageEvent, page, booking));

        Assert.Equal($"{page}?bookingId={booking:D}&tab=orders",
            GuestCareAlerts.Destination(GuestCareAlerts.ServiceEvent, page, booking));
    }

    /// <summary>
    /// El aviso de un pedido abre el pedido exacto, no solo la pestaña.
    /// </summary>
    /// <remarks>
    /// Posible desde que los pedidos viven en la base y su id no cambia al
    /// reiniciar. Un mensaje no lleva pedido aunque se le pase uno.
    /// </remarks>
    [Fact]
    public void A_service_alert_opens_its_exact_order()
    {
        const string page = "/services/guest-care";
        var booking = Guid.NewGuid();
        var order = Guid.NewGuid();

        Assert.Equal($"{page}?bookingId={booking:D}&tab=orders&orderId={order:D}",
            GuestCareAlerts.Destination(GuestCareAlerts.ServiceEvent, page, booking, order));

        Assert.Equal($"{page}?bookingId={booking:D}",
            GuestCareAlerts.Destination(GuestCareAlerts.MessageEvent, page, booking, order));
    }

    /// <summary>
    /// Sin reserva que abrir, el destino del catálogo y nada inventado.
    /// </summary>
    /// <remarks>
    /// Los avisos de prueba del botón «Probar» no tienen registro detrás, y los
    /// de los demás módulos no se tocan: un pago no se abre en el chat.
    /// </remarks>
    [Fact]
    public void An_alert_without_a_stay_keeps_the_destination_of_its_event()
    {
        const string page = "/services/guest-care";

        Assert.Equal(page, GuestCareAlerts.Destination(GuestCareAlerts.MessageEvent, page, null));
        Assert.Equal(page, GuestCareAlerts.Destination(GuestCareAlerts.MessageEvent, page, Guid.Empty));
        Assert.Equal("/hospitality/payments", GuestCareAlerts.Destination("payment.received", "/hospitality/payments", Guid.NewGuid()));
    }

    /// <summary>
    /// La campana acotada de recepción enseña los dos avisos del chat y nada más.
    /// </summary>
    /// <remarks>
    /// Quien tiene <c>bookings: ver</c> y no <c>notifications: ver</c> oye lo
    /// que el huésped pide, pero no ve los pagos ni los errores de iCal. Si
    /// algún día se añade un tercer evento al chat, esta prueba obliga a
    /// decidir si entra también en esa campana.
    /// </remarks>
    [Fact]
    public void The_reception_bell_is_scoped_to_the_two_chat_events()
    {
        Assert.Equal([GuestCareAlerts.MessageEvent, GuestCareAlerts.ServiceEvent], GuestCareAlerts.Events);

        var others = NotificationCatalog.Events.Where(e => !GuestCareAlerts.Events.Contains(e.Key)).ToArray();
        Assert.NotEmpty(others);
        Assert.DoesNotContain(others, e => e.Module == "Atención al huésped");
    }
}
