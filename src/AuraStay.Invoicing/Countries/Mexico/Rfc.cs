using System.Globalization;
using System.Text.RegularExpressions;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>Un RFC bien escrito. Con forma o fecha incorrectas no se puede crear.</summary>
public sealed partial record Rfc
{
    public const int CompanyLength = 12;
    public const int PersonLength = 13;

    /// <summary>El principio de un RFC: letras, año, mes, día y homoclave, cada cosa en su lugar.</summary>
    public const string Prefix =
        "^(?:[A-ZÑ&]{0,4}|[A-ZÑ&]{3,4}(?:[0-9]{1,2}|[0-9]{2}(?:[01]|(?:0[1-9]|1[0-2])(?:[0-3]?|(?:0[1-9]|[12][0-9]|3[01])(?:[A-Z0-9]{0,2}|[A-Z0-9]{2}[0-9A])))))$";

    private const string Alphabet = "0123456789ABCDEFGHIJKLMN&OPQRSTUVWXYZ Ñ";

    /// <summary>El de quien no da sus datos.</summary>
    public static readonly Rfc Public = new("XAXX010101000");

    /// <summary>El de quien vive fuera de México.</summary>
    public static readonly Rfc Foreign = new("XEXX010101000");

    private Rfc(string value) => Value = value;

    public string Value { get; }

    public PartyKind Kind => Value.Length == CompanyLength ? PartyKind.Company : PartyKind.Person;

    public bool IsGeneric => this == Public || this == Foreign;

    /// <summary>Si el dígito verificador cuadra. Hay RFC reales en los que no.</summary>
    public bool HasMatchingDigit => IsGeneric || Value[^1] == CheckDigit(Value);

    /// <summary><c>null</c> si la forma o la fecha no son las de un RFC.</summary>
    public static Rfc? Parse(string? text)
    {
        var value = Clean(text);
        return Shape().IsMatch(value) && DateOnly.TryParseExact(value[^9..^3], "yyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
            ? new Rfc(value) : null;
    }

    /// <summary>En mayúsculas y sin espacios ni guiones.</summary>
    public static string Clean(string? text) =>
        new((text ?? "").ToUpperInvariant().Where(c => !char.IsWhiteSpace(c) && c != '-').ToArray());

    public override string ToString() => Value;

    private static char CheckDigit(string rfc)
    {
        var padded = rfc.PadLeft(PersonLength);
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
