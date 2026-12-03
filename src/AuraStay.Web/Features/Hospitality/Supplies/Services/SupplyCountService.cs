using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Supplies.Models;

namespace AuraStay.Web.Features.Hospitality.Supplies.Services;

/// <summary>
/// Conteos físicos para la pantalla de Insumos: sesión, propiedad y permisos.
/// </summary>
/// <remarks>
/// <para>
/// <b>Lo que la pantalla cambia para conectarse</b>, frente al mock:
/// </para>
/// <list type="bullet">
/// <item><c>ApplyCountAsync(draft)</c> ya no recibe el responsable ni la
/// sesión: el responsable sale de <c>draft.CounterId</c>, buscado en
/// <see cref="GetStaffAsync"/>, y la sesión la pone el servidor.</item>
/// <item>El personal es el de la propiedad, con ids <c>Guid</c>; ya no hay
/// «sample-ana».</item>
/// <item>El historial empieza vacío: los dos ejemplos del mock no se
/// siembran.</item>
/// </list>
/// <para>
/// Mismo permiso que el resto del almacén: <c>Unidades · editar</c> para
/// aplicar.
/// </para>
/// </remarks>
public sealed class SupplyCountService(SupplyCountStore store, ITenantContext tenant, SessionUser session,
    PrincipalAccessor principal, AccessGrantCache grants)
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
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Units, AccessLevel.Edit))
            throw new InvalidOperationException("Tu perfil permite ver el almacén, pero no registrar cambios.");

        return await store.ApplyAsync(PropertyId, draft, SessionStaff, ct);
    }

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa.");
}
