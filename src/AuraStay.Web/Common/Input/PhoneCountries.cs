namespace AuraStay.Web.Common.Input;

/// <summary>
/// País a efectos de teléfono: lada, cuántos dígitos tiene el número nacional
/// y cómo se agrupan al mostrarlo.
/// </summary>
/// <param name="Iso">Código ISO 3166-1 alfa-2. Es lo que se guarda en el modelo.</param>
/// <param name="DialCode">Lada internacional, sin el "+".</param>
/// <param name="Name">Nombre en español, para el desplegable.</param>
/// <param name="MinDigits">Mínimo de dígitos del número nacional.</param>
/// <param name="MaxDigits">Máximo de dígitos del número nacional.</param>
/// <param name="Grouping">
/// Tamaño de cada grupo al formatear, separado por guiones ("2-4-4" → "55 1234 5678").
/// Vacío = no agrupar, que es lo razonable cuando la longitud varía mucho.
/// </param>
public sealed record PhoneCountry(
    string Iso,
    string DialCode,
    string Name,
    int MinDigits,
    int MaxDigits,
    string Grouping)
{
    /// <summary>Etiqueta del desplegable: "MX +52".</summary>
    public string ShortLabel => $"{Iso} +{DialCode}";

    /// <summary>Etiqueta larga: "México (+52)".</summary>
    public string LongLabel => $"{Name} (+{DialCode})";

    /// <summary>Longitud fija, o un rango si varía.</summary>
    public string DigitsHint => MinDigits == MaxDigits
        ? $"{MinDigits} dígitos"
        : $"{MinDigits}–{MaxDigits} dígitos";

    /// <summary>
    /// Agrupación distinta para las ladas de <see cref="AltPrefixes"/>.
    /// México la necesita: las tres ciudades grandes tienen lada de dos dígitos
    /// ("55 1234 5678") y el resto del país de tres ("998 123 4567"). Con un
    /// único patrón, la mayoría de los números salían partidos donde no toca.
    /// </summary>
    public string AltGrouping { get; init; } = string.Empty;

    /// <summary>Ladas nacionales que usan <see cref="AltGrouping"/>.</summary>
    public IReadOnlyList<string> AltPrefixes { get; init; } = [];

    /// <summary>Tamaños de grupo del patrón por defecto.</summary>
    public IReadOnlyList<int> GroupSizes => Parse(Grouping);

    /// <summary>Tamaños del patrón alternativo; vacío si no hay.</summary>
    public IReadOnlyList<int> AltGroupSizes => Parse(AltGrouping);

    /// <summary>
    /// Agrupación que le toca a este número concreto, según su lada nacional.
    /// </summary>
    public IReadOnlyList<int> GroupSizesFor(string digits)
    {
        if (AltGrouping.Length > 0 &&
            AltPrefixes.Any(prefix => digits.StartsWith(prefix, StringComparison.Ordinal)))
        {
            return AltGroupSizes;
        }

        return GroupSizes;
    }

    private static IReadOnlyList<int> Parse(string pattern) => pattern.Length == 0
        ? []
        : pattern.Split('-').Select(int.Parse).ToList();
}

/// <summary>
/// Países que ofrece el selector de teléfono.
///
/// No es la lista completa del mundo: son los mercados de los que llega un
/// resort de playa mexicano, más una entrada genérica para el resto. Una lista
/// de 200 países en un desplegable estorba más de lo que ayuda en recepción.
/// Añadir uno es una línea aquí y nada más.
/// </summary>
public static class PhoneCountries
{
    /// <summary>ISO que se usa cuando no se ha elegido nada.</summary>
    public const string DefaultIso = "MX";

    /// <summary>Entrada comodín para países fuera de la lista.</summary>
    public const string OtherIso = "ZZ";

    private static readonly PhoneCountry[] Catalog =
    [
        // ── América ──
        // 3-3-4 es el caso general; CDMX (55/56), Monterrey (81) y
        // Guadalajara (33) llevan lada de dos dígitos.
        new("MX", "52",  "México",             10, 10, "3-3-4")
        {
            AltGrouping = "2-4-4",
            AltPrefixes = ["55", "56", "81", "33"]
        },
        new("US", "1",   "Estados Unidos",     10, 10, "3-3-4"),
        new("CA", "1",   "Canadá",             10, 10, "3-3-4"),
        new("AR", "54",  "Argentina",          10, 11, "2-4-4"),
        new("BR", "55",  "Brasil",             10, 11, "2-5-4"),
        new("CL", "56",  "Chile",               9,  9, "1-4-4"),
        new("CO", "57",  "Colombia",           10, 10, "3-3-4"),
        new("CR", "506", "Costa Rica",          8,  8, "4-4"),
        new("GT", "502", "Guatemala",           8,  8, "4-4"),
        new("PE", "51",  "Perú",                9,  9, "3-3-3"),

        // ── Europa ──
        new("ES", "34",  "España",              9,  9, "3-3-3"),
        new("FR", "33",  "Francia",             9,  9, "1-2-2-2-2"),
        new("DE", "49",  "Alemania",           10, 11, ""),
        new("GB", "44",  "Reino Unido",        10, 10, "4-6"),
        new("IT", "39",  "Italia",              9, 10, "3-3-4"),
        new("NL", "31",  "Países Bajos",        9,  9, "1-4-4"),
        new("PT", "351", "Portugal",            9,  9, "3-3-3"),
        new("CH", "41",  "Suiza",               9,  9, "2-3-2-2"),

        // ── Resto del mundo ──
        new("AU", "61",  "Australia",           9,  9, "3-3-3"),
        new("CN", "86",  "China",              11, 11, "3-4-4"),
        new("JP", "81",  "Japón",               9, 10, "2-4-4"),

        // Comodín: rango amplio y sin agrupar, porque no sabemos el plan local.
        new(OtherIso, "", "Otro país", 4, 15, "")
    ];

    public static IReadOnlyList<PhoneCountry> All => Catalog;

    public static PhoneCountry Default { get; } = Find(DefaultIso);

    public static PhoneCountry Other { get; } = Catalog[^1];

    /// <summary>
    /// País por ISO. Si no está en el catálogo devuelve <see cref="Default"/>:
    /// un dato viejo o inventado no debe tirar la vista.
    /// </summary>
    public static PhoneCountry Find(string? iso)
    {
        if (string.IsNullOrWhiteSpace(iso))
            return Catalog[0];

        foreach (var country in Catalog)
        {
            if (string.Equals(country.Iso, iso, StringComparison.OrdinalIgnoreCase))
                return country;
        }

        return Catalog[0];
    }
}
