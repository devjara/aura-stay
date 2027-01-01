using System.Globalization;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>Los países como los escribe el catálogo <c>c_Pais</c> del SAT.</summary>
internal static class SatCountries
{
    private const int NorthAmericanLength = 9;

    /// <summary>La clave de tres letras de un país, ej. <c>USA</c>. <c>null</c> si no existe.</summary>
    public static string? CodeOf(string iso)
    {
        try
        {
            return new RegionInfo(iso.Trim().ToUpperInvariant()).ThreeLetterISORegionName is { Length: 3 } code ? code : null;
        }
        catch (ArgumentException)
        {
            return null;
        }
    }

    /// <summary>Si el SAT admite ese número. De Estados Unidos y Canadá solo acepta nueve dígitos, y un pasaporte puede no serlo.</summary>
    public static bool AcceptsTaxId(string? iso, string taxId) =>
        iso?.ToUpperInvariant() is not ("US" or "CA") || (taxId.Length == NorthAmericanLength && taxId.All(char.IsAsciiDigit));
}
