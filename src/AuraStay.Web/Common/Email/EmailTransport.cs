using Microsoft.Extensions.Options;

namespace AuraStay.Web.Common.Email;

/// <summary>Un correo listo para el proveedor.</summary>
public sealed record OutgoingEmail(
    Guid Id,
    string From,
    string To,
    string? ToName,
    string? ReplyTo,
    string Subject,
    string Html,
    string Text,
    string Kind);

/// <summary>
/// Lo que respondió el proveedor. Si falló, <see cref="Retryable"/> dice si
/// vale la pena volver a intentarlo más tarde.
/// </summary>
public sealed record EmailSendResult(bool Ok, string? ProviderMessageId, string? Error, bool Retryable)
{
    public static EmailSendResult Sent(string? id) => new(true, id, null, false);
    public static EmailSendResult Transient(string error) => new(false, null, error, true);
    public static EmailSendResult Permanent(string error) => new(false, null, error, false);
}

/// <summary>Quien entrega los correos: Resend con clave, el buzón de pruebas en desarrollo o el log.</summary>
public interface IEmailTransport
{
    /// <summary>Si los correos salen de verdad o solo se escriben en el log.</summary>
    bool SendsForReal { get; }

    /// <summary>Dónde se leen los correos si van al buzón de pruebas.</summary>
    string? TestInboxUrl => null;

    Task<EmailSendResult> SendAsync(OutgoingEmail email, CancellationToken ct = default);
}

/// <summary>
/// Sin clave de Resend: deja constancia en el log y da el correo por enviado.
/// El cuerpo, que puede llevar un enlace para fijar contraseña, solo se
/// escribe cuando el panel corre en la máquina de quien desarrolla.
/// </summary>
public sealed class LogEmailTransport(IOptions<EmailOptions> options, ILogger<LogEmailTransport> log) : IEmailTransport
{
    /// <summary>Cómo empieza el id de lo que solo se escribió en el log. El historial lo usa para no darlo por enviado.</summary>
    public const string IdPrefix = "log-";

    public bool SendsForReal => false;

    /// <summary>Si la URL pública del panel es la de la propia máquina.</summary>
    public static bool IsLocal(string publicBaseUrl) =>
        Uri.TryCreate(publicBaseUrl, UriKind.Absolute, out var uri) && uri.IsLoopback;

    public Task<EmailSendResult> SendAsync(OutgoingEmail email, CancellationToken ct = default)
    {
        if (IsLocal(options.Value.PublicBaseUrl))
            log.LogWarning("Correo {Kind} a {To} no enviado: falta la clave de Resend. Asunto: {Subject}. Texto:\n{Text}",
                email.Kind, email.To, email.Subject, email.Text);
        else
            log.LogWarning("Correo {Kind} a {To} no enviado: falta la clave de Resend. Asunto: {Subject}.",
                email.Kind, email.To, email.Subject);

        return Task.FromResult(EmailSendResult.Sent($"{IdPrefix}{email.Id:N}"));
    }
}
