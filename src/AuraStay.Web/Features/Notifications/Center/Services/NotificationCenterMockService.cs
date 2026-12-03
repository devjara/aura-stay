using AuraStay.Web.Features.Notifications.Center.Models;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>
/// El centro de notificaciones con el que nació la pantalla. Ninguna prueba
/// envía solicitudes HTTP, mensajes ni correos.
/// </summary>
/// <remarks>
/// Ya no la sirve: la pantalla lee de <see cref="NotificationCenterService"/>.
/// Sigue existiendo como <b>fuente de la semilla</b> y banco de pruebas. Los
/// eventos salen de <see cref="NotificationCatalog"/> y la validación de
/// endpoints de <see cref="NotificationRules"/>, compartidos con el servicio
/// real.
/// </remarks>
public sealed class NotificationCenterMockService
{
    private readonly List<AlertCard> _alerts = [];
    private readonly List<EventRuleRow> _rules = [];
    private readonly List<WebhookEndpointCard> _endpoints = [];
    private readonly List<WebhookDeliveryRow> _deliveries = [];

    public NotificationCenterMockService()
    {
        foreach (var e in NotificationCatalog.Events)
            _rules.Add(new() { Key = e.Key, Name = e.Name, Group = e.Group, Module = e.Module, Destination = e.Destination, Code = e.SampleCode, Panel = e.Panel, Email = e.Email, Webhook = e.Webhook, SampleJson = e.SampleJson });

        _endpoints.Add(new() { Name = "n8n Producción · WhatsApp Concierge & Limpieza", Url = "https://n8n.aurastay.example/webhook/aurastay-events", Secret = "mock-production-secret-aurastay-2026", Events = _rules.Where(x => x.Webhook).Select(x => x.Key).ToHashSet(), LastHttpStatus = 200, LastTriggeredAtUtc = DateTime.UtcNow.AddMinutes(-4) });
        _endpoints.Add(new() { Name = "n8n Respaldo · Alertas Críticas", Url = "https://n8n-backup.aurastay.example/webhook/critical-alerts", Secret = "mock-backup-secret-aurastay-2026", Events = ["ical.sync_error", "booking.cancelled", "ops.lost_item_found"], LastHttpStatus = 200, LastTriggeredAtUtc = DateTime.UtcNow.AddMinutes(-12) });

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

        // Los dos del chat del huésped nombran la unidad y el folio, y mandan
        // al hilo: lo que escribió el huésped no se copia aquí.
        AddAlert("Mensaje del huésped · Cabaña Marea", "Cabaña Marea escribió en el chat. El mensaje está en Atención al huésped, reserva AUR-2026-0010.", "guestcare.message_received", 31, true);
        AddAlert("Servicio pedido · Cabaña Marea", "Cabaña Marea pidió un servicio desde el portal. El detalle está en Atención al huésped, reserva AUR-2026-0010.", "guestcare.service_requested", 54, true);

        for (var i = 0; i < 12; i++)
        {
            var rule = _rules.Where(x => x.Webhook).ElementAt(i % 10);
            var endpoint = _endpoints.LastOrDefault(x => x.Events.Contains(rule.Key)) ?? _endpoints[0];
            _deliveries.Add(new() { EndpointId = endpoint.Id, EndpointName = endpoint.Name, Event = rule.Key, Payload = rule.SampleJson, CreatedAtUtc = DateTime.UtcNow.AddMinutes(-4 - i * 21), HttpStatus = i == 3 ? 500 : 200, LatencyMs = i == 3 ? 1208 : 128 + i * 7 });
        }
    }

    /// <summary>La prioridad la pone el evento, como en el servicio real.</summary>
    private void AddAlert(string title, string message, string key, int minutes, bool read)
    {
        var rule = Rule(key);
        _alerts.Add(new() { Title = title, Message = message, Module = rule.Module, Code = rule.Code, Destination = rule.Destination, EventKey = key, CreatedAtUtc = DateTime.UtcNow.AddMinutes(-minutes), IsRead = read, Priority = NotificationCatalog.Find(key)!.Priority });
    }
    public Task<IReadOnlyList<AlertCard>> GetAlertsAsync() => Task.FromResult<IReadOnlyList<AlertCard>>(_alerts.OrderByDescending(x => x.CreatedAtUtc).ToArray());
    public Task<IReadOnlyList<EventRuleRow>> GetRulesAsync() => Task.FromResult<IReadOnlyList<EventRuleRow>>(_rules.ToArray());
    public Task<IReadOnlyList<WebhookEndpointCard>> GetEndpointsAsync() => Task.FromResult<IReadOnlyList<WebhookEndpointCard>>(_endpoints.ToArray());
    public Task<IReadOnlyList<WebhookDeliveryRow>> GetDeliveriesAsync() => Task.FromResult<IReadOnlyList<WebhookDeliveryRow>>(_deliveries.OrderByDescending(x => x.RetriedAtUtc ?? x.CreatedAtUtc).ToArray());
    public Task<NotificationKpis> GetKpisAsync()
    {
        var recent = _deliveries.Where(x => (x.RetriedAtUtc ?? x.CreatedAtUtc) >= DateTime.UtcNow.AddHours(-24)).ToArray();
        return Task.FromResult(new NotificationKpis(_alerts.Count(x => !x.IsRead), _rules.Count(x => x.Active), _rules.Count, _endpoints.Count(x => x.Active && x.Healthy), _endpoints.Count, recent.Count(x => x.Successful), recent.Count(x => !x.Successful)));
    }
    public Task SetReadAsync(Guid id, bool read) { (_alerts.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("No se encontró la alerta.")).IsRead = read; return Task.CompletedTask; }
    public Task MarkAllReadAsync() { foreach (var alert in _alerts) alert.IsRead = true; return Task.CompletedTask; }
    public Task SetRuleChannelAsync(RuleChannelChange change)
    {
        var rule = Rule(change.Event);
        switch (change.Channel) { case NotificationChannel.Panel: rule.Panel = change.Enabled; break; case NotificationChannel.Email: rule.Email = change.Enabled; break; case NotificationChannel.Webhook: rule.Webhook = change.Enabled; break; }
        return Task.CompletedTask;
    }
    public Task<int> TestRuleAsync(string key)
    {
        var rule = Rule(key);
        if (!rule.Active) throw new InvalidOperationException("Activa al menos un canal para probar este evento.");
        if (rule.Panel) _alerts.Insert(0, new() { Title = $"Prueba · {rule.Name}", Message = $"Evento de prueba para {rule.Code}. Alerta simulada en el panel.", Module = rule.Module, Code = rule.Code, Destination = rule.Destination, Priority = AlertPriority.Informational });
        var targets = rule.Webhook ? _endpoints.Where(x => x.Active && x.Events.Contains(key)).ToArray() : [];
        foreach (var endpoint in targets) Deliver(endpoint, key, rule.SampleJson);
        return Task.FromResult(targets.Length);
    }
    public Task SetEndpointActiveAsync(Guid id, bool active) { Endpoint(id).Active = active; return Task.CompletedTask; }
    public Task<WebhookEndpointCard> SaveEndpointAsync(WebhookEndpointCard draft)
    {
        var saved = NotificationRules.NormalizeEndpoint(draft);
        var index = _endpoints.FindIndex(x => x.Id == saved.Id);
        if (index < 0) _endpoints.Add(saved); else { var previous = _endpoints[index]; if (previous.Url != saved.Url) { saved.LastHttpStatus = null; saved.LastTriggeredAtUtc = null; } _endpoints[index] = saved; }
        return Task.FromResult(saved);
    }
    public Task DeleteEndpointAsync(Guid id) { _endpoints.Remove(Endpoint(id)); return Task.CompletedTask; }
    public Task<EndpointProbeResult> ProbeDraftAsync(WebhookEndpointCard draft) { NotificationRules.ValidateEndpoint(draft); return Task.FromResult(new EndpointProbeResult(200, 128)); }
    public Task<EndpointProbeResult> TestEndpointAsync(Guid id)
    {
        var endpoint = Endpoint(id);
        if (!endpoint.Active) throw new InvalidOperationException("Activa el webhook antes de enviar una prueba.");
        var key = NotificationRules.FirstEvent(endpoint);
        Deliver(endpoint, key, Rule(key).SampleJson);
        return Task.FromResult(new EndpointProbeResult(200, 128));
    }
    public Task<int> TestConnectionsAsync()
    {
        var endpoints = _endpoints.Where(x => x.Active).ToArray();
        foreach (var endpoint in endpoints) { var key = NotificationRules.FirstEvent(endpoint); Deliver(endpoint, key, Rule(key).SampleJson); }
        return Task.FromResult(endpoints.Length);
    }
    public Task RetryAsync(Guid id)
    {
        var delivery = _deliveries.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("No se encontró el envío.");
        if (delivery.Successful) throw new InvalidOperationException("Este envío ya fue entregado.");
        var endpoint = Endpoint(delivery.EndpointId);
        if (!endpoint.Active) throw new InvalidOperationException("Activa el webhook antes de reintentar.");
        delivery.PreviousHttpStatus = delivery.HttpStatus; delivery.HttpStatus = 200; delivery.LatencyMs = 142; delivery.Attempts++; delivery.RetriedAtUtc = DateTime.UtcNow;
        endpoint.LastHttpStatus = 200; endpoint.LastTriggeredAtUtc = DateTime.UtcNow;
        return Task.CompletedTask;
    }
    public static string GenerateSecret() => NotificationRules.GenerateSecret();
    private void Deliver(WebhookEndpointCard endpoint, string key, string payload)
    {
        _deliveries.Insert(0, new() { EndpointId = endpoint.Id, EndpointName = endpoint.Name, Event = key, Payload = payload, HttpStatus = 200, LatencyMs = 128 });
        endpoint.LastHttpStatus = 200; endpoint.LastTriggeredAtUtc = DateTime.UtcNow;
    }
    private EventRuleRow Rule(string key) => _rules.FirstOrDefault(x => x.Key == key) ?? throw new InvalidOperationException("No se encontró el evento.");
    private WebhookEndpointCard Endpoint(Guid id) => _endpoints.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("El webhook ya no está disponible. El historial se conserva para consulta.");
}
