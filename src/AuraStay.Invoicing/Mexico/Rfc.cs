using System.Globalization;
using System.Text.RegularExpressions;

namespace AuraStay.Invoicing.Mexico;

/// <summary>El RFC: 12 caracteres si es empresa y 13 si es persona.</summary>
public static partial class Rfc
{
    /// <summary>El de quien no da sus datos.</summary>
    public const string Public = "XAXX010101000";

    /// <summary>El de quien vive fuera de México.</summary>
    public const string Foreign = "XEXX010101000";

    private const string Alphabet = "0123456789ABCDEFGHIJKLMN&OPQRSTUVWXYZ Ñ";

    /// <summary>En mayúsculas y sin espacios ni guiones.</summary>
    public static string Clean(string? value) =>
        new((value ?? "").ToUpperInvariant().Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());

    public static bool IsGeneric(string? value) => Clean(value) is Public or Foreign;

    public static TaxIdCheck Check(string? value)
    {
        var rfc = Clean(value);

        if (IsGeneric(rfc))
            return TaxIdCheck.Valid;

        if (!Shape().IsMatch(rfc) || !DateOnly.TryParseExact(rfc[^9..^3], "yyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
            return TaxIdCheck.Invalid;

        return rfc[^1] == CheckDigit(rfc) ? TaxIdCheck.Valid : TaxIdCheck.Doubtful;
    }

    public static PartyKind KindOf(string? value) => Clean(value).Length == 12 ? PartyKind.Company : PartyKind.Person;

    private static char CheckDigit(string rfc)
    {
        var padded = rfc.PadLeft(13);
        var sum = 0;

        for (var i = 0; i < 12; i++)
            sum += Alphabet.IndexOf(padded[i]) * (13 - i);

        return (11 - sum % 11) switch
        {
            11 => '0',
            10 => 'A',
            var digit => (char)('0' + digit)
        };
    }

    [GeneratedRegex(@"^[A-ZÑ&]{3,4}[0-9]{6}[A-Z0-9]{2}[0-9A]$")]
    private static partial Regex Shape();
}
