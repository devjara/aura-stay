using AuraStay.Web.Features.Notifications.Center.Models;
using AuraStay.Web.Features.Notifications.Center.Services;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>Las reglas, los webhooks, los avisos y las entregas que se siembran en la base de pruebas.</summary>
public sealed class NotificationSeed
{
    public List<AlertCard> Alerts { get; } = [];
    public List<EventRuleRow> Rules { get; } = [];
    public List<WebhookEndpointCard> Endpoints { get; } = [];
    public List<WebhookDeliveryRow> Deliveries { get; } = [];

    public NotificationSeed()
    {
        foreach (var e in NotificationCatalog.Events)
            Rules.Add(new() { Key = e.Key, Name = e.Name, Group = e.Group, Module = e.Module, Destination = e.Destination, Code = e.SampleCode, Panel = e.Panel, Email = e.Email, Webhook = e.Webhook, SampleJson = e.SampleJson });

        Endpoints.Add(new() { Name = "n8n Producción · WhatsApp Concierge & Limpieza", Url = "https://n8n.aurastay.example/webhook/aurastay-events", Secret = "seed-production-secret-aurastay-2026", Events = Rules.Where(x => x.Webhook).Select(x => x.Key).ToHashSet(), LastHttpStatus = 200, LastTriggeredAtUtc = DateTime.UtcNow.AddMinutes(-4) });
        Endpoints.Add(new() { Name = "n8n Respaldo · Alertas Críticas", Url = "https://n8n-backup.aurastay.example/webhook/critical-alerts", Secret = "seed-backup-secret-aurastay-2026", Events = ["ical.sync_error", "booking.cancelled", "ops.lost_item_found"], LastHttpStatus = 200, LastTriggeredAtUtc = DateTime.UtcNow.AddMinutes(-12) });

        AddAlert("Pago recibido", "Se registró una transferencia por $4,500 MXN para Camila Toledo.", "payment.received", 4, false);
        AddAlert("Error al sincronizar feed iCal", "Booking no respondió al sincronizar el calendario de Suite Aura. Requiere revisión.", "ical.sync_error", 8, false);
        AddAlert("Nueva solicitud de boda privada", "Solicitud para 65 invitados en Beach Club el 14 dic 2026.", "events.private_inquiry_created", 12, false);
        AddAlert("Objeto perdido hallado", "Cargador USB-C Apple encontrado en Suite Aura y resguardado en Estante B · Bolsa 12.", "ops.lost_item_found", 18, false);
        AddAlert("Reserva confirmada", "Camila Toledo confirmó su estancia en Suite Aura para el 4 de diciembre.", "booking.confirmed", 24, false);
        AddAlert("Nueva reserva de mesa", "Valeria Ríos reservó para 4 personas a las 20:30 en Restaurante.", "restaurant.reservation_created", 38, true);
        AddAlert("Equipaje entregado", "Se entregaron 2 piezas a Diego Herrera en recepción.", "ops.luggage_updated", 65, true);
        AddAlert("Unidad lista", "Habitación 204 está lista para recibir a sus próximos huéspedes.", "ops.unit_ready", 96, true);
        AddAlert("Reserva cancelada", "Se liberó la disponibilidad de Habitación 204 por cambio de fechas.", "booking.cancelled", 125, true);
        AddAlert("Evento privado confirmado", "Cena privada para 28 personas confirmada en Beach Club.", "events.confirmed", 180, true);

        AddAlert("Mensaje del huésped · Cabaña Marea", "Cabaña Marea escribió en el chat. El mensaje está en Atención al huésped, reserva AUR-2026-0010.", "guestcare.message_received", 31, true);
        AddAlert("Servicio pedido · Cabaña Marea", "Cabaña Marea pidió un servicio desde el portal. El detalle está en Atención al huésped, reserva AUR-2026-0010.", "guestcare.service_requested", 54, true);
        AddAlert("Pedido · Cabaña Marea", "2× Toallas.", "ops.housekeeping_requested", 54, true);
        AddAlert("Insumo agotado · Shampoo amenidad", "Ya no queda Shampoo amenidad. El mínimo es 12 pzas.", "ops.supply_low", 70, true);

        for (var i = 0; i < 12; i++)
        {
            var rule = Rules.Where(x => x.Webhook).ElementAt(i % 10);
            var endpoint = Endpoints.LastOrDefault(x => x.Events.Contains(rule.Key)) ?? Endpoints[0];
            Deliveries.Add(new() { EndpointId = endpoint.Id, EndpointName = endpoint.Name, Event = rule.Key, Payload = rule.SampleJson, CreatedAtUtc = DateTime.UtcNow.AddMinutes(-4 - i * 21), HttpStatus = i == 3 ? 500 : 200, LatencyMs = i == 3 ? 1208 : 128 + i * 7 });
        }
    }

    /// <summary>La prioridad la pone el evento, como en el servicio.</summary>
    private void AddAlert(string title, string message, string key, int minutes, bool read)
    {
        var rule = Rules.First(r => r.Key == key);
        Alerts.Add(new() { Title = title, Message = message, Module = rule.Module, Code = rule.Code, Destination = rule.Destination, EventKey = key, CreatedAtUtc = DateTime.UtcNow.AddMinutes(-minutes), IsRead = read, Priority = NotificationCatalog.Find(key)!.Priority });
    }
}
