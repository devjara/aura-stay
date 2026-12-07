using System.Security.Claims;

namespace AuraStay.Web.Common.Security;

/// <summary>
/// Quién está operando: el id y el nombre del usuario de la sesión.
/// </summary>
public sealed class SessionUser(PrincipalAccessor principal)
{
    /// <summary><c>null</c> si no hay sesión, o si la claim no es un GUID.</summary>
    public Guid? Id => ReadId(principal.Current);

    /// <summary>Nombre para mostrar; <c>null</c> si no hay sesión.</summary>
    public string? FullName => ReadFullName(principal.Current);

    /// <summary>
    /// Traduce un principal a su id de usuario.
    /// </summary>
    public static Guid? ReadId(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var claims = user.FindAll(ClaimTypes.NameIdentifier).ToArray();

        if (claims.Length != 1)
        {
            return null;
        }

        return Guid.TryParse(claims[0].Value, out var id) && id != Guid.Empty
            ? id
            : null;
    }

    public static string? ReadFullName(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var name = user.FindFirst(AuthClaims.FullName)?.Value;

        return string.IsNullOrWhiteSpace(name) ? null : name;
    }
}
