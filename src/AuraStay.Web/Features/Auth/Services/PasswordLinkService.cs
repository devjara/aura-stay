using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Auth.Services;

/// <summary>En qué acabó fijar la contraseña desde un enlace.</summary>
public sealed record PasswordLinkResult(bool Ok, string? Problem);

/// <summary>
/// Los enlaces de un solo uso para fijar la contraseña: el de la invitación al
/// personal y el de «olvidé mi contraseña». Usan los tokens de Identity, que
/// caducan y dejan de servir en cuanto la contraseña cambia.
/// </summary>
public sealed class PasswordLinkService(
    AppDbContext db,
    UserManager<E.User> users,
    EmailOutbox outbox,
    TimeProvider time,
    ILogger<PasswordLinkService> log)
{
    public const string PagePath = "/account/set-password";

    /// <summary>Lo mínimo entre dos correos de recuperación a la misma cuenta.</summary>
    public static readonly TimeSpan ResetCooldown = TimeSpan.FromMinutes(2);

    /// <summary>
    /// Le manda el enlace de recuperación si la cuenta existe y está activa.
    /// No dice nada en ningún caso, para no delatar qué correos existen.
    /// </summary>
    public async Task SendResetAsync(string email, CancellationToken ct = default)
    {
        var user = await users.FindByEmailAsync(email.Trim().ToLowerInvariant());
        if (user is not { IsActive: true })
        {
            log.LogInformation("Recuperación pedida para un correo sin cuenta activa.");
            return;
        }

        var since = time.GetUtcNow().UtcDateTime - ResetCooldown;
        if (await db.EmailMessages.IgnoreQueryFilters().AnyAsync(m =>
                m.Kind == EmailTemplates.PasswordResetKind && m.RelatedEntityId == user.Id && m.CreatedAtUtc >= since, ct))
        {
            log.LogInformation("Recuperación repetida para {UserId} en menos de {Minutes} min: no se manda otro correo.", user.Id, ResetCooldown.TotalMinutes);
            return;
        }

        var propertyId = await PropertyOfAsync(user, ct);
        var link = propertyId is null ? null : outbox.Link(await PathAsync(user));
        if (propertyId is null || link is null)
        {
            log.LogError("No se pudo mandar la recuperación a {UserId}: falta la propiedad o Email:PublicBaseUrl.", user.Id);
            return;
        }

        var brand = await outbox.BrandAsync(propertyId.Value, ct);
        await outbox.EnqueueAsync(propertyId.Value, EmailTemplates.PasswordResetKind, user.Email!, user.FullName,
            EmailTemplates.PasswordReset(brand, user.FullName, link), user.Id, ct: ct);
    }

    /// <summary>
    /// La invitación de alguien recién dado de alta. Devuelve <c>false</c> si
    /// no se pudo encolar porque falta la URL pública del panel.
    /// </summary>
    public async Task<bool> SendInvitationAsync(E.User user, string roleName, CancellationToken ct = default)
    {
        var propertyId = await PropertyOfAsync(user, ct);
        var link = propertyId is null ? null : outbox.Link(await PathAsync(user));
        if (propertyId is null || link is null)
        {
            log.LogError("No se pudo invitar por correo a {UserId}: falta la propiedad o Email:PublicBaseUrl.", user.Id);
            return false;
        }

        var brand = await outbox.BrandAsync(propertyId.Value, ct);
        await outbox.EnqueueAsync(propertyId.Value, EmailTemplates.StaffInvitationKind, user.Email!, user.FullName,
            EmailTemplates.StaffInvitation(brand, user.FullName, roleName, link), user.Id, ct: ct);
        return true;
    }

    /// <summary>Fija la contraseña con el token del enlace. Un enlace usado o caducado ya no sirve.</summary>
    public async Task<PasswordLinkResult> CompleteAsync(Guid userId, string? token, string? password, CancellationToken ct = default)
    {
        const string Expired = "El enlace ya se usó o caducó. Pide uno nuevo desde «¿Olvidaste tu contraseña?».";

        if (string.IsNullOrWhiteSpace(token) || string.IsNullOrEmpty(password))
            return new(false, Expired);

        var user = await users.FindByIdAsync(userId.ToString());
        if (user is not { IsActive: true })
            return new(false, Expired);

        var result = await users.ResetPasswordAsync(user, token, password);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(e => e.Code == nameof(IdentityErrorDescriber.InvalidToken)))
                return new(false, Expired);

            return new(false, string.Join(" ", result.Errors.Select(e => e.Description)));
        }

        log.LogWarning("Contraseña fijada desde un enlace de correo para {UserId}.", user.Id);
        return new(true, null);
    }

    private async Task<string> PathAsync(E.User user)
    {
        var token = await users.GeneratePasswordResetTokenAsync(user);
        return $"{PagePath}?uid={user.Id}&token={Uri.EscapeDataString(token)}";
    }

    private async Task<Guid?> PropertyOfAsync(E.User user, CancellationToken ct) =>
        user.PropertyId ?? await BrandingCache.SingleActivePropertyAsync(db, ct);
}
