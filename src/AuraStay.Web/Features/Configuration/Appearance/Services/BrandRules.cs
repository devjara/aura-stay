using System.Globalization;

namespace AuraStay.Web.Features.Configuration.Appearance.Services;

/// <summary>
/// Las reglas de la marca del negocio que no necesitan base de datos: el
/// formato del color, su contraste y qué archivo vale como logo.
/// </summary>
public static class BrandRules
{
    /// <summary>El verde azulado de AuraStay (<c>--primary-rgb: 15, 118, 110</c>).</summary>
    public const string AuraStayColor = "#0F766E";

    /// <summary>1 MB. Un logo pesa decenas de KB y se sirve en cada página.</summary>
    public const int MaxLogoBytes = 1_048_576;

    /// <summary>
    /// El contraste mínimo con el blanco (WCAG AA para texto normal).
    /// </summary>
    /// <remarks>
    /// El primario hace de fondo de los botones, con letra blanca, y de color
    /// de los enlaces sobre fondo blanco. El contraste entre dos colores es el
    /// mismo en los dos sentidos, así que una sola cuenta cubre los dos usos.
    /// </remarks>
    public const double MinContrast = 4.5;

    /// <summary>
    /// Lleva un color a <c>#RRGGBB</c> en mayúsculas. Acepta <c>#abc</c>,
    /// <c>#aabbcc</c> y lo mismo sin almohadilla. Vacío es «sin color propio».
    /// </summary>
    /// <returns><c>false</c> si no es un color.</returns>
    public static bool TryNormalizeColor(string? input, out string? color)
    {
        color = null;
        var text = input?.Trim() ?? "";

        if (text.Length == 0)
            return true;

        if (text[0] == '#')
            text = text[1..];

        if (text.Length == 3)
            text = string.Concat(text.Select(c => $"{c}{c}"));

        if (text.Length != 6 || !text.All(char.IsAsciiHexDigit))
            return false;

        color = "#" + text.ToUpperInvariant();
        return true;
    }

    /// <summary>
    /// El color como lo pide la plantilla en <c>--primary-rgb</c>:
    /// <c>"15, 118, 110"</c>.
    /// </summary>
    public static string RgbTriplet(string color)
    {
        var (r, g, b) = Channels(color);
        return $"{r}, {g}, {b}";
    }

    /// <summary>El contraste con el blanco, de 1 a 21 (fórmula WCAG 2).</summary>
    public static double ContrastWithWhite(string color) =>
        1.05 / (RelativeLuminance(color) + 0.05);

    /// <summary>¿Se lee bien la letra blanca encima, y el color sobre blanco?</summary>
    public static bool IsReadable(string color) => ContrastWithWhite(color) >= MinContrast;

    /// <summary>
    /// El mismo tono, oscurecido lo justo para que se lea. Si ya se lee,
    /// devuelve el mismo color.
    /// </summary>
    /// <remarks>
    /// Es la salida para el caso de siempre: el negocio quiere su amarillo y
    /// los botones con letra blanca no se leen. La pantalla lo ofrece como
    /// sugerencia; elegirlo o no es del negocio.
    /// </remarks>
    public static string ReadableShade(string color) => ShadeWithContrast(color, MinContrast);

    /// <summary>
    /// El mismo tono, oscurecido hasta que contraste con el blanco al menos
    /// <paramref name="minContrast"/>. Si no lo alcanza, negro.
    /// </summary>
    public static string ShadeWithContrast(string color, double minContrast)
    {
        var (r, g, b) = Channels(color);

        for (var factor = 1.0; factor > 0; factor -= 0.02)
        {
            var candidate = Hex((int)(r * factor), (int)(g * factor), (int)(b * factor));

            if (ContrastWithWhite(candidate) >= minContrast)
                return candidate;
        }

        return "#000000";
    }

    /// <summary>
    /// Qué imagen es, mirando la firma de los primeros bytes y no la
    /// extensión: PNG, JPEG o WebP. Cualquier otra cosa, <c>null</c>.
    /// </summary>
    public static string? DetectImageType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 8 && bytes[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return "image/png";

        if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
            return "image/jpeg";

        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) && bytes[8..12].SequenceEqual("WEBP"u8))
            return "image/webp";

        return null;
    }

    private static (int R, int G, int B) Channels(string color) =>
    (
        int.Parse(color.AsSpan(1, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
        int.Parse(color.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture),
        int.Parse(color.AsSpan(5, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture)
    );

    private static string Hex(int r, int g, int b) => $"#{r:X2}{g:X2}{b:X2}";

    private static double RelativeLuminance(string color)
    {
        var (r, g, b) = Channels(color);

        static double Linear(int channel)
        {
            var c = channel / 255.0;
            return c <= 0.03928 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);
        }

        return 0.2126 * Linear(r) + 0.7152 * Linear(g) + 0.0722 * Linear(b);
    }
}
