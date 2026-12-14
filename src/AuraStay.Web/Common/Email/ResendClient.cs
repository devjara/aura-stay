using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Common.Email;

/// <summary>Un registro DNS que pide el proveedor para verificar un dominio.</summary>
public sealed record DnsRecord(string Purpose, string Type, string Name, string Value, string? Priority, string Status);

/// <summary>Un dominio en el proveedor, con su estado y los registros que faltan.</summary>
public sealed record ProviderDomain(string Id, string Name, string Status, IReadOnlyList<DnsRecord> Records);

/// <summary>Un fallo del proveedor que se le puede contar al usuario.</summary>
public sealed class EmailProviderException(string message) : Exception(message);

/// <summary>Los dominios propios de las propiedades, dados de alta en el proveedor.</summary>
public interface IEmailDomainRegistry
{
    bool IsConfigured { get; }
    Task<ProviderDomain> CreateAsync(string domain, CancellationToken ct = default);
    Task<ProviderDomain> GetAsync(string id, CancellationToken ct = default);
    Task VerifyAsync(string id, CancellationToken ct = default);
    Task DeleteAsync(string id, CancellationToken ct = default);
}

/// <summary>
/// La API de Resend por HTTP, sin SDK: el envío de correos y el alta y
/// verificación de dominios.
/// </summary>
public sealed class ResendClient(IHttpClientFactory factory, IOptions<EmailOptions> options, ILogger<ResendClient> log)
    : IEmailTransport, IEmailDomainRegistry
{
    public const string HttpClientName = "resend";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public bool SendsForReal => options.Value.SendsForReal;
    public bool IsConfigured => options.Value.SendsForReal;

    public async Task<EmailSendResult> SendAsync(OutgoingEmail email, CancellationToken ct = default)
    {
        var body = new SendBody(
            email.From,
            [email.ToName is { Length: > 0 } name ? $"{EmailSenderRules.DisplayName(name)} <{email.To}>" : email.To],
            email.Subject,
            email.Html,
            email.Text,
            email.ReplyTo,
            [new("kind", TagValue(email.Kind))]);

        using var request = Request(HttpMethod.Post, "emails", body);
        request.Headers.Add("Idempotency-Key", email.Id.ToString("N"));

        HttpResponseMessage response;
        try
        {
            response = await factory.CreateClient(HttpClientName).SendAsync(request, ct);
        }
        catch (HttpRequestException ex)
        {
            return EmailSendResult.Transient($"Sin conexión con Resend: {ex.Message}");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return EmailSendResult.Transient("Resend no respondió a tiempo.");
        }

        using (response)
        {
            if (response.IsSuccessStatusCode)
            {
                var sent = await response.Content.ReadFromJsonAsync<IdBody>(Json, ct);
                return EmailSendResult.Sent(sent?.Id);
            }

            var error = await ErrorAsync(response, ct);
            var retryable = response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout
                || (int)response.StatusCode >= 500;

            log.LogWarning("Resend rechazó el correo {Kind} ({Status}): {Error}", email.Kind, (int)response.StatusCode, error);
            return retryable ? EmailSendResult.Transient(error) : EmailSendResult.Permanent(error);
        }
    }

    public async Task<ProviderDomain> CreateAsync(string domain, CancellationToken ct = default) =>
        Map(await CallAsync<DomainBody>(HttpMethod.Post, "domains", new { name = domain }, ct));

    public async Task<ProviderDomain> GetAsync(string id, CancellationToken ct = default) =>
        Map(await CallAsync<DomainBody>(HttpMethod.Get, $"domains/{Uri.EscapeDataString(id)}", null, ct));

    public Task VerifyAsync(string id, CancellationToken ct = default) =>
        CallAsync<IdBody>(HttpMethod.Post, $"domains/{Uri.EscapeDataString(id)}/verify", null, ct);

    public Task DeleteAsync(string id, CancellationToken ct = default) =>
        CallAsync<IdBody>(HttpMethod.Delete, $"domains/{Uri.EscapeDataString(id)}", null, ct);

    /// <summary>Las etiquetas de Resend solo aceptan letras, números, guion y guion bajo.</summary>
    public static string TagValue(string value)
    {
        var chars = value.Select(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' ? c : '_').ToArray();
        return chars.Length == 0 ? "none" : new string(chars);
    }

    private HttpRequestMessage Request(HttpMethod method, string path, object? body)
    {
        var request = new HttpRequestMessage(method, path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", options.Value.ResendApiKey);
        if (body is not null)
            request.Content = JsonContent.Create(body, options: Json);
        return request;
    }

    private async Task<T> CallAsync<T>(HttpMethod method, string path, object? body, CancellationToken ct)
    {
        if (!IsConfigured)
            throw new EmailProviderException("El envío de correo no está configurado en esta instalación.");

        using var request = Request(method, path, body);
        HttpResponseMessage response;
        try
        {
            response = await factory.CreateClient(HttpClientName).SendAsync(request, ct);
        }
        catch (HttpRequestException)
        {
            throw new EmailProviderException("No hubo conexión con el proveedor de correo. Inténtalo en unos minutos.");
        }

        using (response)
        {
            if (!response.IsSuccessStatusCode)
            {
                var error = await ErrorAsync(response, ct);
                log.LogWarning("Resend respondió {Status} a {Method} {Path}: {Error}", (int)response.StatusCode, method, path, error);
                throw new EmailProviderException(response.StatusCode switch
                {
                    HttpStatusCode.NotFound => "El proveedor de correo ya no tiene ese dominio.",
                    HttpStatusCode.TooManyRequests => "El proveedor de correo pidió esperar. Inténtalo en un minuto.",
                    _ => $"El proveedor de correo rechazó la operación: {error}"
                });
            }

            return (await response.Content.ReadFromJsonAsync<T>(Json, ct))!;
        }
    }

    private static async Task<string> ErrorAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct);
        try
        {
            var error = JsonSerializer.Deserialize<ErrorBody>(text, Json);
            if (!string.IsNullOrWhiteSpace(error?.Message))
                text = error.Message;
        }
        catch (JsonException)
        {
        }

        text = string.IsNullOrWhiteSpace(text) ? $"HTTP {(int)response.StatusCode}" : text.Trim();
        return text.Length > 300 ? text[..300] : text;
    }

    private static ProviderDomain Map(DomainBody body) => new(
        body.Id,
        body.Name,
        body.Status ?? "not_started",
        [.. (body.Records ?? []).Select(r => new DnsRecord(r.Record ?? "", r.Type ?? "", r.Name ?? "", r.Value ?? "", r.Priority?.ToString(), r.Status ?? "not_started"))]);

    private sealed record SendBody(
        string From,
        string[] To,
        string Subject,
        string Html,
        string Text,
        [property: JsonPropertyName("reply_to")] string? ReplyTo,
        TagBody[] Tags);

    private sealed record TagBody(string Name, string Value);
    private sealed record IdBody(string? Id);
    private sealed record ErrorBody(string? Message, string? Name);

    private sealed record DomainBody(string Id, string Name, string? Status, RecordBody[]? Records);

    private sealed record RecordBody(string? Record, string? Name, string? Type, string? Value, string? Status, JsonElement? Priority);
}
