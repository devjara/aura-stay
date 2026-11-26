using System.Security.Cryptography;
using AuraStay.Web.Common.Persistence.Entities;
using Microsoft.AspNetCore.Identity;

namespace AuraStay.Web.Features.Auth.Identity;

/// <summary>
/// Hash de una contraseña que nadie tiene, para gastar el mismo tiempo cuando
/// el correo no existe.
/// </summary>
/// <remarks>
/// <para>
/// Sin esto, un correo inexistente responde en microsegundos y uno real en
/// cientos de milisegundos: la diferencia es un oráculo que permite enumerar
/// las cuentas del hotel sin acertar ninguna contraseña. Identity no trae nada
/// para esto —<c>CheckPasswordAsync</c> necesita un usuario— así que el
/// señuelo se construye con <b>el mismo <c>IPasswordHasher</c></b> que usan
/// las cuentas reales, para que el coste coincida aunque mañana cambien las
/// iteraciones.
/// </para>
/// <para>
/// <b>El hash se calcula una vez por proceso.</b> Calcularlo en cada intento
/// costaría dos pasadas de PBKDF2 en lugar de una, y un correo inexistente
/// tardaría el doble que uno real: el mismo oráculo, al revés. La carrera entre
/// dos peticiones que lo inicializan a la vez es inofensiva —las dos producen
/// un hash válido y gana la última— y sale más barata que un candado en el
/// camino del login.
/// </para>
/// </remarks>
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
