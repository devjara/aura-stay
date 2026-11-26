namespace AuraStay.Web.Common.Security;

/// <summary>
/// Qué contraseña se acepta al fijarla.
/// </summary>
/// <remarks>
/// <para>
/// Es lo único que sobrevive del hasher propio: <b>el hasheo lo hace ahora
/// ASP.NET Core Identity</b> (PBKDF2-HMAC-SHA256, con las iteraciones
/// configuradas en <c>Program.cs</c>). Dos implementaciones de hasheo en el
/// mismo proyecto son peores que una, aunque las dos estén bien.
/// </para>
/// <para>
/// La regla sí se queda, porque no es la de Identity: Identity pide
/// «mayúscula Y dígito Y símbolo» con interruptores independientes, y aquí la
/// regla es <b>tres clases de cuatro</b>, que admite una frase larga sin
/// símbolos y rechaza igual una contraseña pobre. Se conecta a Identity como
/// un <c>IPasswordValidator</c>, que es su punto de extensión para esto.
/// </para>
/// <para>
/// <b>No se sanea, se rechaza.</b> Limpiar caracteres de una contraseña la
/// cambia en silencio: la persona teclearía lo mismo mañana y no entraría, sin
/// ninguna pista de por qué. Esa es la diferencia con los campos de texto
/// normales, donde sanear es lo correcto.
/// </para>
/// </remarks>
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
