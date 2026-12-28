using System.Net;
using AuraStay.Web.Features.Notifications.Center.Models;
using AuraStay.Web.Features.Notifications.Center.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Notifications;

/// <summary>
/// Las reglas del centro de notificaciones, sin base, y la barrera del
/// emisor de webhooks contra destinos internos.
/// </summary>
public sealed class NotificationRulesTests
{
    /// <summary>
    /// La firma es el HMAC-SHA256 del cuerpo exacto. El vector sale del
    /// ejemplo de RFC 4231 (caso 2), así que n8n puede comprobarla con
    /// cualquier implementación estándar.
    /// </summary>
    [Fact]
    public void Signature_matches_the_standard_hmac_sha256()
    {
        Assert.Equal(
            "sha256=5bdcc146bf60754e6a042426089575c75a003f089d2739839dec58b964ec3843",
            NotificationRules.Sign("Jefe", "what do ya want for nothing?"));
    }

    /// <summary>
    /// Ninguna dirección interna pasa: loopback, redes privadas, CGNAT, enlace
    /// local —donde viven los metadatos de la nube— ni sus equivalentes IPv6.
    /// </summary>
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.0.0.5")]
    [InlineData("172.20.1.1")]
    [InlineData("192.168.1.10")]
    [InlineData("100.64.0.1")]
    [InlineData("169.254.169.254")]
    [InlineData("0.0.0.0")]
    [InlineData("::1")]
    [InlineData("fe80::1")]
    [InlineData("fd00::1")]
    [InlineData("::ffff:192.168.1.10")]
    public void Internal_addresses_are_not_public(string ip) =>
        Assert.False(WebhookSender.IsPublic(IPAddress.Parse(ip)));

    [Theory]
    [InlineData("8.8.8.8")]
    [InlineData("172.32.0.1")]
    [InlineData("2606:4700:4700::1111")]
    public void Internet_addresses_are_public(string ip) =>
        Assert.True(WebhookSender.IsPublic(IPAddress.Parse(ip)));

    /// <summary>
    /// De punta a punta: un endpoint que apunta a localhost no recibe nada, y
    /// el envío vuelve como un resultado con el motivo, no como una excepción.
    /// </summary>
    [Fact]
    public async Task Sending_to_localhost_is_blocked_before_connecting()
    {
        var sender = new WebhookSender(new BlockingFactory(), NullLogger<WebhookSender>.Instance);

        var response = await sender.SendAsync("https://127.0.0.1:9/hook", "secreto-de-prueba-123", "ping", Guid.NewGuid(), "{}");

        Assert.Equal(0, response.HttpStatus);
        Assert.False(response.Successful);
        Assert.Contains("Destino no permitido", response.Error);
    }

    /// <summary>Un endpoint no puede suscribirse a un evento que nadie emite.</summary>
    [Fact]
    public void Endpoint_rejects_unknown_events_and_short_secrets()
    {
        var draft = new WebhookEndpointCard { Name = "n8n", Url = "https://n8n.example.com/hook", Secret = NotificationRules.GenerateSecret(), Events = ["booking.created"] };
        Assert.Equal("n8n", NotificationRules.NormalizeEndpoint(draft).Name);

        Assert.Throws<InvalidOperationException>(() => NotificationRules.NormalizeEndpoint(draft with { Events = ["booking.teleported"] }));
        Assert.Throws<InvalidOperationException>(() => NotificationRules.NormalizeEndpoint(draft with { Secret = "corto" }));
        Assert.Throws<InvalidOperationException>(() => NotificationRules.NormalizeEndpoint(draft with { Url = "http://n8n.example.com/hook" }));
        Assert.Throws<InvalidOperationException>(() => NotificationRules.NormalizeEndpoint(draft with { Url = "https://user:pass@n8n.example.com/hook" }));
    }

    /// <summary>El nombre admite puntuación corriente, pero no etiquetas, emoji ni símbolos.</summary>
    [Theory]
    [InlineData("n8n Producción · WhatsApp Concierge & Limpieza", true)]
    [InlineData("Flujo WhatsApp Huéspedes — n8n", true)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("···", false)]
    [InlineData("<script>alert(1)</script>", false)]
    [InlineData("Avisos 🚀", false)]
    [InlineData("Avisos $%*", false)]
    public void Endpoint_name_accepts_only_plain_text(string name, bool valid) =>
        Assert.Equal(valid, NotificationRules.NameProblem(name) is null);

    /// <summary>Solo direcciones HTTPS completas, con un dominio y sin caracteres fuera de lugar.</summary>
    [Theory]
    [InlineData("https://n8n.example.com/webhook/aurastay-avisos", true)]
    [InlineData("https://n8n.example.com:5678/hook?a=1&b=dos%20tres", true)]
    [InlineData("", false)]
    [InlineData("http://n8n.example.com/hook", false)]
    [InlineData("https://", false)]
    [InlineData("https://localhost/hook", false)]
    [InlineData("https://127.0.0.1/hook", false)]
    [InlineData("https://user:pass@n8n.example.com/hook", false)]
    [InlineData("https://n8n.example.com/<script>", false)]
    [InlineData("https://n8n.example.com/hook con espacio", false)]
    [InlineData("https://n8n.example.com/hook\r\nX-Otra: 1", false)]
    [InlineData("https://n8ñ.example.com/hook", false)]
    [InlineData("https://n8n.example.com/hook#parte", false)]
    [InlineData("https://n8n.example.com/%zz", false)]
    public void Endpoint_url_accepts_only_clean_https_addresses(string url, bool valid) =>
        Assert.Equal(valid, NotificationRules.UrlProblem(url) is null);

    /// <summary>La base guarda 500 caracteres: uno más se rechaza antes de llegar a ella.</summary>
    [Fact]
    public void Endpoint_url_respects_the_column_length()
    {
        var url = "https://n8n.example.com/".PadRight(NotificationRules.UrlMaxLength, 'a');
        Assert.Null(NotificationRules.UrlProblem(url));
        Assert.NotNull(NotificationRules.UrlProblem(url + "a"));
    }

    /// <summary>Un secreto escrito a mano no vale, por largo que sea.</summary>
    [Fact]
    public void Only_generated_secrets_are_accepted()
    {
        Assert.Null(NotificationRules.SecretProblem(NotificationRules.GenerateSecret()));
        Assert.NotEqual(NotificationRules.GenerateSecret(), NotificationRules.GenerateSecret());
        Assert.NotNull(NotificationRules.SecretProblem(""));
        Assert.NotNull(NotificationRules.SecretProblem("una-frase-larga-escrita-a-mano"));
        Assert.NotNull(NotificationRules.SecretProblem(new string('z', NotificationRules.SecretLength)));
    }

    /// <summary>
    /// Mientras se escribe se quita lo que no se admite. La arroba se queda: quitarla
    /// convertiría una dirección con usuario en otro dominio que parecería bueno.
    /// </summary>
    [Fact]
    public void Typing_drops_forbidden_characters_but_keeps_the_at_sign()
    {
        Assert.Equal("Avisos b", NotificationRules.CleanName("Avisos <b>🚀"));
        Assert.Equal("https://n8n.example.com/hook", NotificationRules.CleanUrl(" https://n8n.example.com/<ho ok>\n"));
        Assert.NotNull(NotificationRules.UrlProblem(NotificationRules.CleanUrl("https://user@n8n.example.com/hook")));
    }

    /// <summary>Se busca por el nombre que se lee, sin acentos ni mayúsculas, y por la respuesta.</summary>
    [Theory]
    [InlineData("", 3)]
    [InlineData("pago", 1)]
    [InlineData("payment.received", 1)]
    [InlineData("SINCRONIZACION", 1)]
    [InlineData("respaldo", 1)]
    [InlineData("sin respuesta", 1)]
    [InlineData("nada de esto", 0)]
    public void Delivery_search_matches_what_the_row_shows(string search, int expected) =>
        Assert.Equal(expected, new DeliveryFilter { Search = search }.Find(Deliveries).Count);

    /// <summary>Entregados y fallidos se reparten todo lo encontrado.</summary>
    [Fact]
    public void Delivery_outcome_splits_the_found_rows()
    {
        Assert.Equal(3, new DeliveryFilter().Pick(Deliveries).Count);
        Assert.Equal("booking.created", Assert.Single(new DeliveryFilter { Successful = true }.Pick(Deliveries)).Event);
        Assert.Equal(2, new DeliveryFilter { Successful = false }.Pick(Deliveries).Count);
    }

    private static readonly WebhookDeliveryRow[] Deliveries =
    [
        new() { Event = "booking.created", EndpointName = "Avisos", HttpStatus = 200 },
        new() { Event = "payment.received", EndpointName = "Avisos", HttpStatus = 500 },
        new() { Event = "ical.sync_error", EndpointName = "Respaldo", HttpStatus = 0 }
    ];

    /// <summary>
    /// El evento de prueba de un endpoint es el primero del catálogo, no el
    /// primero que salga de un conjunto, cuyo orden no está garantizado.
    /// </summary>
    [Fact]
    public void First_event_follows_catalog_order()
    {
        var endpoint = new WebhookEndpointCard { Events = ["ops.lost_item_found", "booking.cancelled", "ical.sync_error"] };
        Assert.Equal("booking.cancelled", NotificationRules.FirstEvent(endpoint));
    }

    /// <summary>Cada evento del catálogo tiene un JSON de ejemplo que nombra su propia clave.</summary>
    [Fact]
    public void Every_catalog_event_carries_its_own_sample_payload()
    {
        Assert.Equal(20, NotificationCatalog.Events.Count);
        Assert.Equal(NotificationCatalog.Events.Count, NotificationCatalog.Events.Select(e => e.Key).Distinct().Count());
        Assert.All(NotificationCatalog.Events, e => Assert.Contains($"\"{e.Key}\"", e.SampleJson));
    }

    /// <summary>
    /// El webhook lleva la propiedad que lo envía. Antes llevaba siempre la de
    /// los datos de prueba, y un receptor con varias propiedades no sabía de cuál era.
    /// </summary>
    [Fact]
    public void A_webhook_payload_carries_the_sending_property()
    {
        var propertyId = Guid.CreateVersion7();
        var sample = NotificationCatalog.Events[0];

        foreach (var json in new[]
        {
            NotificationDisplay.Payload(sample.Key, new { code = "X" }, propertyId),
            NotificationDisplay.ForProperty(sample.SampleJson, propertyId)
        })
        {
            using var payload = System.Text.Json.JsonDocument.Parse(json);
            Assert.Equal(propertyId, payload.RootElement.GetProperty("propertyId").GetGuid());
        }

        using var forProperty = System.Text.Json.JsonDocument.Parse(NotificationDisplay.ForProperty(sample.SampleJson, propertyId));
        Assert.Equal(sample.Key, forProperty.RootElement.GetProperty("event").GetString());
        Assert.True(forProperty.RootElement.TryGetProperty("data", out _));
    }

    /// <summary>El mismo cliente que configura <c>Program.cs</c>: sin redirecciones y solo IPs públicas.</summary>
    private sealed class BlockingFactory : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            ConnectCallback = WebhookSender.ConnectPublicOnlyAsync
        })
        { Timeout = WebhookSender.Timeout };
    }

    /// <summary>
    /// «Ir al registro» navega a la ruta del evento. Siete eventos apuntaban a
    /// páginas que nunca existieron (<c>/bookings</c>, <c>/payments</c>…) y el
    /// botón acababa en un 404; esto lo detecta en cuanto alguien escribe una.
    /// </summary>
    [Fact]
    public void Every_event_destination_is_an_existing_page()
    {
        var routes = typeof(NotificationCatalog).Assembly.GetTypes()
            .SelectMany(t => t.GetCustomAttributes(typeof(Microsoft.AspNetCore.Components.RouteAttribute), false))
            .Cast<Microsoft.AspNetCore.Components.RouteAttribute>()
            .Select(r => r.Template)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var broken = NotificationCatalog.Events
            .Where(e => !routes.Contains(e.Destination))
            .Select(e => $"{e.Key} → {e.Destination}")
            .ToArray();

        Assert.Empty(broken);
    }
}
