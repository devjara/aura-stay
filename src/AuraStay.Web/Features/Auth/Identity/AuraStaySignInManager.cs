using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Features.Auth.Identity;

/// <summary>
/// El gestor de acceso de Identity, con <c>IsActive</c> añadido.
/// </summary>
public sealed class AuraStaySignInManager(
    UserManager<User> userManager,
    IHttpContextAccessor contextAccessor,
    IUserClaimsPrincipalFactory<User> claimsFactory,
    IOptions<IdentityOptions> optionsAccessor,
    ILogger<SignInManager<User>> logger,
    IAuthenticationSchemeProvider schemes,
    IUserConfirmation<User> confirmation)
    : SignInManager<User>(
        userManager, contextAccessor, claimsFactory, optionsAccessor, logger, schemes, confirmation)
{
    public override async Task<bool> CanSignInAsync(User user)
    {
        if (!user.IsActive)
        {
            Logger.LogInformation("Usuario desactivado: no puede iniciar sesión.");
            return false;
        }

        return await base.CanSignInAsync(user);
    }
}
