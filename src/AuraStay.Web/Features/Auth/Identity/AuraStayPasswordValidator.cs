using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Common.Security;
using Microsoft.AspNetCore.Identity;

namespace AuraStay.Web.Features.Auth.Identity;

/// <summary>
/// Conecta <see cref="PasswordPolicy"/> al punto de extensión de Identity.
/// </summary>
/// <remarks>
/// Se añade al validador de serie en vez de sustituirlo, así que las dos
/// reglas corren: la longitud mínima la exige también
/// <c>IdentityOptions.Password</c>, y los interruptores de clase de carácter
/// quedan apagados allí porque la regla de aquí es «tres clases de cuatro», no
/// «todas».
/// </remarks>
public sealed class AuraStayPasswordValidator : IPasswordValidator<User>
{
    public Task<IdentityResult> ValidateAsync(UserManager<User> manager, User user, string? password)
    {
        if (PasswordPolicy.IsAcceptable(password, out var problem))
        {
            return Task.FromResult(IdentityResult.Success);
        }

        return Task.FromResult(IdentityResult.Failed(new IdentityError
        {
            Code = PasswordPolicy.ErrorCode,
            Description = problem!
        }));
    }
}
