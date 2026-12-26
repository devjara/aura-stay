using System.Globalization;
using System.Text;

namespace AuraStay.Web.Features.Hospitality.Bookings.Models;

/// <summary>
/// La nomenclatura de los códigos de reserva de un negocio: sus letras y si llevan el año.
/// </summary>
public sealed record BookingCodeFormat(string Letters, bool WithYear)
{
    public const int MinLetters = 2;
    public const int MaxLetters = 5;

    /// <summary>La que tenían todas las propiedades antes de poder elegirla.</summary>
    public static readonly BookingCodeFormat Default = new("AUR", true);

    /// <summary>Letras que ya encabezan otros códigos del sistema, y para qué.</summary>
    public static readonly IReadOnlyDictionary<string, string> Reserved = new Dictionary<string, string>
    {
        ["EQ"] = "equipaje",
        ["OP"] = "objetos perdidos",
        ["SRV"] = "pedidos",
        ["CHK"] = "cuentas de mesa",
        ["CNT"] = "conteos de insumos",
        ["TAG"] = "etiquetas de equipaje"
    };

    /// <summary>Lo que va antes del número: <c>AUR-2026-</c> o <c>AUR-</c>.</summary>
    public string Prefix(int year) => WithYear ? $"{Letters}-{year}-" : $"{Letters}-";

    /// <summary>El código de un número: <c>AUR-2026-0007</c>.</summary>
    public string Code(int year, int number) => $"{Prefix(year)}{number:0000}";

    /// <summary>
    /// El siguiente número libre de la serie, visto el mayor que ya existe. Un código con otro formato no cuenta.
    /// </summary>
    public int NextNumber(int year, IEnumerable<string> existing)
    {
        var prefix = Prefix(year);

        return existing
            .Where(code => code.StartsWith(prefix, StringComparison.Ordinal))
            .Select(code => int.TryParse(code.AsSpan(prefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var n) ? n : 0)
            .DefaultIfEmpty(0)
            .Max() + 1;
    }

    /// <summary>Por qué unas letras no sirven, o <c>null</c> si sirven.</summary>
    public static string? Problem(string? letters)
    {
        if (letters is null || letters.Length is < MinLetters or > MaxLetters
            || !letters.All(c => char.IsAsciiLetterUpper(c) || char.IsAsciiDigit(c)))
            return "Escribe de 2 a 5 letras o números.";

        return Reserved.TryGetValue(letters, out var use)
            ? $"{letters} ya la usa el sistema para {use}. Elige otras."
            : null;
    }

    /// <summary>Lo tecleado, en mayúsculas, sin acentos ni signos y con el largo justo.</summary>
    public static string Normalize(string? raw)
    {
        var letters = Plain(raw);
        return letters.Length > MaxLetters ? letters[..MaxLetters] : letters;
    }

    /// <summary>
    /// Unas letras para un nombre: las tres primeras de su última palabra. «Aura Cabañas» da <c>CAB</c>.
    /// </summary>
    public static string Suggest(string? name)
    {
        var words = (name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(Plain).Reverse().Append(Plain(name));

        return words.Select(word => word.Length > 3 ? word[..3] : word).FirstOrDefault(word => Problem(word) is null) ?? "RES";
    }

    private static string Plain(string? raw)
    {
        var builder = new StringBuilder();

        foreach (var c in (raw ?? "").Normalize(NormalizationForm.FormD))
            if (char.IsAsciiLetterOrDigit(c))
                builder.Append(char.ToUpperInvariant(c));

        return builder.ToString();
    }
}

/// <summary>
/// Los dos códigos que vienen con una nomenclatura y los últimos que ya existen.
/// </summary>
public sealed record BookingCodePreview(string Next, string After, IReadOnlyList<string> Recent);
