namespace AuraStay.Web.Common.Ui.Forms;

/// <summary>
/// Qué campos de un formulario ya se tocaron: el rojo sale al dejar un campo mal, no antes de escribir, y el verde en cuanto está bien.
/// </summary>
public sealed class FieldState
{
    private readonly HashSet<string> _touched = [];

    public void Touch(string field) => _touched.Add(field);

    /// <summary>Al abrir el formulario otra vez.</summary>
    public void Clear() => _touched.Clear();

    /// <summary>Si toca enseñar el problema de ese campo.</summary>
    public bool Shows(string field, string? problem) => problem is not null && _touched.Contains(field);

    /// <summary>Las clases del control según esté bien, mal o todavía sin tocar.</summary>
    public string Css(string field, string? problem, bool filled, string control = "form-control") =>
        problem is not null ? Shows(field, problem) ? $"{control} is-invalid" : control
        : filled ? $"{control} is-valid" : control;
}
