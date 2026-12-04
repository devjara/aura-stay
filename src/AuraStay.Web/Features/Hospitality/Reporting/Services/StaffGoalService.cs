using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Reporting.Models;

namespace AuraStay.Web.Features.Hospitality.Reporting.Services;

/// <summary>Lo que la sesión puede hacer en Metas del personal.</summary>
/// <param name="CanManage">Asignar, editar y registrar avances (KPI y Reportes · editar).</param>
/// <param name="IsOwner">Admin o SuperAdmin: notas privadas, áreas y sus propias metas.</param>
public sealed record StaffGoalAccess(Guid? UserId, bool CanManage, bool IsOwner)
{
    /// <summary>Si puede tocar las metas de esa persona: nadie se califica a sí mismo salvo Admin o Dueño.</summary>
    public bool CanManageMember(Guid memberId) => CanManage && (IsOwner || memberId != UserId);
}

/// <summary>
/// Metas del personal para KPI y Reportes: sesión, propiedad y permisos.
/// </summary>
/// <remarks>
/// <para><b>Todo se comprueba aquí, en el servidor</b>; la pantalla solo esconde botones.</para>
/// <list type="bullet">
/// <item>Ver: <c>KPI y Reportes · ver</c>.</item>
/// <item>Asignar, editar, aplicar plantillas y registrar avance:
/// <c>KPI y Reportes · editar</c>. Nadie toca sus propias metas salvo Admin o
/// SuperAdmin: las metas vienen de arriba.</item>
/// <item>Notas privadas y área del puesto: solo Admin o SuperAdmin.</item>
/// </list>
/// </remarks>
public sealed class StaffGoalService(StaffGoalStore store, ITenantContext tenant, SessionUser session,
    PrincipalAccessor principal, AccessGrantCache grants)
{
    public async Task<StaffGoalAccess> AccessAsync()
    {
        var user = principal.Current;
        var canManage = user is not null && (await grants.ForAsync(user)).Allows(ModuleAccess.Reports, AccessLevel.Edit);
        return new StaffGoalAccess(session.Id, canManage, IsOwner(user));
    }

    public async Task<IReadOnlyList<TeamMember>> MembersAsync(CancellationToken ct = default)
    {
        await RequireViewAsync();
        return await store.MembersAsync(PropertyId, ct);
    }

    public async Task<IReadOnlyList<StaffGoal>> GoalsAsync(DateOnly month, CancellationToken ct = default)
    {
        await RequireViewAsync();
        return await store.GoalsAsync(PropertyId, month, ct);
    }

    public async Task<StaffGoal> SaveAsync(StaffGoal goal, CancellationToken ct = default) =>
        await store.SaveAsync(PropertyId, goal, await ManagerAsync(), ct);

    public async Task<int> ApplyTemplateAsync(TeamArea area, DateOnly month, CancellationToken ct = default) =>
        await store.ApplyTemplateAsync(PropertyId, area, month, await ManagerAsync(), ct);

    public async Task<string> NoteAsync(Guid memberId, DateOnly month, CancellationToken ct = default)
    {
        RequireOwner();
        return await store.NoteAsync(PropertyId, memberId, month, ct);
    }

    public async Task SaveNoteAsync(Guid memberId, DateOnly month, string body, CancellationToken ct = default)
    {
        var actor = RequireOwner();
        await store.SaveNoteAsync(PropertyId, memberId, month, body, actor, ct);
    }

    public async Task SetAreaAsync(Guid memberId, TeamArea area, CancellationToken ct = default)
    {
        var actor = RequireOwner();
        await store.SetAreaAsync(PropertyId, memberId, area, actor, ct);
    }

    // ──────────────────────────────── interno ────────────────────────────────

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa.");

    private async Task RequireViewAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Reports, AccessLevel.View))
            throw new InvalidOperationException("Tu perfil no permite ver las metas del personal.");
    }

    private async Task<StaffGoalActor> ManagerAsync()
    {
        if (principal.Current is not { } user || !(await grants.ForAsync(user)).Allows(ModuleAccess.Reports, AccessLevel.Edit))
            throw new InvalidOperationException("Tu perfil permite ver las metas, pero no asignarlas ni registrar avances.");
        return Actor(user);
    }

    private StaffGoalActor RequireOwner()
    {
        if (principal.Current is not { } user || !IsOwner(user))
            throw new InvalidOperationException("Solo Administración o el Dueño pueden hacer esto.");
        return Actor(user);
    }

    private StaffGoalActor Actor(ClaimsPrincipal user) => new(
        session.Id ?? throw new InvalidOperationException("La sesión no tiene usuario."),
        string.IsNullOrWhiteSpace(session.FullName) ? "Usuario" : session.FullName!,
        user.FindFirstValue(ClaimTypes.Role) ?? "",
        IsOwner(user));

    // Se busca la claim a mano, como en SessionTenantContext, en vez de IsInRole.
    private static bool IsOwner(ClaimsPrincipal? user) =>
        user?.FindAll(ClaimTypes.Role).Any(c => c.Value is nameof(UserRole.Admin) or nameof(UserRole.SuperAdmin)) == true;
}
