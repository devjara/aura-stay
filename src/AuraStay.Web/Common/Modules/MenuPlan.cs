namespace AuraStay.Web.Common.Modules;

/// <summary>Una pantalla dentro de la cinta o de la barra del teléfono.</summary>
public sealed record MenuScreen(string Title, string ShortTitle, string Path, string Icon, string Hint, string Tone, bool IsDaily);

/// <summary>Las pantallas de un módulo, con su nombre encima.</summary>
public sealed record MenuGroup(string Name, IReadOnlyList<MenuScreen> Screens);

/// <summary>Una pestaña de la cinta.</summary>
public sealed record MenuTab(string Name, IReadOnlyList<MenuGroup> Groups)
{
    public int Count => Groups.Sum(g => g.Screens.Count);
}

/// <summary>
/// Cómo se enseña el menú a una persona según cuántas pantallas puede abrir:
/// pocas en una cinta y el resto en una cinta con pestañas.
/// </summary>
public sealed class MenuPlan
{
    public const int SingleBandLimit = 12;
    public const int FewScreensLimit = 7;
    public const int BarSlots = 5;

    private MenuPlan(IReadOnlyList<MenuGroup> groups, IReadOnlyList<MenuTab> tabs)
    {
        Groups = groups;
        Tabs = tabs;
        Screens = groups.SelectMany(g => g.Screens).ToList();
    }

    public IReadOnlyList<MenuGroup> Groups { get; }
    public IReadOnlyList<MenuTab> Tabs { get; }
    public IReadOnlyList<MenuScreen> Screens { get; }

    public bool HasTabs => Tabs.Count > 1;

    /// <summary>
    /// Si las opciones llenan el ancho. Con pestañas nunca: cada opción
    /// conserva su sitio al cambiar de una a otra.
    /// </summary>
    public bool FillsWidth => !HasTabs && Screens.Count <= FewScreensLimit;

    /// <summary>Arma el plan a partir del menú ya recortado a lo que la sesión puede abrir.</summary>
    public static MenuPlan Build(IReadOnlyList<MainMenuItems> items)
    {
        var sections = new List<(string Name, List<MenuGroup> Groups)>();

        foreach (var item in items)
        {
            if (!string.IsNullOrEmpty(item.MenuTitle))
            {
                sections.Add((item.MenuTitle, []));
                continue;
            }

            if (sections.Count == 0)
                sections.Add(("", []));

            var (name, groups) = sections[^1];

            if (item.Children is { Length: > 0 } children)
            {
                groups.Add(new MenuGroup(item.Title, children.Select(c => ToScreen(c, c.Module ?? item.Module)).ToList()));
            }
            else if (groups.Count > 0 && groups[^1].Name == name)
            {
                groups[^1] = groups[^1] with { Screens = [.. groups[^1].Screens, ToScreen(item, item.Module)] };
            }
            else
            {
                groups.Add(new MenuGroup(name, [ToScreen(item, item.Module)]));
            }
        }

        var all = sections.SelectMany(s => s.Groups).ToList();
        var count = all.Sum(g => g.Screens.Count);

        if (count <= SingleBandLimit || sections.Count < 3)
            return new MenuPlan(all, [new MenuTab("", all)]);

        var home = sections[0].Groups;
        return new MenuPlan(all, sections.Skip(1).Select(s => new MenuTab(s.Name, [.. home, .. s.Groups])).ToList());
    }

    /// <summary>La pantalla que corresponde a una ruta: la misma o la que la contiene, como la ficha de una persona.</summary>
    public MenuScreen? Find(string path)
    {
        var current = OwnerPath(path is "" or "/" ? "/index" : path.TrimEnd('/'));

        return Screens
            .Where(s => current.Equals(s.Path, StringComparison.OrdinalIgnoreCase)
                || current.StartsWith(s.Path + "/", StringComparison.OrdinalIgnoreCase))
            .MaxBy(s => s.Path.Length);
    }

    /// <summary>La cuenta de una mesa no sale en el menú: cuenta como Servicio, de donde se llega.</summary>
    public static string OwnerPath(string path) =>
        path.StartsWith("/restaurant/checks/", StringComparison.OrdinalIgnoreCase) ? "/restaurant/service" : path;

    /// <summary>La pestaña que contiene la pantalla abierta; la primera si está en todas o en ninguna.</summary>
    public MenuTab TabOf(MenuScreen? screen) =>
        Tabs.FirstOrDefault(t => screen is not null && t.Groups.Any(g => g.Screens.Contains(screen))) ?? Tabs[0];

    /// <summary>
    /// Lo que va en la barra del teléfono. Si todo cabe, todo; si no, cuatro
    /// pantallas, primero las de uso diario, y el resto queda en «Más».
    /// </summary>
    public IReadOnlyList<MenuScreen> BarScreens()
    {
        if (Screens.Count <= BarSlots)
            return Screens;

        var chosen = Screens.Where(s => s.IsDaily).Concat(Screens.Where(s => !s.IsDaily)).Take(BarSlots - 1).ToHashSet();
        return Screens.Where(chosen.Contains).ToList();
    }

    private static MenuScreen ToScreen(MainMenuItems item, string? module) =>
        new(item.Title, item.ShortTitle ?? item.Title, item.Path, item.Icon, item.Hint, module ?? "home", item.IsDaily);
}
