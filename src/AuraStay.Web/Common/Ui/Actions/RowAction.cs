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
/// <param name="Label">El texto junto al icono: una o dos palabras.</param>
/// <param name="Icon">Clase completa del icono (`ti ti-pencil`, `ri-edit-line`).</param>
/// <param name="Tone">Decide el color.</param>
/// <param name="OnClick">Lo que hace.</param>
/// <param name="Disabled">Se ve, pero no se puede pulsar.</param>
/// <param name="Hint">Por qué está desactivada, o un matiz que no cabe en el texto.</param>
/// <param name="AriaLabel">Etiqueta para lectores de pantalla, con el nombre de la fila.</param>
public sealed record RowAction(
    string Label,
    string Icon,
    ActionTone Tone,
    Func<Task> OnClick,
    bool Disabled = false,
    string? Hint = null,
    string? AriaLabel = null)
{
    /// <summary>El color de Bootstrap que le toca a cada tono.</summary>
    public static string Color(ActionTone tone) => tone switch
    {
        ActionTone.View => "primary",
        ActionTone.Edit => "info",
        ActionTone.Positive => "success",
        ActionTone.Caution => "warning",
        ActionTone.Danger => "danger",
        // No `secondary`: en Vyzor es rosa y se confunde con el rojo de
        // Eliminar. `dark` es el gris del tema y se invierte en modo oscuro.
        _ => "dark",
    };

    /// <summary>La clase del botón de cada tono.</summary>
    /// <remarks>
    /// Utilidad es la excepción: `btn-dark-light` en Vyzor casi no tiene fondo
    /// y el botón se leía como texto suelto. `btn-light` es el gris sólido.
    /// </remarks>
    public static string ButtonClass(ActionTone tone) =>
        tone == ActionTone.Utility ? "btn-light" : $"btn-{Color(tone)}-light";
}
