using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Features.Auth.Identity;

/// <summary>
/// El gestor de acceso de Identity, con <c>IsActive</c> añadido.
/// </summary>
/// <remarks>
/// <para>
/// Identity no conoce el concepto de usuario desactivado, y
/// <c>CanSignInAsync</c> es su punto de extensión para añadirlo: lo consulta
/// <c>PreSignInCheck</c>, así que cualquier camino que pase por
/// <c>PasswordSignInAsync</c> rechaza a un desactivado sin que haya que
/// acordarse.
/// </para>
/// <para>
/// <b>Pero el login del panel no pasa por ahí</b>, y es deliberado.
/// <c>PreSignInCheck</c> corre <i>antes</i> de verificar la contraseña, de
/// modo que devolvería «no permitido» a quien solo acertó el correo: un
/// oráculo para averiguar qué cuentas existen en el hotel, que es justo lo que
/// el formulario evita con tanto cuidado. <c>AuthService</c> compone los
/// primitivos de <c>UserManager</c> en el orden correcto —bloqueo,
/// contraseña, y solo entonces <c>IsActive</c>— y esta clase queda como
/// defensa en profundidad para el resto.
/// </para>
/// <para>
/// Quien ya estaba dentro cuando lo desactivan no se va por aquí: lo echa el
/// sello de seguridad que rota <c>SecurityStampInterceptor</c>.
/// </para>
/// </remarks>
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
