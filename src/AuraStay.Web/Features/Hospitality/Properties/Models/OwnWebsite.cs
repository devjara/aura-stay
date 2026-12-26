namespace AuraStay.Web.Features.Hospitality.Properties.Models;

/// <summary>La dirección de la web propia del negocio.</summary>
public static class OwnWebsite
{
    public const int MaxLength = 300;

    /// <summary>Lo que impide guardarla, o <c>null</c> si sirve o está vacía.</summary>
    public static string? Problem(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;

        if (url.Trim().Length > MaxLength)
            return $"La dirección no puede pasar de {MaxLength} caracteres.";

        return Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            && uri.Host.Contains('.')
            ? null
            : "Escribe la dirección completa, por ejemplo https://www.tuhotel.com.";
    }
}
