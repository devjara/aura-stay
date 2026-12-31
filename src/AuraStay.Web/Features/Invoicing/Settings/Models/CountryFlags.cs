namespace AuraStay.Web.Features.Invoicing.Settings.Models;

/// <summary>Las banderas dibujadas, porque Windows no pinta las de los emojis.</summary>
public static class CountryFlags
{
    /// <summary>Los países que se ofrecen con su bandera; los demás salen en la lista.</summary>
    public static readonly IReadOnlyList<string> Featured = ["MX", "BR", "AR", "CO", "CL", "PE"];

    private static readonly IReadOnlyDictionary<string, (string Path, string Fill)[]> Drawn = new Dictionary<string, (string, string)[]>
    {
        ["MX"] =
        [
            ("M0 0h10v20H0z", "#006847"),
            ("M10 0h10v20H10z", "#ffffff"),
            ("M20 0h10v20H20z", "#ce1126"),
            ("M11.9 10.2a3.1 3.1 0 0 0 6.2 0h-.9a2.2 2.2 0 0 1-4.4 0z", "#2f7d4f"),
            ("M12.7 8.4c.7-1.4 1.7-2 2.7-1.9l1-.6.3 1c.8.7.9 2 .3 3.1l-1 1.7h-1.6l.2-1.3c-1.1.1-1.7-.8-1.9-2z", "#8a5a2b")
        ],
        ["BR"] =
        [
            ("M0 0h30v20H0z", "#009c3b"),
            ("M15 2.2 27.3 10 15 17.8 2.7 10z", "#ffdf00"),
            ("M10.6 10a4.4 4.4 0 1 0 8.8 0a4.4 4.4 0 1 0 -8.8 0z", "#002776"),
            ("M10.75 8.85c3-.55 6.2.35 8.5 2.45l-.4.95c-2.2-2-5.2-2.9-8.2-2.4z", "#ffffff")
        ],
        ["AR"] =
        [
            ("M0 0h30v20H0z", "#74acdf"),
            ("M0 6.67h30v6.66H0z", "#ffffff"),
            ("M16.29 9.45L17.90 10.00L16.29 10.55zM16.30 10.53L17.05 12.05L15.53 11.30zM15.55 11.29L15.00 12.90L14.45 11.29zM14.47 11.30L12.95 12.05L13.70 10.53zM13.71 10.55L12.10 10.00L13.71 9.45zM13.70 9.47L12.95 7.95L14.47 8.70zM14.45 8.71L15.00 7.10L15.55 8.71zM15.53 8.70L17.05 7.95L16.30 9.47z", "#e39a0b"),
            ("M13.5 10a1.5 1.5 0 1 0 3 0a1.5 1.5 0 1 0 -3 0z", "#f6b40e")
        ],
        ["CO"] =
        [
            ("M0 0h30v10H0z", "#fcd116"),
            ("M0 10h30v5H0z", "#003893"),
            ("M0 15h30v5H0z", "#ce1126")
        ],
        ["CL"] =
        [
            ("M0 0h30v10H0z", "#ffffff"),
            ("M0 10h30v10H0z", "#d52b1e"),
            ("M0 0h10v10H0z", "#0039a6"),
            ("M5.00 2.30L5.63 4.13L7.57 4.17L6.03 5.33L6.59 7.18L5.00 6.08L3.41 7.18L3.97 5.33L2.43 4.17L4.37 4.13z", "#ffffff")
        ],
        ["PE"] =
        [
            ("M0 0h10v20H0z", "#d91023"),
            ("M10 0h10v20H10z", "#ffffff"),
            ("M20 0h10v20H20z", "#d91023")
        ],
        ["XX"] =
        [
            ("M0 0h30v20H0z", "#dbeafe"),
            ("M8.4 10a6.6 6.6 0 1 0 13.2 0a6.6 6.6 0 1 0 -13.2 0z", "#5b8fc7"),
            ("M8.4 9.5h13.2v1H8.4zM14.5 3.4h1v13.2h-1z", "#ffffff"),
            ("M15 3.4c-4.8 3.6-4.8 9.6 0 13.2v-1.1c-3.4-3-3.4-8 0-11zM15 3.4c4.8 3.6 4.8 9.6 0 13.2v-1.1c3.4-3 3.4-8 0-11z", "#ffffff")
        ]
    };

    /// <summary>Un país sin dibujo sale con el globo.</summary>
    public static IReadOnlyList<(string Path, string Fill)> For(string? country) =>
        Drawn.TryGetValue(country ?? "", out var flag) ? flag : Drawn["XX"];
}
