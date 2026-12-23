using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;
using AuraStay.Web.Features.Admin.Roles.Services;
using Xunit;

namespace AuraStay.Tests.Admin;

public sealed class StaffAccessTests
{
    [Fact]
    public async Task Seed_has_eight_members_six_roles_and_required_statuses()
    {
        var store = new StaffAccessMockService();
        var kpis = await store.GetKpisAsync();
        Assert.Equal(6, kpis.ActiveMembers);
        Assert.Equal(8, kpis.TotalMembers);
        Assert.Equal(6, kpis.Roles);
        Assert.Equal(1, kpis.PendingInvitations);
        var members = await store.GetMembersAsync();
        Assert.Single(members, x => x.Status == "suspended");
        Assert.Single(members, x => x.IsCurrent && x.IsOwner);
        Assert.All(await store.GetRolesAsync(), role => Assert.Equal(ModuleAccess.Keys.Count, role.Permissions.Count));
    }

    [Fact]
    public async Task Principal_account_and_system_role_cannot_be_removed_or_demoted()
    {
        var store = new StaffAccessMockService();
        var owner = (await store.GetMembersAsync()).Single(x => x.IsOwner);
        var roles = await store.GetRolesAsync();
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SetAccessAsync(owner.Id, false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.DeleteMemberAsync(owner.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveMemberAsync(new(owner with { RoleId = roles[1].Id }, false)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SavePermissionsAsync(roles[0].Id, roles[0].Permissions));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.DeleteRoleAsync(roles[0].Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveRoleAsync(new(roles[0].Copy(), null)));
        Assert.True(owner.Active);
    }

    [Fact]
    public async Task Invitation_records_pending_state_without_creating_active_session()
    {
        var store = new StaffAccessMockService();
        var role = (await store.GetRolesAsync())[1];
        var count = (await store.GetAuditAsync()).Count;
        var invite = new StaffMemberRow { Name = "Lucía Pérez", Email = "LUCIA@aurastay.example", RoleId = role.Id, Pin = "0421", IsOwner = true, IsCurrent = true };
        await store.SaveMemberAsync(new(invite, true));
        var saved = (await store.GetMembersAsync()).Single(x => x.Id == invite.Id);
        Assert.Equal("lucia@aurastay.example", saved.Email);
        Assert.True(saved.InvitationPending);
        Assert.False(saved.Active);
        Assert.False(saved.IsOwner);
        Assert.False(saved.IsCurrent);
        Assert.False(saved.HasActiveSession);
        Assert.Null(saved.LastAccessAtUtc);
        Assert.NotNull(saved.InvitationSentAtUtc);
        Assert.Equal(2, (await store.GetKpisAsync()).PendingInvitations);
        Assert.Equal(count + 1, (await store.GetAuditAsync()).Count);
        Assert.DoesNotContain("0421", (await store.GetAuditAsync()).First().Action);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveMemberAsync(new(new() { Name = "Otra Persona", Email = saved.Email.ToUpperInvariant(), RoleId = role.Id }, true)));
    }

    [Theory]
    [InlineData("correo-invalido", "")]
    [InlineData("persona@aurastay.example", "123")]
    [InlineData("persona@aurastay.example", "12ab")]
    public async Task Invalid_member_email_or_pin_is_rejected(string email, string pin)
    {
        var store = new StaffAccessMockService();
        var role = (await store.GetRolesAsync())[1];
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveMemberAsync(new(new() { Name = "Nueva Persona", Email = email, Pin = pin, RoleId = role.Id }, true)));
        Assert.Equal(8, (await store.GetMembersAsync()).Count);
    }

    [Fact]
    public async Task Suspension_revokes_simulated_session_and_always_writes_audit()
    {
        var store = new StaffAccessMockService();
        var member = (await store.GetMembersAsync()).First(x => x.Active && !x.Protected && x.HasActiveSession);
        var count = (await store.GetAuditAsync()).Count;
        await store.SetAccessAsync(member.Id, false);
        Assert.False(member.HasActiveSession);
        Assert.Equal(5, (await store.GetKpisAsync()).ActiveMembers);
        Assert.Contains("Suspendió", (await store.GetAuditAsync()).First().Action);
        await store.SetAccessAsync(member.Id, true);
        Assert.False(member.HasActiveSession);
        Assert.Equal(6, (await store.GetKpisAsync()).ActiveMembers);
        Assert.Equal(count + 2, (await store.GetAuditAsync()).Count);
    }

    [Fact]
    public async Task Permission_drafts_are_isolated_and_view_is_required_for_actions()
    {
        var store = new StaffAccessMockService();
        var role = (await store.GetRolesAsync())[1];
        var draft = role.Copy();
        var grant = draft.Permissions.Single(x => x.Module == "bookings");
        grant.Set(AccessCapability.View, false);
        Assert.False(grant.Edit);
        Assert.False(grant.Critical);
        Assert.True(role.Permissions.Single(x => x.Module == "bookings").View);
        grant.Set(AccessCapability.Critical, true);
        Assert.True(grant.View);
        await store.SavePermissionsAsync(role.Id, draft.Permissions);
        Assert.True(role.Permissions.Single(x => x.Module == "bookings").Critical);
        Assert.Contains("Modificó permisos", (await store.GetAuditAsync()).First().Action);
        var invalid = role.Copy(); invalid.Permissions[0].View = false; invalid.Permissions[0].Critical = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SavePermissionsAsync(role.Id, invalid.Permissions));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SavePermissionsAsync(role.Id, invalid.Permissions.Take(1).ToArray()));
    }

    [Fact]
    public async Task Role_creation_can_copy_admin_without_inheriting_system_protection()
    {
        var store = new StaffAccessMockService();
        var admin = (await store.GetRolesAsync())[0];
        var copy = await store.SaveRoleAsync(new(new() { Name = "Gerencia de turno", Description = "Supervisión operativa", Color = "purple" }, admin.Id));
        Assert.False(copy.Protected);
        Assert.All(copy.Permissions, grant => Assert.True(grant.View && grant.Edit && grant.Critical));
        copy.Permissions[0].Set(AccessCapability.View, false);
        Assert.True(admin.Permissions[0].View);
        var blank = await store.SaveRoleAsync(new(new() { Name = "Consulta", Description = "Perfil de consulta", Color = "secondary" }, null));
        Assert.All(blank.Permissions, grant => Assert.False(grant.View || grant.Edit || grant.Critical));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveRoleAsync(new(new() { Name = "consulta", Description = "Otro perfil", Color = "info" }, null)));
        await store.DeleteRoleAsync(blank.Id);
        Assert.DoesNotContain(await store.GetRolesAsync(), x => x.Id == blank.Id);
    }

    [Fact]
    public async Task Assigned_roles_require_reassignment_and_member_deletion_keeps_audit()
    {
        var store = new StaffAccessMockService();
        var role = (await store.GetRolesAsync()).Single(x => x.Name == "Housekeeping");
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.DeleteRoleAsync(role.Id));
        var member = (await store.GetMembersAsync()).First(x => x.RoleId == role.Id);
        var count = (await store.GetAuditAsync()).Count;
        await store.SaveMemberAsync(new(member with { Name = "Mariana López Pérez" }, false));
        Assert.Equal("Mariana López", member.Name);
        Assert.Equal("Mariana López Pérez", (await store.GetMembersAsync()).Single(x => x.Id == member.Id).Name);
        await store.DeleteMemberAsync(member.Id);
        Assert.Equal(count + 2, (await store.GetAuditAsync()).Count);
        Assert.Contains((await store.GetAuditAsync()), x => x.Action.Contains("Mariana López Pérez"));
    }

    [Fact]
    public async Task Resending_does_not_activate_invite_and_reset_requires_active_member()
    {
        var store = new StaffAccessMockService();
        var invited = (await store.GetMembersAsync()).Single(x => x.InvitationPending);
        await store.ResendInvitationAsync(invited.Id);
        Assert.True(invited.InvitationPending);
        Assert.NotNull(invited.InvitationSentAtUtc);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ResetPasswordAsync(invited.Id));
        var active = (await store.GetMembersAsync()).First(x => x.Active);
        await store.ResetPasswordAsync(active.Id);
        Assert.Contains("restablecer clave", (await store.GetAuditAsync()).First().Action);
        Assert.Matches("^[0-9]{4}$", StaffAccessMockService.GeneratePin());
    }
}
