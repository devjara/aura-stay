using AuraStay.Web.Features.Notifications.Center.Models;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>Un evento que el sistema sabe disparar.</summary>
/// <param name="SampleCode">Folio de ejemplo para la prueba y la vista previa del JSON.</param>
/// <param name="Priority">Con qué prioridad entra al panel. Es del evento, no de cada alerta.</param>
public sealed record EventDefinition(
    string Key,
    string Name,
    string Group,
    string Module,
    string Destination,
    string SampleCode,
    AlertPriority Priority,
    bool Panel,
    bool Email,
    bool Webhook,
    string SampleJson);

/// <summary>
/// Los dieciséis eventos que puede emitir AuraStay.
/// </summary>
/// <remarks>
/// <para>
/// <b>Es código y no una tabla</b>, porque cada evento existe solo si hay un
/// punto del programa que lo dispara. Una fila nueva en la base no haría que
/// nadie lo emitiera. Lo que sí es de cada propiedad —qué canales tiene
/// encendidos— vive en <c>notify.EventRules</c>.
/// </para>
/// <para>
/// Los canales de aquí son los <b>valores por defecto</b>: los que ve una
/// propiedad que todavía no ha tocado esa regla. Lo usan el mock, el servicio
/// y la semilla, para que no haya tres listas que acaben discrepando.
/// </para>
/// <para>
/// La prioridad sale del evento y no se guarda por alerta: un error de iCal
/// siempre pide acción y una unidad lista nunca la pide.
/// </para>
/// </remarks>
public static class NotificationCatalog
{
    public static readonly IReadOnlyList<EventDefinition> Events =
    [
        Define("booking.created", "Nueva solicitud de reserva", "Hospitality & Pagos", "Reservas", "/hospitality/bookings", "AUR-2026-0087", true, false, true, new { bookingCode = "AUR-2026-0087", guestName = "Camila Toledo", unit = "Suite Aura", arrivalDate = "2026-12-04" }),
        Define("booking.confirmed", "Reserva confirmada", "Hospitality & Pagos", "Reservas", "/hospitality/bookings", "AUR-2026-0087", true, true, true, new { bookingCode = "AUR-2026-0087", guestName = "Camila Toledo", unit = "Suite Aura", status = "confirmed" }),
        Define("booking.cancelled", "Reserva cancelada", "Hospitality & Pagos", "Reservas", "/hospitality/bookings", "AUR-2026-0091", true, true, true, new { bookingCode = "AUR-2026-0091", unit = "Habitación 204", reason = "Cambio de fechas" }),
        Define("payment.received", "Pago recibido", "Hospitality & Pagos", "Pagos", "/hospitality/payments", "AUR-2026-0087", true, true, true, new { bookingCode = "AUR-2026-0087", amount = 4500, currency = "MXN", method = "transfer" }),
        Define("payment.refunded", "Reembolso registrado", "Hospitality & Pagos", "Pagos", "/hospitality/payments", "AUR-2026-0091", false, false, false, new { bookingCode = "AUR-2026-0091", amount = 1200, currency = "MXN" }),
        Define("ical.sync_error", "Error de sincronización iCal", "Operación & iCal", "Sincronización iCal", "/hospitality/ical-sync", "ICAL-0042", true, true, true, new { feedId = "ICAL-0042", provider = "Booking", unit = "Suite Aura", error = "upstream_timeout" }, AlertPriority.Critical),
        Define("ical.sync_completed", "Sincronización iCal completada", "Operación & iCal", "Sincronización iCal", "/hospitality/ical-sync", "ICAL-0041", false, false, false, new { feedId = "ICAL-0041", unit = "Villa Palma", importedEvents = 3 }),
        Define("ops.unit_ready", "Unidad lista para recibir huéspedes", "Operación & iCal", "Reservas", "/hospitality/units", "UNIT-0204", true, false, true, new { unitCode = "UNIT-0204", unit = "Habitación 204", status = "ready" }, AlertPriority.Informational),
        Define("events.private_inquiry_created", "Solicitud de evento privado", "Eventos & Restaurante", "Eventos", "/events/leads", "EVT-0065", true, true, true, new { inquiryCode = "EVT-0065", type = "Boda privada", guests = 65, eventDate = "2026-12-14" }),
        Define("events.confirmed", "Evento privado confirmado", "Eventos & Restaurante", "Eventos", "/events/agenda", "EVT-0064", true, false, true, new { eventCode = "EVT-0064", guests = 28, location = "Beach Club" }, AlertPriority.Informational),
        Define("restaurant.reservation_created", "Nueva reserva de mesa", "Eventos & Restaurante", "Restaurante", "/restaurant/table-bookings", "REST-0128", true, false, true, new { reservationCode = "REST-0128", guestName = "Valeria Ríos", partySize = 4, time = "20:30" }),
        Define("ops.luggage_updated", "Equipaje registrado / entregado", "Equipaje & Resguardo", "Equipaje", "/luggage/storage", "EQ-0042", true, false, true, new { ticketCode = "EQ-0042", guestName = "Diego Herrera", pieces = 2, status = "delivered" }),
        Define("ops.lost_item_found", "Objeto perdido hallado", "Equipaje & Resguardo", "Equipaje", "/luggage/lost-property", "OP-0112", true, true, true, new { itemCode = "OP-0112", description = "Cargador USB-C Apple", location = "Suite Aura", storage = "Estante B · Bolsa 12" }),
        Define("ops.storage_expiring", "Resguardo próximo a vencer", "Equipaje & Resguardo", "Equipaje", "/luggage/lost-property", "OP-0113", false, false, false, new { itemCode = "OP-0113", daysRemaining = 3, location = "Beach Club" }),

        // El texto del huésped nunca viaja en estos dos eventos: el aviso dice
        // la unidad y el folio, y el hilo se lee en la pantalla. Copiarlo aquí
        // lo sacaría de las reglas de retención del chat (`guestcarechat.md`,
        // sección 2).
        //
        // El webhook llega apagado a propósito: estos dos eventos se emiten
        // dentro de la petición del huésped, así que encenderlo hace que su
        // mensaje espere al POST (hasta WebhookSender.Timeout, 5 s).
        Define("guestcare.message_received", "Mensaje nuevo del huésped", "Atención al huésped", "Atención al huésped", "/services/guest-care", "AUR-2026-0010", true, false, false, new { bookingCode = "AUR-2026-0010", unit = "Cabaña Marea" }),
        Define("guestcare.service_requested", "Servicio pedido desde el portal", "Atención al huésped", "Atención al huésped", "/services/guest-care", "SRV-8001", true, false, false, new { orderCode = "SRV-8001", bookingCode = "AUR-2026-0010", unit = "Cabaña Marea" })
    ];

    public static EventDefinition? Find(string key) => Events.FirstOrDefault(x => x.Key == key);

    public static bool Exists(string key) => Events.Any(x => x.Key == key);

    private static EventDefinition Define(
        string key, string name, string group, string module, string destination, string code,
        bool panel, bool email, bool webhook, object data, AlertPriority priority = AlertPriority.Operational) =>
        new(key, name, group, module, destination, code, priority, panel, email, webhook, NotificationDisplay.Payload(key, data));
}
