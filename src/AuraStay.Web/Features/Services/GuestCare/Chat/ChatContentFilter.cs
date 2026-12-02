using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>Por qué se rechazó un mensaje.</summary>
public enum ChatRejection
{
    None,
    Empty,
    TooLong,
    NoContent,
    TooManyLinks,
    Repetitive,
    Gibberish,
    Duplicate
}

/// <summary>El resultado de revisar un mensaje: el texto limpio o el motivo del rechazo.</summary>
public sealed record ChatVerdict(string? Body, ChatRejection Rejection, string? Reason)
{
    public bool Accepted => Rejection == ChatRejection.None;

    /// <summary>
    /// Si el rechazo cuenta como basura.
    /// </summary>
    /// <remarks>
    /// Tres de estos seguidos ponen la estancia en pausa (<see cref="ChatThrottle"/>).
    /// Un mensaje vacío o repetido no cuenta: puede ser un doble toque.
    /// </remarks>
    public bool IsJunk => Rejection is ChatRejection.NoContent or ChatRejection.TooManyLinks
        or ChatRejection.Repetitive or ChatRejection.Gibberish;
}

/// <summary>
/// Decide si lo que escribe el huésped es una petición o texto basura.
/// </summary>
/// <remarks>
/// <para>
/// <b>Heurísticas locales, sin servicios externos.</b> El chat corre en la red
/// del hotel y tiene que funcionar sin internet. Por eso no hay un modelo de
/// lenguaje, sino reglas baratas y explicables:
/// </para>
/// <list type="bullet">
/// <item>Vacío, o solo espacios e invisibles.</item>
/// <item>Sin una sola letra, cifra o emoji: «....», «???».</item>
/// <item>Más de <see cref="MaxLinks"/> enlace: lo típico del spam.</item>
/// <item>Repetitivo: «jajajajajaja», «hola hola hola hola».</item>
/// <item>Tecleo al azar: «asdfgh», «sdkjfhskdjf», cinco consonantes seguidas.</item>
/// <item>Repetido: el mismo texto que el huésped ya mandó hace poco.</item>
/// </list>
/// <para>
/// Las tiradas de un mismo carácter se recortan a tres («Holaaaaaa» queda
/// «Holaaa»), salvo las cifras, para que «1000000» no cambie de valor.
/// </para>
/// <para>
/// <b>Se equivoca a favor del huésped.</b> Una frase con una palabra rara
/// pasa: para ser basura, lo raro tiene que ser la mayor parte del texto. Es
/// preferible colar un mensaje tonto que rechazar una petición real.
/// </para>
/// <para>
/// Al personal solo se le aplican las dos primeras reglas: sus respuestas
/// rápidas se repiten a propósito.
/// </para>
/// </remarks>
public static partial class ChatContentFilter
{
    public const int MaxLinks = 1;

    /// <summary>Cuánto tiempo atrás se busca un mensaje repetido del huésped.</summary>
    public static readonly TimeSpan DuplicateWindow = TimeSpan.FromMinutes(10);

    private const int MaxRun = 3;

    public static ChatVerdict Inspect(string? raw, ChatAuthor author, IEnumerable<string>? recentFromAuthor = null)
    {
        if (raw is { Length: > ChatRules.MaxBody })
            return Reject(ChatRejection.TooLong, $"El mensaje admite hasta {ChatRules.MaxBody} caracteres.");

        var clean = InputSanitizer.Text(raw, ChatRules.MaxBody);
        if (clean is null) return Reject(ChatRejection.Empty, "Escribe un mensaje antes de enviarlo.");

        var body = CollapseRuns(clean);
        if (!HasContent(body)) return Reject(ChatRejection.NoContent, "El mensaje no tiene texto. Cuéntanos qué necesitas.");

        if (author != ChatAuthor.Guest) return new ChatVerdict(body, ChatRejection.None, null);

        if (Links().Count(body) > MaxLinks)
            return Reject(ChatRejection.TooManyLinks, "Por seguridad, envía como máximo un enlace por mensaje.");

        if (IsRepetitive(body))
            return Reject(ChatRejection.Repetitive, "No pudimos entender el mensaje. Escríbenos tu petición con palabras, por favor.");

        if (IsGibberish(body))
            return Reject(ChatRejection.Gibberish, "No pudimos entender el mensaje. Escríbenos tu petición con palabras, por favor.");

        var key = Fingerprint(body);
        if (recentFromAuthor is not null && recentFromAuthor.Any(r => Fingerprint(r) == key))
            return Reject(ChatRejection.Duplicate, "Ya recibimos ese mensaje. Recepción te responde en breve.");

        return new ChatVerdict(body, ChatRejection.None, null);
    }

    private static ChatVerdict Reject(ChatRejection rejection, string reason) => new(null, rejection, reason);

    // ──────────────────────────────── reglas ─────────────────────────────────

    /// <summary>Recorta a tres las tiradas de un mismo carácter, salvo cifras.</summary>
    public static string CollapseRuns(string text)
    {
        var builder = new StringBuilder(text.Length);
        Rune previous = default;
        var run = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            run = rune == previous ? run + 1 : 1;
            previous = rune;
            if (run <= MaxRun || Rune.IsDigit(rune)) builder.Append(rune.ToString());
        }
        return builder.ToString();
    }

    private static bool HasContent(string text) =>
        text.EnumerateRunes().Any(r => Rune.IsLetterOrDigit(r) || Rune.GetUnicodeCategory(r) == UnicodeCategory.OtherSymbol);

    private static bool IsRepetitive(string text)
    {
        var compact = text.EnumerateRunes().Where(r => !Rune.IsWhiteSpace(r)).ToArray();
        if (compact.Length >= 12 && compact.Distinct().Count() <= 3) return true;

        var words = Words().Matches(Fold(text)).Select(m => m.Value).ToArray();
        return words.Length >= 4 && words.Distinct().Count() == 1;
    }

    /// <summary>
    /// Tecleo al azar: la mayor parte de las letras está en palabras que no
    /// pueden serlo.
    /// </summary>
    private static bool IsGibberish(string text)
    {
        var words = Words().Matches(Fold(Links().Replace(text, " "))).Select(m => m.Value).ToArray();
        var letters = words.Sum(w => w.Length);
        if (letters < 5) return false;

        var junk = words.Where(IsJunkWord).Sum(w => w.Length);
        return junk >= letters * 0.6;
    }

    /// <summary>Una palabra latina de cinco letras o más que no puede serlo.</summary>
    public static bool IsJunkWord(string word)
    {
        if (word.Length < 5 || !word.All(c => c is >= 'a' and <= 'z')) return false;

        var vowels = word.Count(IsVowel);
        var maxConsonants = 0;
        var consonants = 0;
        foreach (var c in word)
        {
            consonants = IsVowel(c) ? 0 : consonants + 1;
            maxConsonants = Math.Max(maxConsonants, consonants);
        }

        return maxConsonants >= 5
            || (word.Length >= 7 && vowels < word.Length * 0.2)
            || KeyboardRows.Any(row => Enumerable.Range(0, word.Length - 4).Any(i => row.Contains(word.Substring(i, 5))));
    }

    private static bool IsVowel(char c) => c is 'a' or 'e' or 'i' or 'o' or 'u' or 'y';

    private static readonly string[] KeyboardRows =
    [
        "qwertyuiop", "asdfghjkl", "zxcvbnm",
        "poiuytrewq", "lkjhgfdsa", "mnbvcxz"
    ];

    /// <summary>Lo que distingue a dos mensajes: letras y cifras, sin tildes ni mayúsculas.</summary>
    public static string Fingerprint(string text) =>
        new([.. Fold(text).Where(char.IsLetterOrDigit)]);

    // Minúsculas y sin tildes: «Canción» y «cancion» son la misma palabra.
    private static string Fold(string text)
    {
        var decomposed = text.ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);
        foreach (var c in decomposed)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) builder.Append(c);
        return builder.ToString().Normalize(NormalizationForm.FormC);
    }

    [GeneratedRegex(@"(https?://|www\.)\S+", RegexOptions.IgnoreCase)]
    private static partial Regex Links();

    [GeneratedRegex(@"\p{L}+")]
    private static partial Regex Words();
}
