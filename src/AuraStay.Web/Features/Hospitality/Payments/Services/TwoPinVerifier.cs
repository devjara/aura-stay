using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>
/// Comprueba la autorización con dos PIN contra la base y lleva la cuenta de los fallos: al quinto seguido, el PIN se bloquea hasta que alguien lo desbloquee.
/// </summary>
public sealed class TwoPinVerifier(IDbContextFactory<AppDbContext> dbFactory, AccessGrantCache grants, IPasswordHasher<E.User> pins,
    TimeProvider clock, ILogger<TwoPinVerifier> log)
{
    /// <summary>
    /// Quienes pueden autorizar a <paramref name="requesterId"/>: activos de la propiedad, con PIN sin bloquear y con el permiso crítico de Pagos.
    /// </summary>
    public async Task<IReadOnlyList<CashApprover>> ApproversAsync(Guid propertyId, Guid requesterId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId && u.IsActive && u.PinHash != null && u.PinLockedAtUtc == null
                && u.Id != requesterId)
            .OrderBy(u => u.FullName)
            .Select(u => new CashApprover(u.Id, u.FullName))
            .ToListAsync(ct);

        var able = new List<CashApprover>();

        foreach (var person in people)
        {
            if ((await grants.ForUserAsync(person.Id)).Allows(ModuleAccess.Payments, AccessLevel.Critical))
                able.Add(person);
        }

        return able;
    }

    /// <summary>
    /// Por qué no vale la autorización; <c>null</c> si quien pide y quien autoriza son quienes dicen ser. Cada PIN equivocado cuenta para su dueño; un acierto pone su cuenta en cero.
    /// </summary>
    public async Task<string?> FailureAsync(Guid propertyId, Guid requesterId, string? requesterPin, Guid? approverId,
        string? approverPin, string action, CancellationToken ct = default)
    {
        var approverGrants = approverId is { } id && id != Guid.Empty ? await grants.ForUserAsync(id) : null;
        return await CheckAsync(propertyId, requesterId, requesterPin, approverId, approverGrants, approverPin, action, ct);
    }

    /// <summary>
    /// Como <see cref="FailureAsync"/>, con los permisos de quien autoriza ya leídos.
    /// </summary>
    public async Task<string?> CheckAsync(Guid propertyId, Guid requesterId, string? requesterPin, Guid? approverId,
        UserGrants? approverGrants, string? approverPin, string action, CancellationToken ct = default)
    {
        if (TwoPinApproval.Denied(requesterId, approverId, approverGrants) is { } denied)
            return denied;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var people = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId && u.IsActive && (u.Id == requesterId || u.Id == approverId))
            .ToListAsync(ct);

        var requester = people.FirstOrDefault(u => u.Id == requesterId);
        var approver = people.FirstOrDefault(u => u.Id == approverId);

        if (approver?.PinHash is null)
            return TwoPinApproval.ApproverCannotMessage;
        if (requester?.PinHash is null)
            return TwoPinApproval.NoOwnPinMessage;
        if (requester.PinLockedAtUtc is not null)
            return TwoPinApproval.OwnLockedMessage;
        if (approver.PinLockedAtUtc is not null)
            return TwoPinApproval.ApproverLockedMessage;

        if (!Matches(requester, requesterPin))
            return await FailAsync(db, requester, TwoPinApproval.WrongOwnPinMessage, own: true, action, ct);

        await ResetAsync(db, requester, ct);

        if (!Matches(approver, approverPin))
            return await FailAsync(db, approver, TwoPinApproval.WrongApproverPinMessage, own: false, action, ct);

        await ResetAsync(db, approver, ct);
        return null;
    }

    private bool Matches(E.User user, string? pin) =>
        user.PinHash is { } hash
        && !string.IsNullOrWhiteSpace(pin)
        && pins.VerifyHashedPassword(user, hash, pin.Trim()) != PasswordVerificationResult.Failed;

    private async Task<string> FailAsync(AppDbContext db, E.User user, string message, bool own, string action, CancellationToken ct)
    {
        var now = clock.GetUtcNow().UtcDateTime;

        await db.Users.IgnoreQueryFilters()
            .Where(u => u.Id == user.Id)
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.FailedPinAttempts, u => u.FailedPinAttempts + 1)
                .SetProperty(u => u.PinLockedAtUtc,
                    u => u.FailedPinAttempts + 1 >= TwoPinApproval.MaxFailures && u.PinLockedAtUtc == null ? now : u.PinLockedAtUtc), ct);

        var failures = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Id == user.Id)
            .Select(u => u.FailedPinAttempts)
            .SingleAsync(ct);

        log.LogWarning("PIN equivocado al {Action}: usuario {UserId}, {Failures} fallos seguidos.", action, user.Id, failures);

        if (TwoPinApproval.Locks(failures))
            log.LogWarning("PIN del usuario {UserId} bloqueado tras {Failures} fallos seguidos.", user.Id, failures);

        return TwoPinApproval.AfterFailure(message, failures, own);
    }

    private static async Task ResetAsync(AppDbContext db, E.User user, CancellationToken ct)
    {
        if (user.FailedPinAttempts == 0)
            return;

        await db.Users.IgnoreQueryFilters()
            .Where(u => u.Id == user.Id && u.PinLockedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(u => u.FailedPinAttempts, 0), ct);
    }
}
