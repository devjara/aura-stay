namespace AuraStay.Web.Common.Ui.Empty;

/// <summary>Por qué no hay nada que mostrar. Decide el color, el icono y el botón.</summary>
public enum EmptyKind
{
    /// <summary>Todavía no se ha creado nada.</summary>
    FirstUse,

    /// <summary>Hay datos, pero ninguno pasa los filtros.</summary>
    NoMatches,

    /// <summary>Esa fecha o ese periodo no tiene nada.</summary>
    NoneInPeriod,

    /// <summary>Que esté vacío es buena noticia.</summary>
    AllDone,

    /// <summary>La carga falló: no se sabe si hay algo.</summary>
    LoadFailed,

    /// <summary>Falta elegir algo o no hay acceso.</summary>
    Notice
}

/// <summary>Cuánto espacio ocupa el vacío.</summary>
public enum EmptySize
{
    /// <summary>La pantalla entera está vacía.</summary>
    Page,

    /// <summary>Dentro de una tabla o una tarjeta.</summary>
    Block,

    /// <summary>Un renglón, para listas cortas y ventanas.</summary>
    Line
}

/// <summary>La ilustración de cada módulo.</summary>
public enum EmptyArt
{
    Units,
    Venues,
    Dishes,
    Bookings,
    Luggage,
    Supplies,
    Payments,
    Events,
    Services,
    Coupons,
    Staff,
    Devices,
    LostProperty,
    TableBookings,
    TableService,
    Goals,
    Alerts,
    Media,
    Sections,
    Unplugged,
    VenueClosed,
    Invoicing,
    Sales
}

/// <summary>Lo que cada situación y cada módulo traen de serie.</summary>
public static class EmptyDefaults
{
    /// <summary>El nombre que usa la hoja de estilos.</summary>
    public static string Css(this EmptyKind kind) => kind switch
    {
        EmptyKind.FirstUse => "first",
        EmptyKind.NoMatches => "filtered",
        EmptyKind.NoneInPeriod => "period",
        EmptyKind.AllDone => "done",
        EmptyKind.LoadFailed => "failed",
        _ => "notice"
    };

    /// <summary>El icono de la situación cuando la pantalla no pide otro.</summary>
    public static string Icon(this EmptyKind kind) => kind switch
    {
        EmptyKind.FirstUse => "ti ti-plus",
        EmptyKind.NoMatches => "ti ti-zoom-cancel",
        EmptyKind.NoneInPeriod => "ti ti-calendar-off",
        EmptyKind.AllDone => "ti ti-check",
        EmptyKind.LoadFailed => "ti ti-alert-triangle",
        _ => "ti ti-info-circle"
    };

    /// <summary>El texto del botón cuando la pantalla no pide otro.</summary>
    public static string? Action(this EmptyKind kind) => kind switch
    {
        EmptyKind.NoMatches => "Limpiar filtros",
        EmptyKind.NoneInPeriod => "Elegir otro día",
        _ => null
    };

    /// <summary>El icono del botón.</summary>
    public static string? ActionIcon(this EmptyKind kind) => kind switch
    {
        EmptyKind.FirstUse => "ti ti-plus",
        EmptyKind.NoMatches => "ti ti-filter-off",
        EmptyKind.NoneInPeriod => "ti ti-calendar",
        _ => null
    };

    /// <summary>La dirección del dibujo, con el fragmento que lo pinta.</summary>
    public static string Source(this EmptyArt art) => $"assets/images/aurastay/empty/{FileName(art)}.svg#art";

    /// <summary>El fichero del dibujo, sin extensión.</summary>
    public static string FileName(this EmptyArt art) => art switch
    {
        EmptyArt.LostProperty => "lost-property",
        EmptyArt.TableBookings => "table-bookings",
        EmptyArt.TableService => "table-service",
        EmptyArt.VenueClosed => "venue-closed",
        _ => art.ToString().ToLowerInvariant()
    };
}
