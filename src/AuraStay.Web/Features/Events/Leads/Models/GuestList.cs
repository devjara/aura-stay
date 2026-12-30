using System.Globalization;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Events.Leads.Models;

/// <summary>Un invitado por guardar, con la gente que trae.</summary>
public sealed record GuestDraft(string Name, EventGuestKind Kind = EventGuestKind.Adult, string? Notes = null, int ExtraAdults = 0, int ExtraMinors = 0)
{
    public const int MaxCompany = 20;

    public int People => 1 + ExtraAdults + ExtraMinors;

    /// <summary>Lo que impide guardarlo, o <c>null</c> si todo va bien.</summary>
    public string? Problem =>
        string.IsNullOrWhiteSpace(Name) ? "El nombre del invitado es obligatorio."
        : Name.Trim().Length > 150 ? "El nombre no puede pasar de 150 caracteres."
        : Notes is { } notes && notes.Trim().Length > 200 ? "La nota no puede pasar de 200 caracteres."
        : ExtraAdults is < 0 or > MaxCompany || ExtraMinors is < 0 or > MaxCompany ? $"{Name.Trim()}: la compañía va de 0 a {MaxCompany} adultos y de 0 a {MaxCompany} menores."
        : Kind == EventGuestKind.Minor && People > 1 ? $"{Name.Trim()} es menor: la compañía se apunta en el adulto que lo trae."
        : null;
}

/// <summary>Lo que se entendió de una lista pegada.</summary>
public sealed record GuestList(IReadOnlyList<GuestDraft> Guests, IReadOnlyList<string> Repeated, IReadOnlyList<string> Problems)
{
    /// <summary>Cuántos renglones entran de una vez.</summary>
    public const int MaxLines = 500;

    public static GuestList Empty { get; } = new([], [], []);

    public int People => Guests.Sum(g => g.People);

    public int Minors => Guests.Sum(g => g.ExtraMinors + (g.Kind == EventGuestKind.Minor ? 1 : 0));

    private static readonly Regex Bullet = new(@"^\s*(?:[-*•·]+|\d{1,3}[.)])\s*", RegexOptions.CultureInvariant);
    private static readonly Regex Company = new(@"\+\s*(\d{1,3})\s*(adultos?|menor(?:es)?|niñ[oa]s?)?(?![\p{L}\d])", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);
    private static readonly Regex Spaces = new(@"\s+", RegexOptions.CultureInvariant);

    /// <summary>
    /// Lee un renglón por invitado: «Ana López +1 +2 menores, vegetariana». Los que ya están en la lista se apartan.
    /// </summary>
    public static GuestList Read(string? text, IEnumerable<string> already)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Empty;

        var lines = text.ReplaceLineEndings("\n").Split('\n').Where(l => !string.IsNullOrWhiteSpace(l)).ToList();

        if (lines.Count > MaxLines)
            return new([], [], [$"Son {lines.Count} renglones. Pega hasta {MaxLines} a la vez."]);

        var seen = already.Select(Key).ToHashSet();
        var guests = new List<GuestDraft>();
        var repeated = new List<string>();
        var problems = new List<string>();

        foreach (var line in lines)
        {
            if (ReadLine(line) is not { } guest)
                problems.Add($"No se encontró un nombre en «{line.Trim()}».");
            else if (guest.Problem is { } problem)
                problems.Add(problem);
            else if (!seen.Add(Key(guest.Name)))
                repeated.Add(guest.Name);
            else
                guests.Add(guest);
        }

        return new(guests, repeated, problems);
    }

    private static GuestDraft? ReadLine(string line)
    {
        var adults = 0;
        var minors = 0;
        var rest = Company.Replace(Bullet.Replace(line, ""), match =>
        {
            var count = int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture);

            if (match.Groups[2].Value.Length == 0 || match.Groups[2].Value.StartsWith("adult", StringComparison.OrdinalIgnoreCase))
                adults += count;
            else
                minors += count;

            return " ";
        });

        var parts = rest.Split(['\t', ',', ';']).Select(p => Spaces.Replace(p, " ").Trim()).Where(p => p.Length > 0).ToList();

        if (parts.Count == 0 || !parts[0].Any(char.IsLetter))
            return null;

        var words = parts.Skip(1).ToList();
        var kind = words.RemoveAll(IsMinor) > 0 ? EventGuestKind.Minor : EventGuestKind.Adult;
        words.RemoveAll(w => w.Equals("adulto", StringComparison.OrdinalIgnoreCase) || w.Equals("adulta", StringComparison.OrdinalIgnoreCase));

        return new(parts[0], kind, words.Count == 0 ? null : string.Join(", ", words), adults, minors);
    }

    private static bool IsMinor(string word) =>
        word.ToLowerInvariant() is "menor" or "niño" or "niña";

    /// <summary>El mismo nombre sin acentos, mayúsculas ni espacios de más.</summary>
    private static string Key(string name) =>
        new([.. Spaces.Replace(name.Trim(), " ").ToLowerInvariant().Normalize(System.Text.NormalizationForm.FormD)
            .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)]);
}
