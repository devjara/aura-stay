using AuraStay.Web.Features.Configuration.Appearance.Models;

namespace AuraStay.Web.Features.Configuration.Appearance.Services;

/// <summary>Cómo enseña el portal los teléfonos que puso el negocio.</summary>
public static class PortalPhones
{
    /// <summary>El teléfono de recepción, si el negocio lo puso.</summary>
    public static PortalPhone? Reception(IReadOnlyList<PortalPhone> phones) =>
        phones.FirstOrDefault(p => p.Area.Contains("recep", StringComparison.OrdinalIgnoreCase));

    /// <summary>El enlace para llamar, o <c>null</c> si es una extensión que solo sirve dentro del alojamiento.</summary>
    public static string? Dial(string number)
    {
        if (number.Any(char.IsLetter))
            return null;

        var digits = new string([.. number.Where(char.IsAsciiDigit)]);

        return digits == "911" || digits.Length >= 7
            ? $"tel:{(number.TrimStart().StartsWith('+') ? "+" : "")}{digits}"
            : null;
    }
}
