using System.Text.RegularExpressions;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>El nombre y el código postal como los pide el CFDI 4.0, para el negocio y para el cliente.</summary>
internal static partial class FiscalData
{
    public static string CleanName(string? name) => Spaces().Replace(name ?? "", " ").Trim().ToUpperInvariant();

    /// <summary>Si el nombre termina en su tipo de sociedad, ej. «S.A. de C.V.», que ahí no se escribe.</summary>
    public static bool HasLegalType(string cleanName) => CompanySuffix().IsMatch(cleanName);

    public static bool IsPostalCode(string? value) => PostalCode().IsMatch(value ?? "");

    [GeneratedRegex(@"^[0-9]{5}$")]
    private static partial Regex PostalCode();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Spaces();

    [GeneratedRegex(@"[\s,]+(S\.?\s?A\.?(\s?P\.?\s?I\.?)?(\s?DE\s?C\.?\s?V\.?)?|S\.?\s?DE\s?R\.?\s?L\.?(\s?DE\s?C\.?\s?V\.?)?|S\.?\s?A\.?\s?S\.?|S\.?\s?C\.?|A\.?\s?C\.?)$")]
    private static partial Regex CompanySuffix();
}
