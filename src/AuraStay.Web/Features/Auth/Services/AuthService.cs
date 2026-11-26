using System.Security.Claims;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Validation;
using AuraStay.Web.Features.Auth.Identity;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;

namespace AuraStay.Web.Features.Auth.Services;

/// <summary>En qué acabó un intento de inicio de sesión.</summary>
public enum LoginOutcome
{
    Success,

    /// <summary>
    /// Correo o contraseña mal. <b>Un solo valor para los dos casos</b>: dos
    /// mensajes distintos convertirían el formulario en un comprobador de qué
    /// correos existen en el hotel.
    /// </summary>
    InvalidCredentials,

    /// <summary>
    /// La contraseña era correcta pero el usuario está desactivado.
    /// </summary>
    /// <remarks>
    /// Se comprueba <b>después</b> de verificar la contraseña, nunca antes.
    /// Avisar de "cuenta inactiva" a quien no acertó la contraseña revelaría
    /// que la cuenta existe; a quien sí la acertó no se le revela nada que no
    /// supiera ya.
    /// </remarks>
    Inactive,

    /// <summary>Demasiados intentos: freno activo.</summary>
    Throttled
}

/// <param name="RetryAfter">Solo con <see cref="LoginOutcome.Throttled"/>.</param>
public readonly record struct LoginResult(LoginOutcome Outcome, TimeSpan RetryAfter = default)
{
    public bool Succeeded => Outcome == LoginOutcome.Success;
}

/// <summary>
/// Autenticación del panel: ASP.NET Core Identity con cookie <c>HttpOnly</c>.
/// </summary>
/// <remarks>
/// <para>
/// <b>Identity como biblioteca, no como producto.</b> La pantalla de acceso es
/// nuestra —diseño, renderizado estático, recuperación en línea— y por debajo
/// están los primitivos de Identity: el hasheo, el bloqueo por intentos
/// persistido, el sello de seguridad que cierra sesiones abiertas y los
/// proveedores de token. No entra su interfaz generada ni sus tablas de roles.
/// </para>
/// <para>
/// <b>Cookie y no JWT en el navegador.</b> En Blazor Server el estado vive en
/// el circuito del servidor; un token accesible desde JavaScript quedaría
/// expuesto a cualquier XSS, y dentro del circuito SignalR no hay respuesta
/// HTTP donde escribir cabeceras, así que no habría forma de rotarlo de modo
/// seguro. Los JWT y <c>auth.RefreshTokens</c> son para las Minimal APIs
/// públicas de las cuatro pieles, que no tienen circuito.
/// </para>
/// <para>
/// <b>Por qué no se llama a <c>PasswordSignInAsync</c>.</b> Ese método corre
/// <c>PreSignInCheck</c> antes de verificar la contraseña, así que responde
/// «no permitido» a quien solo acertó el correo de una cuenta desactivada: un
/// oráculo de enumeración. Aquí se componen los primitivos de
/// <c>UserManager</c> en el orden que no filtra nada —freno, bloqueo,
/// contraseña y solo entonces <c>IsActive</c>— que es exactamente lo que hace
/// <c>CheckPasswordSignInAsync</c> por dentro, con los pasos puestos en otro
/// orden.
/// </para>
/// </remarks>
public sealed class AuthService(
    UserManager<User> users,
    SignInManager<User> signIn,
    LoginDecoy decoy,
    LoginThrottle throttle,
    ILogger<AuthService> log)
{
    /// <summary>Nombre de la cookie. Sin versión ni marca del framework.</summary>
    public const string CookieName = "AuraStay.Auth";

    private static readonly TimeSpan PersistentLifetime = TimeSpan.FromDays(14);

    public async Task<LoginResult> SignInAsync(
        HttpContext http,
        string email,
        string password,
        bool staySignedIn,
        CancellationToken ct = default)
    {
        var address = http.Connection.RemoteIpAddress?.ToString();

        // El freno por dirección va primero: así un ataque no llega ni a la
        // base de datos ni a gastar las iteraciones de PBKDF2 de un intento.
        //
        // Complementa el bloqueo de Identity y no lo sustituye: el de Identity
        // es por cuenta y persiste en la base; este es por origen y vive en
        // memoria. El personal del hotel comparte una IP pública, así que los
        // dos límites son distintos a propósito.
        var verdict = throttle.Check(email, address);

        if (verdict.Blocked)
        {
            log.LogWarning("Inicio de sesión frenado para {Email} desde {Address}.", email, address);
            return new LoginResult(LoginOutcome.Throttled, verdict.RetryAfter);
        }

        var normalized = email.Trim().ToLowerInvariant();
        var user = await users.FindByEmailAsync(normalized);

        if (user is null)
        {
            // Se gasta el tiempo igual, contra un hash señuelo: responder
            // rápido cuando el correo no existe delata qué cuentas hay.
            decoy.Spend(password);
            throttle.RegisterFailure(email, address);
            log.LogInformation("Credenciales incorrectas para {Email} desde {Address}.", normalized, address);

            return new LoginResult(LoginOutcome.InvalidCredentials);
        }

        if (await users.IsLockedOutAsync(user))
        {
            log.LogWarning("Cuenta bloqueada por intentos: {Email}.", normalized);
            return new LoginResult(LoginOutcome.Throttled, RemainingLockout(user));
        }

        if (!await users.CheckPasswordAsync(user, password))
        {
            // Identity cuenta el fallo y bloquea la cuenta al llegar al tope.
            await users.AccessFailedAsync(user);
            throttle.RegisterFailure(email, address);

            log.LogInformation("Credenciales incorrectas para {Email} desde {Address}.", normalized, address);

            // Si este intento fue el que colmó el vaso, el mensaje honesto es
            // el del freno y no el de credenciales.
            return await users.IsLockedOutAsync(user)
                ? new LoginResult(LoginOutcome.Throttled, RemainingLockout(user))
                : new LoginResult(LoginOutcome.InvalidCredentials);
        }

        if (user.AccessFailedCount > 0)
        {
            await users.ResetAccessFailedCountAsync(user);
        }

        throttle.RegisterSuccess(email);

        if (!user.IsActive)
        {
            // No cuenta como fallo de ningún freno: la contraseña era
            // correcta, y castigar a quien acierta no frena ningún ataque.
            log.LogInformation("Usuario desactivado intentó entrar: {Email}.", normalized);
            return new LoginResult(LoginOutcome.Inactive);
        }

        var properties = new AuthenticationProperties
        {
            // "Mantener sesión iniciada" decide si la cookie sobrevive al
            // cierre del navegador. Sin marcarlo es de sesión, que es lo que
            // conviene en el equipo compartido de recepción.
            IsPersistent = staySignedIn,
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc = staySignedIn ? DateTimeOffset.UtcNow.Add(PersistentLifetime) : null,
            AllowRefresh = true
        };

        // Los claims no se construyen aquí: los pone AuraStayClaimsFactory,
        // que es también la que usa el validador del sello al regenerar la
        // cookie. Montarlos a mano en este punto haría que la primera
        // revalidación los borrase.
        await signIn.SignInAsync(user, properties);

        user.LastLoginAtUtc = DateTime.UtcNow;
        await users.UpdateAsync(user);

        log.LogInformation("Sesión iniciada: {Email} ({Role}), persistente={Persistent}.",
            user.Email, user.Role, staySignedIn);

        return new LoginResult(LoginOutcome.Success);
    }

    private static TimeSpan RemainingLockout(User user)
    {
        var left = (user.LockoutEnd ?? DateTimeOffset.UtcNow) - DateTimeOffset.UtcNow;

        return left > TimeSpan.Zero ? left : TimeSpan.Zero;
    }

    public async Task SignOutAsync(HttpContext http)
    {
        var who = http.User.FindFirst(ClaimTypes.Email)?.Value;

        // El de Identity y no `http.SignOutAsync`: borra también las cookies
        // auxiliares de acceso externo y de segundo factor, que es lo que
        // hace falta el día que alguna de las dos se use.
        await signIn.SignOutAsync();

        log.LogInformation("Sesión cerrada: {Email}.", who ?? "(anónimo)");
    }

    /// <summary>
    /// Arranca la recuperación de contraseña.
    /// </summary>
    /// <remarks>
    /// <b>Siempre responde lo mismo</b>, exista el correo o no: lo contrario
    /// sería el mismo oráculo de enumeración que el formulario de acceso evita
    /// con tanto cuidado.
    ///
    /// Todavía <b>no envía nada</b>: no hay módulo de notificaciones, así que
    /// no hay por dónde mandar el correo. Queda registrado en el log y nada
    /// más. Es deliberado y no un olvido: fingir el envío dejaría al personal
    /// esperando un mensaje que no existe. Cuando exista, el token sale de
    /// <c>GeneratePasswordResetTokenAsync</c>, que ya está disponible porque
    /// los proveedores de token de Identity están registrados.
    /// </remarks>
    public async Task RequestPasswordResetAsync(string email, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var user = await users.FindByEmailAsync(normalized);

        log.LogWarning(
            "Recuperación de contraseña solicitada para {Email} (existe={Exists}). " +
            "No se envió correo: el módulo de notificaciones no está construido.",
            normalized, user is { IsActive: true });
    }

    /// <summary>
    /// Fija la contraseña de un usuario. La usa el comando
    /// <c>--set-password</c>, nunca una ruta web.
    /// </summary>
    /// <remarks>
    /// <para>
    /// No hay contraseñas por defecto en el repositorio. La semilla deja las
    /// cuentas <b>sin hash</b>, que Identity ya entiende como que no pueden
    /// entrar, y la primera contraseña real la pone quien administra la
    /// instalación desde la consola, de modo que nunca llega a estar escrita
    /// en el código.
    /// </para>
    /// <para>
    /// Va por el token de restablecimiento de Identity y no escribiendo el
    /// hash: así corre la validación de contraseña, se rota el sello de
    /// seguridad —y por tanto se cierran las sesiones abiertas de esa
    /// persona— y queda una sola ruta para cambiar una contraseña.
    /// </para>
    /// </remarks>
    public async Task<bool> SetPasswordAsync(string email, string password, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();
        var user = await users.FindByEmailAsync(normalized);

        if (user is null)
        {
            log.LogError("No existe ningún usuario con el correo {Email}.", normalized);
            return false;
        }

        var token = await users.GeneratePasswordResetTokenAsync(user);
        var result = await users.ResetPasswordAsync(user, token, password);

        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                log.LogError("Contraseña rechazada ({Code}): {Description}", error.Code, error.Description);
            }

            return false;
        }

        log.LogWarning("Contraseña actualizada para {Email}.", normalized);
        return true;
    }

    /// <summary>
    /// Valida el correo con la misma lista blanca que el resto de la
    /// aplicación, antes de tocar la base.
    /// </summary>
    /// <remarks>
    /// Rechaza en vez de sanear, igual que <c>EmailField</c>: si el valor
    /// recibido no coincide con su versión limpia, es que traía algo que no
    /// debería, y arreglarlo en silencio aquí intentaría autenticar un correo
    /// distinto del que la persona escribió.
    /// </remarks>
    private static readonly EmailAttribute EmailRule = new();

    public static bool LooksLikeEmail(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Length <= InputSanitizer.EmailMaxLength
        && EmailRule.IsValid(value);
}
