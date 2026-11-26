using System.Security.Claims;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Validation;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;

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
/// Autenticación del panel con cookie <c>HttpOnly</c>.
/// </summary>
/// <remarks>
/// <b>Cookie y no JWT en el navegador.</b> En Blazor Server el estado vive en
/// el circuito del servidor; un token accesible desde JavaScript quedaría
/// expuesto a cualquier XSS, y dentro del circuito SignalR no hay respuesta
/// HTTP donde escribir cabeceras, así que no habría forma de rotarlo de modo
/// seguro. Los JWT y <c>auth.RefreshTokens</c> son para las Minimal APIs
/// públicas de las cuatro pieles, que no tienen circuito.
/// </remarks>
public sealed class AuthService(
    AppDbContext db,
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

        // El freno va primero: así un ataque no llega ni a la base de datos ni
        // a gastar 600.000 iteraciones de PBKDF2 por intento.
        var verdict = throttle.Check(email, address);

        if (verdict.Blocked)
        {
            log.LogWarning("Inicio de sesión frenado para {Email} desde {Address}.", email, address);
            return new LoginResult(LoginOutcome.Throttled, verdict.RetryAfter);
        }

        var normalized = email.Trim().ToLowerInvariant();

        var user = await db.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email == normalized, ct);

        // Se verifica siempre, incluso sin usuario, contra un hash señuelo:
        // responder rápido cuando el correo no existe delata qué cuentas hay.
        var hash = user?.PasswordHash ?? PasswordHasher.DecoyHash;
        var valid = PasswordHasher.Verify(hash, password);

        if (user is null || !valid)
        {
            throttle.RegisterFailure(email, address);
            log.LogInformation("Credenciales incorrectas para {Email} desde {Address}.", normalized, address);

            return new LoginResult(LoginOutcome.InvalidCredentials);
        }

        if (!user.IsActive)
        {
            // No cuenta como fallo del freno: la contraseña era correcta, y
            // castigar a quien acierta no frena ningún ataque.
            log.LogInformation("Usuario desactivado intentó entrar: {Email}.", normalized);
            return new LoginResult(LoginOutcome.Inactive);
        }

        throttle.RegisterSuccess(email);

        var claims = new List<Claim>(5)
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.Role.ToString())
        };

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
            claims.Add(new Claim(AuthClaims.PropertyId, propertyId.ToString()));
        }

        var identity = new ClaimsIdentity(
            claims, CookieAuthenticationDefaults.AuthenticationScheme);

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

        await http.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
            new ClaimsPrincipal(identity), properties);

        // La marca de último acceso se escribe aparte del AsNoTracking de
        // arriba: la consulta de login no debe arrastrar una entidad
        // rastreada solo para esto.
        await db.Users
            .Where(u => u.Id == user.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.LastLoginAtUtc, DateTime.UtcNow), ct);

        log.LogInformation("Sesión iniciada: {Email} ({Role}), persistente={Persistent}.",
            user.Email, user.Role, staySignedIn);

        return new LoginResult(LoginOutcome.Success);
    }

    public async Task SignOutAsync(HttpContext http)
    {
        var who = http.User.FindFirst(ClaimTypes.Email)?.Value;

        await http.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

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
    /// esperando un mensaje que no existe.
    /// </remarks>
    public async Task RequestPasswordResetAsync(string email, CancellationToken ct = default)
    {
        var normalized = email.Trim().ToLowerInvariant();

        var exists = await db.Users.AnyAsync(u => u.Email == normalized && u.IsActive, ct);

        log.LogWarning(
            "Recuperación de contraseña solicitada para {Email} (existe={Exists}). " +
            "No se envió correo: el módulo de notificaciones no está construido.",
            normalized, exists);
    }

    /// <summary>
    /// Fija la contraseña de un usuario. La usa el comando
    /// <c>--set-password</c>, nunca una ruta web.
    /// </summary>
    /// <remarks>
    /// No hay contraseñas por defecto en el repositorio. La semilla deja un
    /// centinela que no verifica nunca, y la primera contraseña real la pone
    /// quien administra la instalación desde la consola, de modo que nunca
    /// llega a estar escrita en el código.
    /// </remarks>
    public async Task<bool> SetPasswordAsync(string email, string password, CancellationToken ct = default)
    {
        if (!PasswordHasher.IsAcceptable(password, out var problem))
        {
            log.LogError("Contraseña rechazada: {Problem}", problem);
            return false;
        }

        var normalized = email.Trim().ToLowerInvariant();

        var changed = await db.Users
            .Where(u => u.Email == normalized)
            .ExecuteUpdateAsync(set => set.SetProperty(u => u.PasswordHash, PasswordHasher.Hash(password)), ct);

        if (changed == 0)
        {
            log.LogError("No existe ningún usuario con el correo {Email}.", normalized);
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
