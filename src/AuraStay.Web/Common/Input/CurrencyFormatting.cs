using System.Globalization;

namespace AuraStay.Web.Common.Input;

/// <summary>Formato de las divisas admitidas por la propiedad; no convierte importes.</summary>
public static class CurrencyFormatting
{
    public static string Code(string? currency) => currency?.Trim().ToUpperInvariant() switch
    {
        "USD" => "USD",
        "EUR" => "EUR",
        _ => "MXN"
    };

    public static CultureInfo Culture(string? currency) => CultureInfo.GetCultureInfo(Code(currency) switch
    {
        "USD" => "en-US",
        "EUR" => "es-ES",
        _ => "es-MX"
    });
}
