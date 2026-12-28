using System.Security.Cryptography;
using System.Text;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Notifications.Center.Models;

namespace AuraStay.Web.Features.Notifications.Center.Services;

/// <summary>
/// Las reglas del centro de notificaciones que aplica el servicio sobre SQL.
/// </summary>
public static class NotificationRules
{
    /// <summary>Cabecera con la firma HMAC del cuerpo, para que n8n compruebe el origen.</summary>
    public const string SignatureHeader = "X-AuraStay-Signature";

    /// <summary>Cabecera con la clave del evento.</summary>
    public const string EventHeader = "X-AuraStay-Event";

    /// <summary>Cabecera con el id de la entrega, para que el receptor descarte duplicados.</summary>
    public const string DeliveryHeader = "X-AuraStay-Delivery";

    /// <summary>Tope del nombre, el mismo de la columna.</summary>
    public const int NameMaxLength = 120;

    /// <summary>Tope de la dirección, el mismo de la columna.</summary>
    public const int UrlMaxLength = 500;

    /// <summary>Caracteres de un secreto generado: 32 bytes en hexadecimal.</summary>
    public const int SecretLength = 64;

    private const string NamePunctuation = " .,-–—·_()&/:#+'";
    private const string UrlPunctuation = "-._~:/?=&%+";

    /// <summary>
    /// Valida y sanea un endpoint antes de guardarlo.
    /// </summary>
    public static WebhookEndpointCard NormalizeEndpoint(WebhookEndpointCard draft)
    {
        var clean = draft.Copy();
        clean.Name = InputSanitizer.Text(clean.Name) ?? "";
        clean.Url = clean.Url.Trim();

        ValidateEndpoint(clean);

        if (EventsProblem(clean.Events) is { } problem)
            throw new InvalidOperationException(problem);

        return clean;
    }

    /// <summary>
    /// Comprueba lo que hace falta para enviar: nombre, dirección y secreto.
    /// </summary>
    public static void ValidateEndpoint(WebhookEndpointCard endpoint)
    {
        if ((NameProblem(endpoint.Name) ?? UrlProblem(endpoint.Url) ?? SecretProblem(endpoint.Secret)) is { } problem)
            throw new InvalidOperationException(problem);
    }

    /// <summary>Qué le falta al nombre, o <c>null</c> si sirve.</summary>
    public static string? NameProblem(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "Escribe un nombre descriptivo.";

        if (name.Length > NameMaxLength)
            return $"El nombre admite hasta {NameMaxLength} caracteres.";

        if (!name.All(IsNameCharacter))
            return "El nombre solo admite letras, números y puntuación básica.";

        return name.Any(char.IsLetterOrDigit) ? null : "El nombre necesita al menos una letra o un número.";
    }

    /// <summary>Qué le falta a la dirección, o <c>null</c> si sirve.</summary>
    public static string? UrlProblem(string? url)
    {
        var value = url?.Trim() ?? "";
        if (value.Length == 0)
            return "Escribe la URL del endpoint.";

        if (value.Length > UrlMaxLength)
            return $"La URL admite hasta {UrlMaxLength} caracteres.";

        if (!value.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            return "La URL debe empezar por https://.";

        if (value.Contains('@'))
            return "La URL no puede llevar usuario ni contraseña.";

        if (!value.All(IsUrlCharacter))
            return "La URL tiene caracteres que no se permiten.";

        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && uri.HostNameType == UriHostNameType.Dns
            && uri.Host.Contains('.')
            && HasValidEscapes(value)
                ? null
                : "Escribe una URL completa, como https://n8n.ejemplo.com/webhook/avisos.";
    }

    /// <summary>Solo vale un secreto con la forma de los que genera <see cref="GenerateSecret"/>.</summary>
    public static string? SecretProblem(string? secret) =>
        string.IsNullOrEmpty(secret) ? "Genera el secreto de firma."
        : secret.Length == SecretLength && secret.All(char.IsAsciiHexDigitLower) ? null
        : "Este secreto no lo generó AuraStay. Genera uno nuevo.";

    /// <summary>Qué le falta a la lista de eventos, o <c>null</c> si sirve.</summary>
    public static string? EventsProblem(IReadOnlyCollection<string> events) =>
        events.Count == 0 || events.Any(x => !NotificationCatalog.Exists(x)) ? "Selecciona al menos un evento válido." : null;

    /// <summary>Quita del nombre, mientras se escribe, lo que no se admite.</summary>
    public static string CleanName(string? raw) => Keep(raw, IsNameCharacter, NameMaxLength);

    /// <summary>Quita de la dirección lo que no se admite. La arroba y la almohadilla se quedan, para avisar.</summary>
    public static string CleanUrl(string? raw) => Keep(raw, c => IsUrlCharacter(c) || c is '@' or '#', UrlMaxLength);

    private static bool IsNameCharacter(char c) => char.IsLetterOrDigit(c) || NamePunctuation.Contains(c);

    private static bool IsUrlCharacter(char c) => char.IsAsciiLetterOrDigit(c) || UrlPunctuation.Contains(c);

    private static string Keep(string? raw, Func<char, bool> allowed, int max) =>
        string.Concat((raw ?? "").Where(allowed).Take(max));

    private static bool HasValidEscapes(string url)
    {
        for (var i = url.IndexOf('%'); i >= 0; i = url.IndexOf('%', i + 1))
        {
            if (i + 2 >= url.Length || !char.IsAsciiHexDigit(url[i + 1]) || !char.IsAsciiHexDigit(url[i + 2]))
                return false;
        }

        return true;
    }

    /// <summary>32 bytes aleatorios en hexadecimal: 64 caracteres.</summary>
    public static string GenerateSecret() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(32));

    /// <summary>
    /// La firma que viaja en <see cref="SignatureHeader"/>: <c>sha256=</c> y el
    /// HMAC-SHA256 del cuerpo exacto, en hexadecimal.
    /// </summary>
    public static string Sign(string secret, string body) =>
        "sha256=" + Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(body)));

    /// <summary>Los eventos de un endpoint en el orden del catálogo, no en el del conjunto.</summary>
    public static string FirstEvent(WebhookEndpointCard endpoint) =>
        NotificationCatalog.Events.First(e => endpoint.Events.Contains(e.Key)).Key;
}
