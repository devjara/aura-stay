using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Common.Email;

/// <summary>El remitente y la respuesta de un correo, ya armados.</summary>
public sealed record EmailSender(string From, string? ReplyTo, bool UsesCustomDomain);

/// <summary>
/// Quién firma los correos de una propiedad y qué dominios y direcciones se
/// aceptan. Sin base de datos, para probarlo entero.
/// </summary>
public static partial class EmailSenderRules
{
    /// <summary>La parte antes de la arroba cuando la propiedad no tiene un nombre corto usable.</summary>
    public const string FallbackLocalPart = "notificaciones";

    private static readonly IdnMapping Idn = new();

    /// <summary>
    /// El remitente de una propiedad: con su dominio si ya está verificado y,
    /// si no, con el de AuraStay y el nombre corto de la propiedad.
    /// </summary>
    public static EmailSender Resolve(string propertyName, string propertySlug, PropertyEmailSettings? settings, string platformDomain)
    {
        var name = DisplayName(string.IsNullOrWhiteSpace(settings?.SenderName) ? propertyName : settings!.SenderName!);
        var replyTo = string.IsNullOrWhiteSpace(settings?.ReplyTo) ? null : NormalizeAddress(settings!.ReplyTo!);

        if (settings is { CustomDomain: { Length: > 0 } domain, DomainStatus: EmailDomainStatus.Verified })
            return new($"{name} <{settings.CustomLocalPart}@{domain}>", replyTo, true);

        return new($"{name} <{PlatformLocalPart(propertySlug)}@{platformDomain}>", replyTo, false);
    }

    /// <summary>
    /// El dominio tal como lo escribiría alguien, limpio: sin esquema, ruta ni
    /// punto final, en minúsculas y en ASCII. <c>null</c> si no es un dominio
    /// que se pueda verificar o si es el de AuraStay.
    /// </summary>
    public static string? NormalizeDomain(string? input, string platformDomain)
    {
        if (string.IsNullOrWhiteSpace(input))
            return null;

        var text = input.Trim().ToLowerInvariant();
        var scheme = text.IndexOf("://", StringComparison.Ordinal);
        if (scheme >= 0)
            text = text[(scheme + 3)..];

        var cut = text.IndexOfAny(['/', '?', '#', ':']);
        if (cut >= 0)
            text = text[..cut];

        text = text.TrimEnd('.');
        if (text.Contains('@'))
            return null;

        try
        {
            text = Idn.GetAscii(text);
        }
        catch (ArgumentException)
        {
            return null;
        }

        if (text.Length > 253 || !DomainPattern().IsMatch(text))
            return null;

        var platform = platformDomain.Trim().TrimEnd('.').ToLowerInvariant();
        if (platform.Length > 0 && (text == platform || text.EndsWith("." + platform, StringComparison.Ordinal)))
            return null;

        return text;
    }

    /// <summary>Lo que va antes de la arroba en un dominio propio: <c>reservas</c>, <c>hola</c>.</summary>
    public static bool IsValidLocalPart(string? value) =>
        !string.IsNullOrEmpty(value) && value.Length <= 64 && LocalPartPattern().IsMatch(value) && !value.Contains("..");

    /// <summary>Una dirección en minúsculas y sin espacios, para compararla.</summary>
    public static string NormalizeAddress(string address) => address.Trim().ToLowerInvariant();

    /// <summary>El nombre corto de la propiedad, reducido a lo que vale antes de la arroba.</summary>
    public static string PlatformLocalPart(string slug)
    {
        var clean = new StringBuilder(slug.Length);
        foreach (var c in slug.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD))
        {
            if (c is >= 'a' and <= 'z' or >= '0' and <= '9')
                clean.Append(c);
            else if ((c is '-' or '_' or ' ' or '.') && clean.Length > 0 && clean[^1] != '-')
                clean.Append('-');
        }

        var local = clean.ToString().Trim('-');
        if (local.Length > 64)
            local = local[..64].TrimEnd('-');

        return local.Length == 0 ? FallbackLocalPart : local;
    }

    /// <summary>El nombre visible entre comillas, sin nada que pueda romper la cabecera.</summary>
    public static string DisplayName(string name)
    {
        var clean = new StringBuilder(name.Length);
        foreach (var c in name)
        {
            if (c is '"' or '\\' or '<' or '>')
                continue;
            if (char.IsControl(c) || char.IsWhiteSpace(c))
            {
                if (clean.Length > 0 && clean[^1] != ' ')
                    clean.Append(' ');
                continue;
            }
            clean.Append(c);
        }

        var text = clean.ToString().Trim();
        if (text.Length > 100)
            text = text[..100].Trim();

        return $"\"{(text.Length == 0 ? "AuraStay" : text)}\"";
    }

    [GeneratedRegex("^(?=.{1,253}$)(?:[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\\.)+(?:[a-z]{2,63}|xn--[a-z0-9-]{1,59})$")]
    private static partial Regex DomainPattern();

    [GeneratedRegex("^[a-z0-9](?:[a-z0-9._-]*[a-z0-9])?$")]
    private static partial Regex LocalPartPattern();
}
