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
    Inactive,

    /// <summary>Demasiados intentos: freno activo.</summary>
    Throttled
}

public readonly record struct LoginResult(LoginOutcome Outcome, TimeSpan RetryAfter = default)
{
    public bool Succeeded => Outcome == LoginOutcome.Success;
}

/// <summary>
/// Autenticación del panel: ASP.NET Core Identity con cookie <c>HttpOnly</c>.
/// </summary>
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
            await users.AccessFailedAsync(user);
            throttle.RegisterFailure(email, address);

            log.LogInformation("Credenciales incorrectas para {Email} desde {Address}.", normalized, address);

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
            log.LogInformation("Usuario desactivado intentó entrar: {Email}.", normalized);
            return new LoginResult(LoginOutcome.Inactive);
        }

        var properties = new AuthenticationProperties
        {
            IsPersistent = staySignedIn,
            IssuedUtc = DateTimeOffset.UtcNow,
            ExpiresUtc = staySignedIn ? DateTimeOffset.UtcNow.Add(PersistentLifetime) : null,
            AllowRefresh = true
        };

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

        await signIn.SignOutAsync();

        log.LogInformation("Sesión cerrada: {Email}.", who ?? "(anónimo)");
    }

    /// <summary>
    /// Arranca la recuperación de contraseña.
    /// </summary>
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
    private static readonly EmailAttribute EmailRule = new();

    public static bool LooksLikeEmail(string? value) =>
        !string.IsNullOrWhiteSpace(value)
        && value.Length <= InputSanitizer.EmailMaxLength
        && EmailRule.IsValid(value);
}
