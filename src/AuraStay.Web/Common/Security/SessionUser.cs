using System.Security.Claims;

namespace AuraStay.Web.Common.Security;

/// <summary>
/// Quién está operando: el id y el nombre del usuario de la sesión.
/// </summary>
/// <remarks>
/// <para>
/// Existe porque las tablas de bitácora lo piden. <c>BookingStatusHistory</c>
/// y <c>Payment</c> guardan <b>quién</b> hizo el cambio, y las dos columnas
/// son anulables con un significado concreto: <c>null</c> quiere decir «no fue
/// una persona» —web, webhook o iCal—. Escribir <c>null</c> porque el servicio
/// no sabía quién era convertiría esa columna en ruido: la única tabla que
/// existe para saber qué pasó de verdad diría que el check-in lo hizo la web.
/// </para>
/// <para>
/// El id sale de <c>ClaimTypes.NameIdentifier</c>, que es donde lo pone la
/// fábrica de claims de Identity (<c>IdentityOptions.ClaimsIdentity
/// .UserIdClaimType</c>, que no se cambia). Eso importa: al rotar el sello de
/// seguridad el principal se <b>regenera</b> con esa misma fábrica, así que
/// esta claim sobrevive a la revalidación igual que las del dominio.
/// </para>
/// </remarks>
public sealed class SessionUser(PrincipalAccessor principal)
{
    /// <summary><c>null</c> si no hay sesión, o si la claim no es un GUID.</summary>
    public Guid? Id => ReadId(principal.Current);

    /// <summary>Nombre para mostrar; <c>null</c> si no hay sesión.</summary>
    public string? FullName => ReadFullName(principal.Current);

    /// <summary>
    /// Traduce un principal a su id de usuario.
    /// </summary>
    /// <remarks>
    /// Estática y pura, como <c>SessionTenantContext.ReadScope</c>: así se
    /// prueba sin servidor, sin base de datos y sin circuito.
    /// </remarks>
    public static Guid? ReadId(ClaimsPrincipal? user)
    {
        if (user?.Identity?.IsAuthenticated != true)
        {
            return null;
        }

        var claims = user.FindAll(ClaimTypes.NameIdentifier).ToArray();

        // Dos ids en la misma sesión no es un caso de uso: es una sesión mal
        // construida. No se elige uno, igual que con la claim de propiedad.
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
