using System.Net;
using System.Net.Http.Json;
using System.Net.Mail;
using System.Text.Json.Serialization;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Common.Email;

/// <summary>
/// El buzón de pruebas (Mailpit): recibe los correos completos en la propia
/// máquina y no se los entrega a nadie.
/// </summary>
public sealed class TestInboxTransport(IHttpClientFactory factory, IOptions<EmailOptions> options, ILogger<TestInboxTransport> log) : IEmailTransport
{
    public const string HttpClientName = "test-inbox";

    /// <summary>Cómo empieza el id de lo que quedó en el buzón de pruebas. El historial lo usa para no darlo por enviado.</summary>
    public const string IdPrefix = "inbox-";

    public bool SendsForReal => false;

    public string? TestInboxUrl => options.Value.TestInbox?.ToString();

    public async Task<EmailSendResult> SendAsync(OutgoingEmail email, CancellationToken ct = default)
    {
        if (options.Value.TestInbox is not { } inbox)
            return EmailSendResult.Permanent("El buzón de pruebas no está configurado.");
        if (!MailAddress.TryCreate(email.From, out var from))
            return EmailSendResult.Permanent("El remitente no es una dirección válida.");

        var body = new SendBody(
            new(from.Address, from.DisplayName),
            [new(email.To, email.ToName)],
            email.ReplyTo is { Length: > 0 } reply ? [new(reply, null)] : null,
            email.Subject,
            email.Html,
            email.Text,
            [ResendClient.TagValue(email.Kind)]);

        try
        {
            using var response = await factory.CreateClient(HttpClientName).PostAsJsonAsync(new Uri(inbox, "api/v1/send"), body, ct);
            if (response.IsSuccessStatusCode)
                return EmailSendResult.Sent($"{IdPrefix}{email.Id:N}");

            log.LogWarning("El buzón de pruebas rechazó el correo {Kind} ({Status}).", email.Kind, (int)response.StatusCode);
            var error = $"El buzón de pruebas respondió {(int)response.StatusCode}.";
            return response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.RequestTimeout || (int)response.StatusCode >= 500
                ? EmailSendResult.Transient(error)
                : EmailSendResult.Permanent(error);
        }
        catch (HttpRequestException)
        {
            return EmailSendResult.Transient("El buzón de pruebas está apagado.");
        }
        catch (TaskCanceledException) when (!ct.IsCancellationRequested)
        {
            return EmailSendResult.Transient("El buzón de pruebas no respondió a tiempo.");
        }
    }

    private sealed record Address(
        [property: JsonPropertyName("Email")] string Email,
        [property: JsonPropertyName("Name"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Name);

    private sealed record SendBody(
        [property: JsonPropertyName("From")] Address From,
        [property: JsonPropertyName("To")] Address[] To,
        [property: JsonPropertyName("ReplyTo"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] Address[]? ReplyTo,
        [property: JsonPropertyName("Subject")] string Subject,
        [property: JsonPropertyName("HTML")] string Html,
        [property: JsonPropertyName("Text")] string Text,
        [property: JsonPropertyName("Tags")] string[] Tags);
}
