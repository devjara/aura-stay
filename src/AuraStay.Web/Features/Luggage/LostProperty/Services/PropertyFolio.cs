using System.Text.RegularExpressions;

namespace AuraStay.Web.Features.Luggage.LostProperty.Services;

/// <summary>
/// La forma del folio de un hallazgo: <c>OP-</c> y de cuatro a ocho números.
/// </summary>
public static partial class PropertyFolio
{
    public const int MaxLength = 11;
    public const string Hint = "El folio lleva OP-, y al menos cuatro números. Por ejemplo, OP-0112.";
    private const string Prefix = "OP-";

    public static bool IsValid(string? code) => code is not null && Complete().IsMatch(code);

    /// <summary>Si lo escrito hasta ahora todavía puede acabar en un folio correcto.</summary>
    public static bool CanBecomeValid(string code) =>
        code.Length <= Prefix.Length
            ? Prefix.StartsWith(code, StringComparison.Ordinal)
            : code.StartsWith(Prefix, StringComparison.Ordinal) && code.Length <= MaxLength && code[Prefix.Length..].All(char.IsAsciiDigit);

    [GeneratedRegex("^OP-[0-9]{4,8}$", RegexOptions.CultureInvariant)]
    private static partial Regex Complete();
}
