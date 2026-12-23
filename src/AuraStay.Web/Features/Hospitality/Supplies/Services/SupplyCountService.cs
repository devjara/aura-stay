using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Supplies.Models;

namespace AuraStay.Web.Features.Hospitality.Supplies.Services;

/// <summary>
/// Conteos físicos para la pantalla de Insumos: sesión, propiedad y permisos.
/// </summary>
public sealed class SupplyCountService(SupplyCountStore store, ITenantContext tenant, SessionUser session,
    PrincipalAccessor principal, AccessGrantCache grants, SupplyAlertService alerts)
{
    /// <summary>Quien está en la sesión, como lo enseña el diálogo de conteo.</summary>
    public SupplyCountStaff SessionStaff =>
        new(session.Id?.ToString() ?? "", string.IsNullOrWhiteSpace(session.FullName) ? "Usuario actual" : session.FullName);

    public Task<IReadOnlyList<SupplyCountHistoryRow>> GetCountHistoryAsync(CancellationToken ct = default) =>
        store.GetHistoryAsync(PropertyId, ct);

    public Task<IReadOnlyList<SupplyCountStaff>> GetStaffAsync(CancellationToken ct = default) =>
        store.GetStaffAsync(PropertyId, ct);

    public async Task<SupplyCountHistoryRow> ApplyCountAsync(SupplyCountDraft draft, CancellationToken ct = default)
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Supplies, AccessLevel.Edit))
            throw new InvalidOperationException("Tu perfil permite ver el almacén, pero no registrar cambios.");

        var count = await store.ApplyAsync(PropertyId, draft, SessionStaff, ct);
        await alerts.CheckAsync([.. count.Adjusted.Select(l => (l.ItemId, l.SystemStock))], ct);
        return count;
    }

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa.");
}
