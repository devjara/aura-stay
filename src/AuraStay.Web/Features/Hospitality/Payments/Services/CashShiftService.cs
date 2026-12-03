using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Payments.Models;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>
/// Turnos y cortes de caja para la pantalla de Pagos: sesión, propiedad y permisos.
/// </summary>
/// <remarks>
/// <para>
/// <b>Lo que la pantalla tiene que cambiar para conectarse</b>, frente a
/// <c>CashShiftMockService</c>:
/// </para>
/// <list type="bullet">
/// <item><c>GetSnapshotAsync()</c> ya no recibe la tarjeta de sesión: la
/// construye el servidor (<see cref="SessionStaff"/>).</item>
/// <item><c>Active</c> puede venir <c>null</c>: no hay turno abierto y la
/// pantalla tiene que ofrecer <see cref="OpenAsync"/>, con el fondo de
/// <see cref="SuggestedOpeningFloatAsync"/>.</item>
/// <item>Las salidas de efectivo se registran con
/// <see cref="RegisterOutflowAsync"/>; antes eran de muestra.</item>
/// <item><c>Staff</c> es el personal activo de la propiedad. Los ids son
/// <c>Guid</c> en texto, no «ana» o «carlos».</item>
/// </list>
/// <para>
/// Ver: <c>Pagos y cortes</c>. Abrir, registrar salidas y cortar:
/// <c>Pagos y cortes · editar</c>, el mismo permiso que cobrar.
/// </para>
/// </remarks>
public sealed class CashShiftService(CashShiftStore store, ITenantContext tenant, SessionUser session,
    PrincipalAccessor principal, AccessGrantCache grants)
{
    /// <summary>Quien está en la sesión, como lo enseña la pantalla de caja.</summary>
    public CashStaffCard SessionStaff =>
        new(session.Id?.ToString() ?? "", string.IsNullOrWhiteSpace(session.FullName) ? "Usuario actual" : session.FullName);

    public async Task<CashShiftSnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, "Tu perfil no permite ver los cortes de caja.");
        return await store.GetSnapshotAsync(PropertyId, ct);
    }

    public async Task<decimal> SuggestedOpeningFloatAsync(CancellationToken ct = default)
    {
        await RequireAsync(AccessLevel.View, "Tu perfil no permite ver los cortes de caja.");
        return await store.SuggestedOpeningFloatAsync(PropertyId, ct);
    }

    /// <param name="command">Generado por la pantalla al abrir el diálogo; un reintento no abre dos turnos.</param>
    public async Task<CashShiftRow> OpenAsync(Guid command, decimal openingFloat, CancellationToken ct = default)
    {
        await RequireEditAsync();
        return await store.OpenAsync(PropertyId, command, openingFloat, SessionStaff, ct);
    }

    /// <param name="command">Generado por la pantalla al abrir el formulario.</param>
    public async Task<CashOutflowRow> RegisterOutflowAsync(Guid shiftId, Guid command, string concept, decimal amount,
        CancellationToken ct = default)
    {
        await RequireEditAsync();
        return await store.RegisterOutflowAsync(PropertyId, shiftId, command, concept, amount, SessionStaff, ct);
    }

    public async Task<CashCutDraft> CreateDraftAsync(CashCutKind kind, CancellationToken ct = default)
    {
        await RequireEditAsync();
        return await store.CreateDraftAsync(PropertyId, kind, session.Id ?? Guid.Empty, ct);
    }

    public async Task<CashCutRow> SaveAsync(CashCutDraft draft, CancellationToken ct = default)
    {
        await RequireEditAsync();
        return await store.SaveCutAsync(PropertyId, draft, SessionStaff, ct);
    }

    // ──────────────────────────────── interno ────────────────────────────────

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa.");

    private Task RequireEditAsync() =>
        RequireAsync(AccessLevel.Edit, "Tu perfil permite ver los cortes, pero no registrar movimientos de caja.");

    private async Task RequireAsync(AccessLevel level, string message)
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Payments, level))
            throw new InvalidOperationException(message);
    }
}
