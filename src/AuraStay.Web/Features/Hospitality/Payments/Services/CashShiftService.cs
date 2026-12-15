using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Payments.Models;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>
/// Turnos y cortes de caja para la pantalla de Pagos: sesión, propiedad y permisos.
/// </summary>
public sealed class CashShiftService(CashShiftStore store, ITenantContext tenant, SessionUser session,
    PrincipalAccessor principal, AccessGrantCache grants, TwoPinVerifier approvals)
{
    /// <summary>Quien está en la sesión, como lo enseña la pantalla de caja.</summary>
    public CashStaffCard SessionStaff =>
        new(session.Id?.ToString() ?? "", string.IsNullOrWhiteSpace(session.FullName) ? "Usuario actual" : session.FullName);

    /// <summary>Tu caja y tus cortes. La caja abierta llega a ciegas: lo esperado se ve al guardar el corte.</summary>
    public async Task<CashShiftSnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, "Tu perfil no permite ver los cortes de caja.");
        var snapshot = await store.GetSnapshotAsync(PropertyId, SessionId, ct);
        return snapshot with { Active = snapshot.Active?.Blind() };
    }

    public async Task<decimal> SuggestedOpeningFloatAsync(CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, "Tu perfil no permite ver los cortes de caja.");
        return await store.SuggestedOpeningFloatAsync(PropertyId, SessionId, ct);
    }

    public async Task<CashShiftRow> OpenAsync(Guid command, decimal openingFloat, CancellationToken ct = default)
    {
        await RequireEditAsync();
        return await store.OpenAsync(PropertyId, command, openingFloat, SessionStaff, ct);
    }

    /// <summary>
    /// Una salida de efectivo de tu caja. Si pasa del tope del hotel, <paramref name="approval"/> trae a quien la autoriza y los dos PIN.
    /// </summary>
    public async Task<CashOutflowRow> RegisterOutflowAsync(Guid shiftId, Guid command, string concept, decimal amount,
        CashApproval? approval = null, CancellationToken ct = default)
    {
        await RequireEditAsync();

        Guid? approvedBy = null;

        if (CashCutRules.NeedsApproval(amount, (await store.SettingsAsync(PropertyId, ct)).OutflowLimit))
        {
            if (approval is null)
                throw new InvalidOperationException(CashCutRules.OutflowApprovalMessage);

            if (await approvals.FailureAsync(PropertyId, SessionId, approval.RequesterPin, approval.ApproverId,
                    approval.ApproverPin, "autorizar una salida de efectivo", ct) is { } refused)
                throw new InvalidOperationException(refused);

            approvedBy = approval.ApproverId;
        }

        return await store.RegisterOutflowAsync(PropertyId, shiftId, command, concept, amount, SessionStaff, approvedBy, ct);
    }

    /// <summary>El tope de salida del hotel, para que la pantalla sepa cuándo pedir la autorización.</summary>
    public async Task<decimal> OutflowLimitAsync(CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, "Tu perfil no permite ver los cortes de caja.");
        return (await store.SettingsAsync(PropertyId, ct)).OutflowLimit;
    }

    /// <summary>Quienes pueden autorizarte una salida por encima del tope.</summary>
    public async Task<IReadOnlyList<CashApprover>> ApproversAsync(CancellationToken ct = default)
    {
        await RequireEditAsync();
        return await approvals.ApproversAsync(PropertyId, SessionId, ct);
    }

    public async Task<CashCutDraft> CreateDraftAsync(CashCutKind kind, CancellationToken ct = default)
    {
        await RequireEditAsync();
        return await store.CreateDraftAsync(PropertyId, kind, SessionId, ct);
    }

    public async Task<CashCutRow> SaveAsync(CashCutDraft draft, CancellationToken ct = default)
    {
        await RequireEditAsync();
        return await store.SaveCutAsync(PropertyId, draft, SessionStaff, ct);
    }

    /// <summary>El motivo de una diferencia, que quien contó deja después de ver su resultado.</summary>
    public async Task ExplainAsync(Guid cutId, string note, CancellationToken ct = default)
    {
        await RequireEditAsync();
        await store.ExplainAsync(PropertyId, cutId, note, SessionStaff, ct);
    }

    /// <summary>Las cajitas de todos en un día. Es de gerencia: pide el permiso crítico de Pagos.</summary>
    public async Task<CashBoxDay> DayAsync(DateOnly day, CancellationToken ct = default)
    {
        await RequireCriticalAsync();
        return await store.DayAsync(PropertyId, day, ct);
    }

    public async Task ReviewAsync(Guid cutId, string note, CancellationToken ct = default)
    {
        await RequireCriticalAsync();
        await store.ReviewAsync(PropertyId, cutId, note, SessionStaff, ct);
    }

    public async Task<CashRules> GetRulesAsync(CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, "Tu perfil no permite ver los cortes de caja.");
        var row = await store.SettingsAsync(PropertyId, ct);
        return new CashRules(row.DiscrepancyLimit, row.OutflowLimit, row.DefaultFloat);
    }

    public async Task<CashRules> SaveRulesAsync(CashRules rules, CancellationToken ct = default)
    {
        await RequireCriticalAsync();
        return await store.SaveRulesAsync(PropertyId, rules, ct);
    }

    private Task RequireCriticalAsync() =>
        RequireAsync(AccessLevel.Critical, "Las cajas de todos y sus reglas son de quien tiene el permiso crítico de Pagos.");

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa.");

    private Guid SessionId => session.Id ?? throw new InvalidOperationException("No hay un usuario de sesión para su caja.");

    private Task RequireEditAsync() =>
        RequireAsync(AccessLevel.Edit, "Tu perfil permite ver los cortes, pero no registrar movimientos de caja.");

    private async Task RequireAsync(AccessLevel level, string message)
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Payments, level))
            throw new InvalidOperationException(message);
    }
}
