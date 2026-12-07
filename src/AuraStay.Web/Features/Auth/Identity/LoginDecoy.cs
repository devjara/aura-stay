using System.Security.Cryptography;
using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.AspNetCore.Identity;

namespace AuraStay.Web.Features.Auth.Identity;

/// <summary>
/// Hash de una contraseña que nadie tiene, para gastar el mismo tiempo cuando
/// el correo no existe.
/// </summary>
public sealed class LoginDecoy(IPasswordHasher<User> hasher)
{
    private static string? _hash;

    /// <summary>
    /// Verifica la contraseña contra el señuelo. El resultado se descarta: lo
    /// que importa es el tiempo.
    /// </summary>
    public void Spend(string password)
    {
        var decoy = _hash ??= hasher.HashPassword(
            new User(), Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));

        hasher.VerifyHashedPassword(new User(), decoy, password);
    }
}
