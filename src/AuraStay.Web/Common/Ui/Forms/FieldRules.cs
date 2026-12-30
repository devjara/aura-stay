using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Common.Validation;

namespace AuraStay.Web.Common.Ui.Forms;

/// <summary>
/// Las comprobaciones que repiten los formularios. Devuelven qué le falta al campo, o <c>null</c> si está bien.
/// </summary>
public static class FieldRules
{
    private static readonly EmailAttribute EmailRule = new();

    public static string? Text(string? value, string missing, int max = int.MaxValue, int min = 1)
    {
        var length = value?.Trim().Length ?? 0;

        return length == 0 ? missing
            : length < min ? $"Necesita al menos {min} caracteres."
            : length > max ? $"Admite hasta {max} caracteres."
            : null;
    }

    public static string? Number(decimal? value, decimal min, decimal max, string missing, int decimals = 2) =>
        value is not { } number ? missing
        : number < min || number > max ? $"Va de {min:#,0.###} a {max:#,0.###}."
        : decimal.Round(number, decimals) != number ? decimals == 0 ? "Escribe un número entero." : $"Admite hasta {decimals} decimales."
        : null;

    public static string? Email(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "Escribe el correo."
        : EmailRule.IsValid(value.Trim()) ? null
        : "Escribe un correo válido, por ejemplo nombre@dominio.com.";

    /// <summary>Pregunta a la misma regla que aplica el servidor al guardar.</summary>
    public static string? Explain(Action rule)
    {
        try
        {
            rule();
            return null;
        }
        catch (InvalidOperationException ex) when (ex.IsExplained())
        {
            return ex.Message;
        }
    }
}
