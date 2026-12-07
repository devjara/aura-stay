using System.Security.Claims;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Common.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Features.Auth.Identity;

/// <summary>
/// Construye el principal de la sesión: lo de Identity más lo de AuraStay.
/// </summary>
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
    public static IEnumerable<Claim> DomainClaims(User user)
    {
        yield return new Claim(AuthClaims.FullName, user.FullName);

        yield return new Claim(ClaimTypes.Role, user.Role.ToString());

        if (user.PropertyId is { } propertyId)
        {
            yield return new Claim(AuthClaims.PropertyId, propertyId.ToString());
        }
    }
}
