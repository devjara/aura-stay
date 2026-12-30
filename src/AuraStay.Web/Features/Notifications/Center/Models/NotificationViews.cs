using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using AuraStay.Web.Features.Notifications.Center.Services;

namespace AuraStay.Web.Features.Notifications.Center.Models;

public enum AlertPriority { Critical, Operational, Informational }
public enum NotificationChannel { Panel, Email, Webhook }

public sealed record AlertCard
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Title { get; init; } = "";
    public string Message { get; init; } = "";
    public string Module { get; init; } = "";
    public string Code { get; init; } = "";
    public string Destination { get; init; } = "";

    /// <summary>
    /// El registro del que habla el aviso: la reserva, el evento, la mesa.
    /// </summary>
    public Guid? RelatedId { get; init; }

    /// <summary>El evento que la produjo: <c>booking.confirmed</c>.</summary>
    public string EventKey { get; init; } = "";

    public AlertPriority Priority { get; init; }
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
    public bool IsRead { get; set; }
    public bool IsOverbooking => EventKey == "ical.sync_error"
        && Title.StartsWith("Posible sobreventa", StringComparison.OrdinalIgnoreCase);
    public string PriorityLabel => Priority switch { AlertPriority.Critical => "Crítica / Acción requerida", AlertPriority.Operational => "Operativa", _ => "Informativa" };
    public string Icon => IsOverbooking ? "ri-alarm-warning-line" : Module switch { "Reservas" => "ri-calendar-check-line", "Pagos" => "ri-bank-card-line", "Sincronización iCal" => "ri-calendar-close-line", "Eventos" => "ri-calendar-event-line", "Restaurante" => "ri-restaurant-line", "Cocina" => "ri-fire-line", "Atención al huésped" => "ri-chat-3-line", "Housekeeping" => "ri-hotel-bed-line", "Insumos" => "ri-archive-line", _ => "ri-luggage-cart-line" };
    public string Color => Priority == AlertPriority.Critical ? "danger" : Module switch { "Pagos" => "success", "Eventos" => "info", "Restaurante" or "Insumos" or "Cocina" => "warning", "Atención al huésped" => "secondary", _ => "primary" };
    public string RelativeTime => NotificationDisplay.RelativeTime(CreatedAtUtc);
}

public sealed record EventRuleRow
{
    public string Key { get; init; } = "";
    public string Name { get; init; } = "";
    public string Group { get; init; } = "";
    public string Module { get; init; } = "";
    public string Destination { get; init; } = "";
    public string Code { get; init; } = "";
    public bool Panel { get; set; }
    public bool Email { get; set; }
    public bool Webhook { get; set; }
    public bool Active => Panel || Email || Webhook;
    public string SampleJson { get; init; } = "";
}

public sealed record WebhookEndpointCard
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string Name { get; set; } = "";
    public string Url { get; set; } = "";
    public string Secret { get; set; } = "";
    public HashSet<string> Events { get; set; } = [];
    public bool Active { get; set; } = true;
    public int? LastHttpStatus { get; set; }
    public DateTime? LastTriggeredAtUtc { get; set; }
    public bool Healthy => LastHttpStatus is >= 200 and < 300;
    public string HealthLabel => LastHttpStatus.HasValue ? $"{(Healthy ? "OK" : "Error")} · {LastHttpStatus}" : "Sin probar";
    public WebhookEndpointCard Copy() => this with { Events = [.. Events] };
}

public sealed record WebhookDeliveryRow
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid EndpointId { get; init; }
    public string EndpointName { get; init; } = "";
    public string Event { get; init; } = "";
    public string Payload { get; init; } = "";
    public DateTime CreatedAtUtc { get; init; } = DateTime.UtcNow;
    public int HttpStatus { get; set; }
    public int LatencyMs { get; set; }
    public int Attempts { get; set; } = 1;
    public int? PreviousHttpStatus { get; set; }
    public DateTime? RetriedAtUtc { get; set; }
    public bool Successful => HttpStatus is >= 200 and < 300;
    public string Day => LastAttempt.ToString("d MMM yyyy", Culture);
    public string Hour => LastAttempt.ToString("HH:mm", Culture);

    /// <summary>El nombre del evento como sale en las reglas.</summary>
    public string EventName => NotificationCatalog.Find(Event)?.Name ?? Event;

    /// <summary>Lo que respondió el webhook y cuánto tardó.</summary>
    public string Answer => $"{StatusText(HttpStatus)} · {LatencyMs:N0} ms";

    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-MX");
    private DateTime LastAttempt => (RetriedAtUtc ?? CreatedAtUtc).ToLocalTime();

    /// <summary>El código de respuesta; cero es que no respondió.</summary>
    public static string StatusText(int status) => status switch
    {
        0 => "Sin respuesta",
        >= 200 and < 300 => $"{status} OK",
        _ => $"{status} Error"
    };
}

/// <summary>Lo que se busca en el historial de envíos.</summary>
public sealed record DeliveryFilter
{
    public string Search { get; init; } = "";

    /// <summary>Solo entregados, solo fallidos o, sin valor, todos.</summary>
    public bool? Successful { get; init; }

    /// <summary>Los que coinciden con la búsqueda, sin mirar el resultado.</summary>
    public IReadOnlyList<WebhookDeliveryRow> Find(IReadOnlyList<WebhookDeliveryRow> rows)
    {
        var search = Search.Trim();
        return search.Length == 0 ? rows : [.. rows.Where(x => Has(x.Event) || Has(x.EventName) || Has(x.EndpointName) || Has(x.Answer))];

        bool Has(string text) => CultureInfo.InvariantCulture.CompareInfo.IndexOf(text, search, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0;
    }

    /// <summary>De los encontrados, los del resultado elegido.</summary>
    public IReadOnlyList<WebhookDeliveryRow> Pick(IReadOnlyList<WebhookDeliveryRow> found) =>
        Successful is { } wanted ? [.. found.Where(x => x.Successful == wanted)] : found;
}

public sealed record RuleChannelChange(string Event, NotificationChannel Channel, bool Enabled);
public sealed record EndpointProbeResult(int HttpStatus, int LatencyMs)
{
    public string Label => $"{HttpStatus} {(HttpStatus == 200 ? "OK" : "Error")} · {LatencyMs} ms";
}
public sealed record NotificationKpis(int Unread, int ActiveRules, int TotalRules, int HealthyEndpoints, int TotalEndpoints, int SuccessfulDeliveries, int FailedDeliveries)
{
    public decimal SuccessRate => SuccessfulDeliveries + FailedDeliveries == 0 ? 100 : 100m * SuccessfulDeliveries / (SuccessfulDeliveries + FailedDeliveries);
}

public static class NotificationDisplay
{
    public static readonly string[] Modules = ["Reservas", "Oportunidades", "Pagos", "Sincronización iCal", "Eventos", "Restaurante", "Equipaje", "Atención al huésped", "Housekeeping", "Insumos"];
    public static string RelativeTime(DateTime timestamp)
    {
        var elapsed = DateTime.UtcNow - timestamp;
        return elapsed.TotalMinutes < 1 ? "Ahora" : elapsed.TotalMinutes < 60 ? $"Hace {(int)elapsed.TotalMinutes} min" : elapsed.TotalHours < 24 ? $"Hace {(int)elapsed.TotalHours} h" : $"Hace {(int)elapsed.TotalDays} días";
    }
    private static readonly JsonSerializerOptions Indented = new() { WriteIndented = true, PropertyNamingPolicy = JsonNamingPolicy.CamelCase };

    /// <summary>El cuerpo de un webhook: evento, propiedad que lo emite, hora y datos.</summary>
    public static string Payload(string eventKey, object data, Guid propertyId) => JsonSerializer.Serialize(new
    {
        @event = eventKey,
        propertyId,
        timestampUtc = DateTime.UtcNow,
        data
    }, Indented);

    /// <summary>Un cuerpo de ejemplo del catálogo, firmado con la propiedad que lo envía y la hora actual.</summary>
    public static string ForProperty(string samplePayload, Guid propertyId)
    {
        var node = JsonNode.Parse(samplePayload)!.AsObject();
        node["propertyId"] = propertyId;
        node["timestampUtc"] = DateTime.UtcNow;
        return node.ToJsonString(Indented);
    }
}
