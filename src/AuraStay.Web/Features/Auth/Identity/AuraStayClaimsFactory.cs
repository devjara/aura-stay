using System.Security.Claims;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Common.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Features.Auth.Identity;

/// <summary>
/// Construye el principal de la sesión: lo de Identity más lo de AuraStay.
/// </summary>
/// <remarks>
/// <para>
/// <b>Esta clase es obligatoria, no un adorno.</b> El validador del sello de
/// seguridad no solo comprueba el sello: cuando coincide, <b>vuelve a generar
/// el principal</b> con esta fábrica y reemplaza la cookie. Si los claims
/// propios se añadieran a mano al iniciar sesión —como se hacía antes—, la
/// primera revalidación los borraría y a los pocos minutos
/// <c>SessionTenantContext</c> se quedaría sin propiedad: el panel se vaciaría
/// solo, sin ningún error. Poniéndolos aquí, cada regeneración los vuelve a
/// escribir.
/// </para>
/// <para>
/// De la base vienen <c>NameIdentifier</c>, <c>Name</c> (el correo, porque
/// <c>UserName</c> es el correo), <c>Email</c> y el claim del sello. Aquí se
/// añaden los tres que son del dominio.
/// </para>
/// </remarks>
public sealed class AuraStayClaimsFactory(
    UserManager<User> users,
    IOptions<IdentityOptions> options)
    : UserClaimsPrincipalFactory<User>(users, options)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(User user)
    {
        var identity = await base.GenerateClaimsAsync(user);

        identity.AddClaims(DomainClaims(user));

        return identity;
    }

    /// <summary>
    /// Los claims que son de AuraStay y no de Identity.
    /// </summary>
    /// <remarks>
    /// Estática y pura, aparte del método de arriba: es la parte que decide
    /// qué ve la sesión, y así se prueba sin levantar un <c>UserManager</c>
    /// con su almacén y su base de datos detrás. Lo que queda en
    /// <c>GenerateClaimsAsync</c> es la llamada a la clase base, que es código
    /// del framework.
    /// </remarks>
    public static IEnumerable<Claim> DomainClaims(User user)
    {
        // El nombre para mostrar va en un claim propio y no se pisa
        // `ClaimTypes.Name`, que Identity reserva para `UserName`. Son dos
        // cosas distintas: con qué entras y cómo te llamas.
        yield return new Claim(AuthClaims.FullName, user.FullName);

        yield return new Claim(ClaimTypes.Role, user.Role.ToString());

        // La claim de propiedad se OMITE cuando el usuario no tiene ninguna,
        // en vez de ir vacía.
        //
        // Solo un SuperAdmin está en ese caso, y quien decide el acceso total
        // es el rol. `SessionTenantContext` exige exactamente una claim y que
        // sea un Guid, así que una cadena vacía no valdría de nada: no se
        // distingue de un valor corrupto. El resultado es que una sesión sin
        // claim de propiedad y sin rol SuperAdmin no ve ninguna fila, que es
        // la dirección correcta del fallo.
        if (user.PropertyId is { } propertyId)
        {
            yield return new Claim(AuthClaims.PropertyId, propertyId.ToString());
        }
    }
}
