namespace AuraStay.Web.Common.Ui.Actions;

/// <summary>
/// Qué clase de gesto es una acción. El color sale de aquí y de ningún otro
/// sitio, para que «Eliminar» sea rojo en todas las tablas y «Editar» no sea
/// azul en una y gris en otra.
/// </summary>
public enum ActionTone
{
    /// <summary>Abrir, ver el detalle o el contenido. Azul de la marca.</summary>
    View,

    /// <summary>Editar o configurar. Celeste.</summary>
    Edit,

    /// <summary>Copiar, duplicar, imprimir, QR, compartir. Gris.</summary>
    Utility,

    /// <summary>Avanzar, confirmar, entregar, probar, reintentar. Verde.</summary>
    Positive,

    /// <summary>Cambia el estado hacia algo peor pero reversible. Ámbar.</summary>
    Caution,

    /// <summary>Eliminar, cancelar, devolver dinero. Rojo.</summary>
    Danger,
}

/// <summary>Una acción de una fila: qué dice, con qué icono, de qué tono y qué hace.</summary>
public sealed record RowAction(
    string Label,
    string Icon,
    ActionTone Tone,
    Func<Task> OnClick,
    bool Disabled = false,
    string? Hint = null,
    string? AriaLabel = null,
    string? Href = null)
{
    /// <summary>El color de Bootstrap que le toca a cada tono.</summary>
    public static string Color(ActionTone tone) => tone switch
    {
        ActionTone.View => "primary",
        ActionTone.Edit => "info",
        ActionTone.Positive => "success",
        ActionTone.Caution => "warning",
        ActionTone.Danger => "danger",
        _ => "dark",
    };

    /// <summary>La clase del botón de cada tono.</summary>
    public static string ButtonClass(ActionTone tone) =>
        tone == ActionTone.Utility ? "btn-light" : $"btn-{Color(tone)}-light";
}
