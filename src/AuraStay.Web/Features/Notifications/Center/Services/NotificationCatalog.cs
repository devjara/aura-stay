using AuraStay.Web.Features.Automation;
using AuraStay.Web.Features.Notifications.Center.Models;
using AuraStay.Web.Features.Restaurant.TableService.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>Un evento que el sistema sabe disparar.</summary>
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
/// Los veintiocho eventos que puede emitir AuraStay.
/// </summary>
public static class NotificationCatalog
{
    public static readonly IReadOnlyList<EventDefinition> Events =
    [
        Define("booking.created", "Nueva solicitud de reserva", "Hospitality & Pagos", "Reservas", "/hospitality/bookings", "AUR-2026-0087", true, false, true, new { bookingCode = "AUR-2026-0087", guestName = "Camila Toledo", unit = "Suite Aura", arrivalDate = "2026-12-04", departureDate = "2026-12-07", status = "pending", total = 9000, currency = "MXN" }),
        Define("booking.confirmed", "Reserva confirmada", "Hospitality & Pagos", "Reservas", "/hospitality/bookings", "AUR-2026-0087", true, false, true, new { bookingCode = "AUR-2026-0087", guestName = "Camila Toledo", unit = "Suite Aura", arrivalDate = "2026-12-04", departureDate = "2026-12-07", status = "confirmed", total = 9000, currency = "MXN" }),
        Define("booking.cancelled", "Reserva cancelada", "Hospitality & Pagos", "Reservas", "/hospitality/bookings", "AUR-2026-0091", true, false, true, new { bookingCode = "AUR-2026-0091", guestName = "Diego Herrera", unit = "Habitación 204", arrivalDate = "2026-12-10", departureDate = "2026-12-12", status = "cancelled", total = 3600, currency = "MXN" }),
        Define("payment.received", "Pago recibido", "Hospitality & Pagos", "Pagos", "/operation/payments", "AUR-2026-0087", true, false, true, new { bookingCode = "AUR-2026-0087", guestName = "Camila Toledo", unit = "Suite Aura", amount = 4500, currency = "MXN", method = "transfer", balance = 4500 }),
        Define("payment.refunded", "Reembolso registrado", "Hospitality & Pagos", "Pagos", "/operation/payments", "AUR-2026-0091", false, false, false, new { bookingCode = "AUR-2026-0091", guestName = "Diego Herrera", unit = "Habitación 204", amount = 1200, currency = "MXN", method = "transfer", balance = 0 }),
        Define(AuraStay.Web.Features.Invoicing.Requests.Services.CustomerDataService.ReceivedEvent, "Datos para factura recibidos", "Hospitality & Pagos", "Facturas", "/invoicing/invoices", "Factura", true, false, false, new { place = "Cabaña Dunas", origin = "portal" }),
        Define("ical.sync_error", "Error de sincronización iCal", "Operación & iCal", "Sincronización iCal", "/operation/ical-sync", "ICAL-0042", true, true, true, new { feedId = "ICAL-0042", provider = "Booking", unit = "Suite Aura", error = "upstream_timeout" }, AlertPriority.Critical),
        Define("ical.sync_completed", "Sincronización iCal completada", "Operación & iCal", "Sincronización iCal", "/operation/ical-sync", "ICAL-0041", false, false, false, new { feedId = "ICAL-0041", unit = "Villa Palma", importedEvents = 3 }),
        Define("ops.unit_ready", "Unidad lista para recibir huéspedes", "Operación & iCal", "Reservas", "/hospitality/units", "UNIT-0204", true, false, true, new { unitCode = "UNIT-0204", unit = "Habitación 204", status = "ready" }, AlertPriority.Informational),
        Define("events.private_inquiry_created", "Solicitud de evento privado", "Eventos & Restaurante", "Eventos", "/events/leads", "EVT-0065", true, true, true, new { title = "Boda de Ana y Diego", type = "Boda", clientName = "Ana y Diego", eventDate = "2026-12-14", guests = 65, total = 35000, coordinator = new { name = "Valeria Sosa", email = "valeria@ejemplo.com" } }),
        Define("events.assigned", "Evento asignado a su coordinador", "Eventos & Restaurante", "Eventos", "/events/leads", "Evento", true, true, true, new { title = "Boda de Ana y Diego", type = "Boda", clientName = "Ana y Diego", eventDate = "2026-12-14", guests = 65, total = 35000, coordinator = new { name = "Valeria Sosa", email = "valeria@ejemplo.com" } }),
        Define("events.confirmed", "Evento privado confirmado", "Eventos & Restaurante", "Eventos", "/events/agenda", "EVT-0064", true, false, true, new { title = "Boda de Ana y Diego", type = "Boda", clientName = "Ana y Diego", eventDate = "2026-12-14", guests = 65, total = 35000, coordinator = new { name = "Valeria Sosa", email = "valeria@ejemplo.com" } }, AlertPriority.Informational),
        Define(ReminderPublisher.PrivateEvent, "Evento privado por atender", "Eventos & Restaurante", "Eventos", "/events/leads", "Evento", true, false, true, new { property = "Aura Cabañas", currency = "MXN", totalUnits = 6, stage = "upcoming", title = "Boda de Ana y Diego", type = "Boda", clientName = "Ana y Diego", eventDate = "2026-12-11", guests = 60, guestsListed = 40, coordinator = new { name = "Valeria Sosa", email = "valeria@ejemplo.com" }, nights = 2, freeUnits = Array.Empty<object>(), daysLeft = 7, balance = 12000, pending = new[] { "Menú definitivo" } }),
        Define("restaurant.reservation_created", "Nueva reserva de mesa", "Eventos & Restaurante", "Restaurante", "/restaurant/table-bookings", "REST-0128", true, false, true, new { reservationCode = "REST-0128", guestName = "Valeria Ríos", partySize = 4, time = "20:30" }),
        Define(AuraStay.Web.Features.Services.GuestCare.Chat.PortalTableService.ChangedEvent, "Cambio en una reserva de mesa", "Eventos & Restaurante", "Restaurante", "/restaurant/table-bookings", "Mesa", true, false, false, new { change = "changed", guestName = "Valeria Ríos", partySize = 4, date = "2026-12-04", time = "20:30", restaurant = "Brasa & Mar" }),
        Define(TableAlerts.OrderSent, "Comanda nueva en cocina", "Eventos & Restaurante", "Cocina", "/restaurant/service", "Mesa", true, false, false, new { restaurant = "Brasa & Mar", guestName = "Valeria Ríos", time = "20:30", hasAllergies = true, items = new[] { new { name = "Rib eye", quantity = 2, seat = 1, notes = "término medio" } } }),
        Define(TableAlerts.OrderReady, "Platillo listo para servir", "Eventos & Restaurante", "Restaurante", "/restaurant/service", "Mesa", true, false, false, new { restaurant = "Brasa & Mar", guestName = "Valeria Ríos", time = "20:30", hasAllergies = false, items = new[] { new { name = "Rib eye", quantity = 2, seat = 1, notes = "término medio" } } }),
        Define("ops.luggage_updated", "Equipaje registrado / entregado", "Equipaje & Resguardo", "Equipaje", "/luggage/storage", "EQ-0042", true, false, true, new { ticketCode = "EQ-0042", guestName = "Diego Herrera", pieces = 2, status = "delivered" }),
        Define("ops.lost_item_found", "Objeto perdido hallado", "Equipaje & Resguardo", "Equipaje", "/luggage/lost-property", "OP-0112", true, true, true, new { itemCode = "OP-0112", description = "Cargador USB-C Apple", location = "Suite Aura", storage = "Estante B · Bolsa 12" }),
        Define("ops.storage_expiring", "Resguardo próximo a vencer", "Equipaje & Resguardo", "Equipaje", "/luggage/lost-property", "OP-0113", true, false, true, new { itemCode = "OP-0113", description = "Lentes de sol", location = "Beach Club", storage = "Estante B · Bolsa 12", highValue = false, deadline = "2026-12-07", daysRemaining = 3 }),

        Define("guestcare.message_received", "Mensaje nuevo del huésped", "Atención al huésped", "Atención al huésped", "/services/guest-care", "AUR-2026-0010", true, false, false, new { bookingCode = "AUR-2026-0010", unit = "Cabaña Marea" }),
        Define("guestcare.service_requested", "Servicio pedido desde el portal", "Atención al huésped", "Atención al huésped", "/services/guest-care", "SRV-8001", true, false, false, new { orderCode = "SRV-8001", bookingCode = "AUR-2026-0010", unit = "Cabaña Marea" }),
        Define(GuestCareAlerts.AssignedEvent, "Pedido asignado a su responsable", "Atención al huésped", "Atención al huésped", "/services/guest-care", "SRV-8001", true, false, false, new { orderCode = "SRV-8001", unit = "Cabaña Marea", area = "Spa", items = "1× Masaje relajante" }),
        Define("ops.housekeeping_requested", "Pedido del huésped para Housekeeping", "Atención al huésped", "Housekeeping", "/hospitality/units", "SRV-8001", true, false, false, new { orderCode = "SRV-8001", unit = "Cabaña Marea", items = "2× Toallas" }),
        Define("ops.supply_low", "Insumo agotado o en mínimo", "Operación & iCal", "Insumos", "/hospitality/supplies", "INS-004", true, false, false, new { sku = "INS-004", name = "Shampoo amenidad", stock = 0, minimum = 12, unit = "pzas" }),

        Define(DailyEventPublisher.Summary, "Resumen del día", "Hospitality & Pagos", "Reservas", "/hospitality/bookings", "Hoy", false, false, true, new { date = "2026-12-04", property = "Aura Cabañas", currency = "MXN", arrivals = new[] { new { bookingCode = "AUR-2026-0087", guestName = "Camila Toledo", unit = "Suite Aura", guests = 2, balance = 4500 } }, departures = Array.Empty<object>(), pendingCount = 1, pendingAmount = 4500, freeTonight = new[] { "Villa Palma" }, unitsForSale = 8 }, AlertPriority.Informational),
        Define(DailyEventPublisher.EmptyNights, "Noches vacías por ofrecer", "Hospitality & Pagos", "Oportunidades", "/hospitality/opportunities", "Hoy", false, false, true, new { date = "2026-12-04", property = "Aura Cabañas", currency = "MXN", totalNights = 2, totalAmount = 3000, offers = new[] { new { unit = "Villa Palma", from = "2026-12-05", to = "2026-12-07", nights = 2, currentPrice = 1800, offerPrice = 1500, minPrice = 1300, reason = "Es mañana y sigue libre." } } }),
        Define(DailyEventPublisher.StrongDates, "Fechas fuertes con unidades libres", "Hospitality & Pagos", "Oportunidades", "/hospitality/opportunities", "Semana", false, false, true, new { date = "2026-12-04", property = "Aura Cabañas", currency = "MXN", offers = new[] { new { name = "Año Nuevo", unit = "Villa Palma", from = "2026-12-30", to = "2027-01-02", nights = 3, currentPrice = 1800, offerPrice = 2250, maxPrice = 2600 } } })
    ];

    public static EventDefinition? Find(string key) => Events.FirstOrDefault(x => x.Key == key);

    public static bool Exists(string key) => Events.Any(x => x.Key == key);

    private static EventDefinition Define(
        string key, string name, string group, string module, string destination, string code,
        bool panel, bool email, bool webhook, object data, AlertPriority priority = AlertPriority.Operational) =>
        new(key, name, group, module, destination, code, priority, panel, email, webhook, NotificationDisplay.Payload(key, data, Guid.Empty));
}
