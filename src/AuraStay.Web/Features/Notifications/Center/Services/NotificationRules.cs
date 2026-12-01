using System.Security.Cryptography;
using System.Text;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Notifications.Center.Models;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>
/// Las reglas del centro de notificaciones que comparten el mock y el
/// servicio sobre SQL.
/// </summary>
/// <remarks>
/// Mismo motivo que <c>LostPropertyRules</c>: escritas una sola vez, las
/// pruebas del mock cubren también lo que se ejecuta contra la base.
/// </remarks>
public static class NotificationRules
{
    /// <summary>Cabecera con la firma HMAC del cuerpo, para que n8n compruebe el origen.</summary>
    public const string SignatureHeader = "X-AuraStay-Signature";

    /// <summary>Cabecera con la clave del evento.</summary>
    public const string EventHeader = "X-AuraStay-Event";

    /// <summary>Cabecera con el id de la entrega, para que el receptor descarte duplicados.</summary>
    public const string DeliveryHeader = "X-AuraStay-Delivery";

    /// <summary>
    /// Valida y sanea un endpoint antes de guardarlo.
    /// </summary>
    /// <returns>Una copia saneada; el borrador del formulario no se toca.</returns>
    public static WebhookEndpointCard NormalizeEndpoint(WebhookEndpointCard draft)
    {
        var clean = draft.Copy();
        clean.Name = InputSanitizer.Text(clean.Name, 120)?.Trim() ?? "";
        clean.Url = clean.Url.Trim();
        clean.Secret = clean.Secret.Trim();

        ValidateEndpoint(clean);

        if (clean.Events.Count == 0 || clean.Events.Any(x => !NotificationCatalog.Exists(x)))
            throw new InvalidOperationException("Selecciona al menos un evento válido.");

        if (clean.Secret.Length is < 16 or > 256)
            throw new InvalidOperationException("El secreto debe tener entre 16 y 256 caracteres.");

        return clean;
    }

    /// <summary>
    /// Nombre presente y URL HTTPS absoluta sin credenciales incrustadas.
    /// </summary>
    /// <remarks>
    /// Que el destino no sea una dirección interna <b>no se comprueba aquí</b>
    /// sino al conectar (<see cref="WebhookSender"/>): un nombre que hoy resuelve
    /// a una IP pública puede resolver mañana a <c>127.0.0.1</c>, y solo el
    /// momento de abrir el socket dice la verdad.
    /// </remarks>
    public static void ValidateEndpoint(WebhookEndpointCard endpoint)
    {
        if (string.IsNullOrWhiteSpace(endpoint.Name))
            throw new InvalidOperationException("Escribe un nombre descriptivo.");

        if (!Uri.TryCreate(endpoint.Url.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme != Uri.UriSchemeHttps
            || string.IsNullOrEmpty(uri.Host)
            || !string.IsNullOrEmpty(uri.UserInfo))
            throw new InvalidOperationException("Escribe una URL HTTPS válida y sin credenciales incrustadas.");
    }

    /// <summary>32 bytes aleatorios en hexadecimal: 64 caracteres.</summary>
    public static string GenerateSecret() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// La firma que viaja en <see cref="SignatureHeader"/>: <c>sha256=</c> y el
    /// HMAC-SHA256 del cuerpo exacto, en hexadecimal.
    /// </summary>
    /// <remarks>
    /// Se firma el cuerpo tal como sale, byte a byte. Si el receptor
    /// re-serializa el JSON antes de comprobarla, la firma no cuadrará aunque
    /// el contenido sea el mismo.
    /// </remarks>
    public static string Sign(string secret, string body) =>
        "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body)));

    /// <summary>Los eventos de un endpoint en el orden del catálogo, no en el del conjunto.</summary>
    public static string FirstEvent(WebhookEndpointCard endpoint) =>
        NotificationCatalog.Events.First(e => endpoint.Events.Contains(e.Key)).Key;
}
