public class MainMenuItems
{
    public string MenuTitle { get; set; }
    public string Title { get; set; }
    public string Path { get; set; }
    public string Svg { get; set; }
    public string Icon { get; set; }
    public string Type { get; set; }
    public int RandomNumber { get; set; }
    public string BadgeClass { get; set; }
    public string BadgeValue { get; set; }
    public bool Active { get; set; }
    public bool Selected { get; set; }
    public bool DirChange { get; set; }
    public MainMenuItems[]? Children { get; set; }

    /// <summary>Módulo contratado sin el cual la entrada no se muestra: <c>cms</c>.</summary>
    public string? PropertyModule { get; init; }

    /// <summary>Solo la ve SuperAdmin, como la activación de módulos contratados.</summary>
    public bool SuperAdminOnly { get; init; }

    /// <summary>Permiso de consulta que exige la entrada; en un agrupador vale para las hijas que no tengan el suyo. Sin él, la ve cualquiera.</summary>
    public string? Module { get; init; }

    /// <summary>Descripción corta que lleva la tarjeta de la cinta.</summary>
    public string Hint { get; init; } = "";

    /// <summary>Nombre corto para la barra del teléfono; sin él se usa <see cref="Title"/>.</summary>
    public string? ShortTitle { get; init; }

    /// <summary>Pantalla de uso diario: tiene preferencia en la barra del teléfono.</summary>
    public bool IsDaily { get; init; }

    public MainMenuItems(string title = "", string path = "", int randomNumber = 0,string svg = "", string icon = "", string type = "", string menuTitle = "", string badgeClass = "", string badgeValue = "", bool active = false, bool selected = false, bool dirChange = false, MainMenuItems[]? children = null)
    {
        MenuTitle = menuTitle;
        Title = title;
        Path = path;
        RandomNumber = randomNumber;
        Icon = icon;
        Svg = svg;
        Type = type;
        BadgeClass = badgeClass;
        BadgeValue = badgeValue;
        Active = active;
        Selected = selected;
        DirChange = dirChange;
        Children = children;
    }
}
