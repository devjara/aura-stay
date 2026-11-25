using System.Globalization;
using System.Text;

namespace AuraStay.Web.Common.Input;

/// <summary>
/// Saneado y formato de todo lo que teclea un usuario.
///
/// Es la única autoridad: el guardia de JS (<c>wwwroot/js/input-guard.js</c>)
/// solo existe para que el filtro se vea al momento, pero cualquier valor que
/// llegue del navegador vuelve a pasar por aquí antes de guardarse. Un cliente
/// puede desactivar el JS, pegar texto por consola o mandar la petición a mano.
///
/// Todos los métodos aceptan <c>null</c> y nunca lanzan: devuelven el valor
/// limpio o <c>null</c>/vacío. Sanear no es validar — corrige lo que puede y
/// deja que los atributos de validación decidan si lo que queda sirve.
/// </summary>
public static class InputSanitizer
{
    /// <summary>Longitud máxima razonable de un correo (RFC 5321).</summary>
    public const int EmailMaxLength = 254;

    /// <summary>
    /// Puntuación aceptada en un nombre propio: apóstrofo recto y tipográfico,
    /// guion y punto. "D'Angelo", "García-López" y "Jr." son nombres válidos.
    /// </summary>
    private const string NamePunctuation = "'’-.";

    // ─────────────────────────────── Texto ───────────────────────────────

    /// <summary>
    /// Texto libre: quita caracteres invisibles y de control, junta los espacios
    /// repetidos en uno y recorta los extremos.
    /// </summary>
    /// <remarks>
    /// No quita HTML a propósito: Blazor ya escapa al renderizar, así que
    /// hacerlo aquí solo serviría para mutilar textos legítimos ("5 < 10").
    /// Lo que sí se va son los caracteres de control y los invisibles, que no
    /// aportan nada y sirven para disfrazar contenido.
    /// </remarks>
    public static string? Text(string? raw, int maxLength = 0)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var builder = new StringBuilder(raw.Length);
        var lastWasSpace = false;

        foreach (var ch in raw)
        {
            if (IsInvisible(ch))
                continue;

            if (char.IsWhiteSpace(ch))
            {
                // Los saltos de línea y tabuladores cuentan como espacio simple.
                if (!lastWasSpace && builder.Length > 0)
                    builder.Append(' ');

                lastWasSpace = true;
                continue;
            }

            if (char.IsControl(ch))
                continue;

            builder.Append(ch);
            lastWasSpace = false;
        }

        return Finish(builder, maxLength);
    }

    /// <summary>
    /// Texto multilínea (notas, observaciones): igual que <see cref="Text"/>,
    /// pero conserva los saltos de línea porque ahí sí significan algo.
    /// </summary>
    public static string? MultilineText(string? raw, int maxLength = 0)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var builder = new StringBuilder(raw.Length);

        foreach (var ch in raw.ReplaceLineEndings("\n"))
        {
            if (IsInvisible(ch))
                continue;

            if (ch == '\n' || !char.IsControl(ch))
                builder.Append(ch);
        }

        var cleaned = builder.ToString().Trim();
        if (maxLength > 0 && cleaned.Length > maxLength)
            cleaned = cleaned[..maxLength].TrimEnd();

        return cleaned.Length == 0 ? null : cleaned;
    }

    /// <summary>
    /// Nombre de persona: letras de cualquier alfabeto, espacios y la
    /// puntuación de <see cref="NamePunctuation"/>. Fuera dígitos, símbolos y
    /// emoji.
    /// </summary>
    public static string? PersonName(string? raw, int maxLength = 80)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var builder = new StringBuilder(raw.Length);
        var lastWasSpace = false;

        foreach (var ch in raw)
        {
            if (IsInvisible(ch))
                continue;

            if (char.IsWhiteSpace(ch))
            {
                if (!lastWasSpace && builder.Length > 0)
                    builder.Append(' ');

                lastWasSpace = true;
                continue;
            }

            // IsLetter cubre acentos y ñ; las marcas combinantes cubren los
            // diacríticos sueltos de un texto sin normalizar (p. ej. "n" + "~").
            if (char.IsLetter(ch) || IsCombiningMark(ch) || NamePunctuation.Contains(ch))
            {
                builder.Append(ch);
                lastWasSpace = false;
            }
        }

        return Finish(builder, maxLength);
    }

    /// <summary>
    /// Correo en minúsculas, con lista blanca de caracteres y una sola arroba.
    /// </summary>
    /// <remarks>
    /// La RFC 5322 permite en la parte local casi cualquier símbolo
    /// (<c>!#$%&amp;'*+/=?^_`{|}~</c>) e incluso comillas con espacios dentro.
    /// Aquí se deja fuera a propósito: en un hotel esas direcciones no existen,
    /// y dejarlas pasar significa que un campo de correo acepta
    /// <c>$%^$&amp;^%&amp;@#$@#$</c> sin pestañear. El coste de la decisión es
    /// que un correo exótico y legítimo se rechazaría; el beneficio, que el
    /// 99,9% restante no puede meter basura.
    ///
    /// Caracteres admitidos: letras, dígitos, <c>.</c> <c>_</c> <c>-</c>
    /// <c>+</c> y una <c>@</c>.
    /// </remarks>
    public static string? Email(string? raw, int maxLength = EmailMaxLength)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var builder = new StringBuilder(raw.Length);
        var seenAt = false;

        foreach (var ch in raw)
        {
            var lower = char.ToLowerInvariant(ch);

            if (lower == '@')
            {
                // Solo la primera cuenta; las demás son ruido o un pegado doble.
                if (seenAt)
                    continue;

                seenAt = true;
                builder.Append('@');
                continue;
            }

            if (char.IsAsciiLetterOrDigit(lower) || lower is '.' or '_' or '-' or '+')
                builder.Append(lower);
        }

        return Finish(builder, maxLength);
    }

    /// <summary>
    /// Código alfanumérico en mayúsculas (cupones, referencias de pago).
    /// Admite guion y guion bajo; lo demás se va.
    /// </summary>
    public static string? Code(string? raw, int maxLength = 32)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var builder = new StringBuilder(raw.Length);

        foreach (var ch in raw)
        {
            if (char.IsLetterOrDigit(ch) || ch is '-' or '_')
                builder.Append(char.ToUpperInvariant(ch));
        }

        return Finish(builder, maxLength);
    }

    // ────────────────────────────── Teléfono ──────────────────────────────

    /// <summary>Solo los dígitos, en orden.</summary>
    public static string Digits(string? raw, int maxDigits = 0)
    {
        if (string.IsNullOrEmpty(raw))
            return string.Empty;

        var builder = new StringBuilder(raw.Length);

        foreach (var ch in raw)
        {
            if (!char.IsAsciiDigit(ch))
                continue;

            builder.Append(ch);

            if (maxDigits > 0 && builder.Length == maxDigits)
                break;
        }

        return builder.ToString();
    }

    /// <summary>
    /// Número nacional del país indicado: solo dígitos, recortado a su máximo.
    /// </summary>
    /// <remarks>
    /// Tolera que peguen el número con su lada internacional
    /// ("+52 55 1234 5678", "+1 305 555 0123") y la quita, porque la lada ya
    /// la lleva el selector de país. También quita el 1 de móvil heredado de
    /// México ("+521 55…"). Quién decide si el número está completo es
    /// <see cref="IsCompletePhone"/>, no esto: aquí solo se limpia.
    /// </remarks>
    public static string Phone(string? raw, PhoneCountry? country = null)
    {
        country ??= PhoneCountries.Default;

        var digits = Digits(raw);
        if (digits.Length == 0)
            return string.Empty;

        digits = StripDialCode(digits, country);

        return digits.Length > country.MaxDigits
            ? digits[..country.MaxDigits]
            : digits;
    }

    /// <summary>El número tiene los dígitos que pide su país.</summary>
    public static bool IsCompletePhone(string? raw, PhoneCountry? country = null)
    {
        country ??= PhoneCountries.Default;

        var length = Phone(raw, country).Length;
        return length >= country.MinDigits && length <= country.MaxDigits;
    }

    /// <summary>
    /// Número agrupado según su país ("55 1234 5678", "305 555 0123"). Si está
    /// incompleto, o el país no define agrupación, devuelve los dígitos tal cual
    /// en vez de inventarse separadores.
    /// </summary>
    public static string FormatPhone(string? raw, PhoneCountry? country = null)
    {
        country ??= PhoneCountries.Default;

        var digits = Phone(raw, country);
        var groups = country.GroupSizesFor(digits);

        if (groups.Count == 0 || digits.Length != groups.Sum())
            return digits;

        var parts = new List<string>(groups.Count);
        var offset = 0;

        foreach (var size in groups)
        {
            parts.Add(digits.Substring(offset, size));
            offset += size;
        }

        return string.Join(' ', parts);
    }

    /// <summary>
    /// Número con lada, legible: "+52 55 1234 5678". Para el país comodín, que
    /// no tiene lada, devuelve solo los dígitos.
    /// </summary>
    public static string FormatPhoneInternational(string? raw, PhoneCountry? country = null)
    {
        country ??= PhoneCountries.Default;

        var national = FormatPhone(raw, country);
        if (national.Length == 0)
            return string.Empty;

        return country.DialCode.Length == 0 ? national : $"+{country.DialCode} {national}";
    }

    /// <summary>
    /// Formato E.164 ("+525512345678") para los enlaces <c>tel:</c>.
    /// Cadena vacía si el número está incompleto o el país no tiene lada.
    /// </summary>
    public static string PhoneE164(string? raw, PhoneCountry? country = null)
    {
        var digits = PhoneForWhatsApp(raw, country);
        return digits.Length == 0 ? string.Empty : $"+{digits}";
    }

    /// <summary>Los dígitos que pide <c>wa.me</c>: lada pegada y sin el "+".</summary>
    public static string PhoneForWhatsApp(string? raw, PhoneCountry? country = null)
    {
        country ??= PhoneCountries.Default;

        if (country.DialCode.Length == 0 || !IsCompletePhone(raw, country))
            return string.Empty;

        return $"{country.DialCode}{Phone(raw, country)}";
    }

    /// <summary>
    /// Quita la lada internacional cuando el usuario la ha pegado dentro del
    /// número. Solo lo hace si lo que queda tiene una longitud creíble, para no
    /// mutilar un número nacional que empiece por los mismos dígitos.
    /// </summary>
    private static string StripDialCode(string digits, PhoneCountry country)
    {
        var dial = country.DialCode;

        if (dial.Length > 0 && digits.Length > dial.Length && digits.StartsWith(dial, StringComparison.Ordinal))
        {
            var rest = digits[dial.Length..];

            // México marcaba un 1 extra en los móviles hasta 2019; mucha gente
            // lo sigue escribiendo y el número queda con un dígito de más.
            if (country.Iso == "MX" && rest.Length == country.MaxDigits + 1 && rest[0] == '1')
                rest = rest[1..];

            if (rest.Length >= country.MinDigits)
                return rest;
        }

        return digits;
    }

    // ─────────────────────────────── Interno ───────────────────────────────

    /// <summary>
    /// Caracteres que no se ven pero sí viajan: espacios de ancho cero, marcas
    /// de dirección y anulaciones bidireccionales. Se usan para disfrazar texto
    /// (un nombre que se lee al revés, un dominio que parece otro), así que no
    /// tienen sitio en un campo de formulario.
    /// </summary>
    /// <summary>Diacrítico que se pega a la letra anterior (tilde, diéresis…).</summary>
    private static bool IsCombiningMark(char ch) =>
        CharUnicodeInfo.GetUnicodeCategory(ch) is UnicodeCategory.NonSpacingMark
            or UnicodeCategory.SpacingCombiningMark
            or UnicodeCategory.EnclosingMark;

    private static bool IsInvisible(char ch) =>
        ch is '﻿'                        // BOM
           or (>= '​' and <= '‏')   // ancho cero + marcas LTR/RTL
           or (>= '‪' and <= '‮')   // incrustación y anulación bidi
           or (>= '⁠' and <= '⁤')   // juntadores invisibles
           or (>= '⁦' and <= '⁩')   // aislamiento bidi
        || CharUnicodeInfo.GetUnicodeCategory(ch) is UnicodeCategory.Format;

    private static string? Finish(StringBuilder builder, int maxLength)
    {
        var cleaned = builder.ToString().Trim();

        if (maxLength > 0 && cleaned.Length > maxLength)
            cleaned = cleaned[..maxLength].TrimEnd();

        return cleaned.Length == 0 ? null : cleaned;
    }
}
