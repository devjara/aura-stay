using System.ComponentModel.DataAnnotations;
using System.Reflection;
using Microsoft.AspNetCore.Components.Forms;

namespace AuraStay.Web.Common.Ui.Forms;

/// <summary>
/// Pinta los campos de un <c>EditForm</c> igual que <see cref="FieldState"/>: rojo si tiene un problema, verde si lleva reglas y las cumple.
/// </summary>
public sealed class FieldColorProvider : FieldCssClassProvider
{
    public static readonly FieldColorProvider Instance = new();

    public override string GetFieldCssClass(EditContext editContext, in FieldIdentifier fieldIdentifier)
    {
        if (editContext.GetValidationMessages(fieldIdentifier).Any())
            return "is-invalid";

        var property = fieldIdentifier.Model.GetType().GetProperty(fieldIdentifier.FieldName);
        if (property is null || !property.GetCustomAttributes<ValidationAttribute>().Any())
            return "";

        var value = property.GetValue(fieldIdentifier.Model);
        if (value is null or "")
            return "";

        var context = new ValidationContext(fieldIdentifier.Model) { MemberName = fieldIdentifier.FieldName };
        return Validator.TryValidateProperty(value, context, null) ? "is-valid" : editContext.IsModified(fieldIdentifier) ? "is-invalid" : "";
    }
}
