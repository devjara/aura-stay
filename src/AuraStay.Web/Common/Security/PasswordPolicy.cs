namespace AuraStay.Web.Common.Security;

/// <summary>
/// Qué contraseña se acepta al fijarla.
/// </summary>
public static class PasswordPolicy
{
    /// <summary>Longitud mínima aceptada al fijar una contraseña.</summary>
    public const int MinLength = 12;

    /// <summary>
    /// Tope de longitud. No es una restricción de seguridad sino de servicio:
    /// PBKDF2 procesa toda la entrada, así que una contraseña de un megabyte
    /// sería una denegación de servicio barata de provocar.
    /// </summary>
    public const int MaxLength = 256;

    /// <summary>Código del error, para <c>IdentityResult</c>.</summary>
    public const string ErrorCode = "AuraStayPasswordPolicy";

    public static bool IsAcceptable(string? password, out string? problem)
    {
        if (string.IsNullOrEmpty(password))
        {
            problem = "La contraseña no puede estar vacía.";
            return false;
        }

        if (password.Length < MinLength)
        {
            problem = $"La contraseña necesita al menos {MinLength} caracteres.";
            return false;
        }

        if (password.Length > MaxLength)
        {
            problem = $"La contraseña no puede pasar de {MaxLength} caracteres.";
            return false;
        }

        if (password.Any(char.IsControl))
        {
            problem = "La contraseña no puede contener caracteres de control.";
            return false;
        }

        var classes = 0;
        if (password.Any(char.IsLower)) classes++;
        if (password.Any(char.IsUpper)) classes++;
        if (password.Any(char.IsDigit)) classes++;
        if (password.Any(c => !char.IsLetterOrDigit(c))) classes++;

        if (classes < 3)
        {
            problem = "Combina al menos tres de estos: minúsculas, mayúsculas, dígitos y símbolos.";
            return false;
        }

        problem = null;
        return true;
    }
}
