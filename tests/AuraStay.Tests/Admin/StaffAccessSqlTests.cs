using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;
using AuraStay.Web.Features.Admin.Roles.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Admin;

/// <summary>Usuarios y roles contra SQL Server, con Identity. Cada prueba deshace lo que escribe.</summary>
[Collection(SqlCollection.Name)]
public sealed class StaffAccessSqlTests(SqlTestDatabase database)
{
    [Fact]
    public async Task The_own_account_and_the_system_role_are_protected()
    {
        using var scope = SqlTestDatabase.Rollback();
        await using var desk = new Desk(database);
        var store = desk.Store;
        var me = (await store.GetMembersAsync()).Single(x => x.IsCurrent);
        var roles = await store.GetRolesAsync();
        var admin = roles.Single(x => x.Protected);
        var other = roles.First(x => !x.Protected);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SetAccessAsync(me.Id, false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.DeleteMemberAsync(me.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveMemberAsync(new(me with { RoleId = other.Id }, false)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SavePermissionsAsync(admin.Id, admin.Permissions));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.DeleteRoleAsync(admin.Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveRoleAsync(new(admin.Copy(), null)));
        Assert.All(roles, role => Assert.Equal(ModuleAccess.Keys.Count, role.Permissions.Count));
    }

    /// <summary>Una cuenta nueva queda pendiente hasta que entra, y su PIN no llega a la bitácora.</summary>
    [Fact]
    public async Task A_new_account_is_pending_and_its_pin_stays_out_of_the_log()
    {
        using var scope = SqlTestDatabase.Rollback();
        await using var desk = new Desk(database);
        var store = desk.Store;
        var role = (await store.GetRolesAsync()).First(x => !x.Protected);
        var pending = (await store.GetKpisAsync()).PendingInvitations;

        var password = await store.SaveMemberAsync(new(Person("LUCIA@staff.test", role.Id) with { Pin = "0421" }, false));

        Assert.False(string.IsNullOrEmpty(password));
        var saved = (await store.GetMembersAsync()).Single(x => x.Email == "lucia@staff.test");
        Assert.True(saved.InvitationPending);
        Assert.False(saved.IsCurrent);
        Assert.True(saved.HasPin);
        Assert.Equal(pending + 1, (await store.GetKpisAsync()).PendingInvitations);
        var entry = (await store.GetAuditAsync())[0].Action;
        Assert.DoesNotContain("0421", entry);
        Assert.DoesNotContain(password!, entry);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveMemberAsync(new(Person("Lucia@Staff.test", role.Id), false)));
    }

    [Theory]
    [InlineData("correo-invalido", "")]
    [InlineData("persona@staff.test", "123")]
    [InlineData("persona@staff.test", "12ab")]
    public async Task Invalid_member_email_or_pin_is_rejected(string email, string pin)
    {
        using var scope = SqlTestDatabase.Rollback();
        await using var desk = new Desk(database);
        var role = (await desk.Store.GetRolesAsync()).First(x => !x.Protected);
        var count = (await desk.Store.GetMembersAsync()).Count;

        await Assert.ThrowsAsync<InvalidOperationException>(() => desk.Store.SaveMemberAsync(new(Person(email, role.Id) with { Pin = pin }, false)));
        Assert.Equal(count, (await desk.Store.GetMembersAsync()).Count);
    }

    [Fact]
    public async Task Suspending_and_restoring_an_account_is_always_logged()
    {
        using var scope = SqlTestDatabase.Rollback();
        await using var desk = new Desk(database);
        var store = desk.Store;
        var count = (await store.GetAuditAsync()).Count;

        await store.SetAccessAsync(SeedIds.Reception, false);
        Assert.False((await store.GetMembersAsync()).Single(x => x.Id == SeedIds.Reception).AccessEnabled);
        Assert.Contains("Suspendió", (await store.GetAuditAsync())[0].Action);

        await store.SetAccessAsync(SeedIds.Reception, true);
        Assert.True((await store.GetMembersAsync()).Single(x => x.Id == SeedIds.Reception).AccessEnabled);
        Assert.Equal(count + 2, (await store.GetAuditAsync()).Count);
    }

    [Fact]
    public async Task Permission_drafts_are_isolated_and_view_is_required_for_actions()
    {
        using var scope = SqlTestDatabase.Rollback();
        await using var desk = new Desk(database);
        var store = desk.Store;
        var role = (await store.GetRolesAsync()).Single(x => x.Name == "Recepción");
        var draft = role.Copy();
        var grant = draft.Permissions.Single(x => x.Module == ModuleAccess.Bookings);
        grant.Set(AccessCapability.View, false);
        Assert.False(grant.Edit || grant.Critical);
        Assert.True(role.Permissions.Single(x => x.Module == ModuleAccess.Bookings).View);

        grant.Set(AccessCapability.Critical, true);
        Assert.True(grant.View);
        await store.SavePermissionsAsync(role.Id, draft.Permissions);
        var saved = (await store.GetRolesAsync()).Single(x => x.Id == role.Id);
        Assert.True(saved.Permissions.Single(x => x.Module == ModuleAccess.Bookings).Critical);
        Assert.Contains("Modificó permisos", (await store.GetAuditAsync())[0].Action);

        var invalid = saved.Copy();
        invalid.Permissions[0].View = false;
        invalid.Permissions[0].Critical = true;
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SavePermissionsAsync(role.Id, invalid.Permissions));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SavePermissionsAsync(role.Id, [.. invalid.Permissions.Take(1)]));
    }

    [Fact]
    public async Task Role_creation_can_copy_admin_without_inheriting_system_protection()
    {
        using var scope = SqlTestDatabase.Rollback();
        await using var desk = new Desk(database);
        var store = desk.Store;
        var admin = (await store.GetRolesAsync()).Single(x => x.Protected);

        var copy = await store.SaveRoleAsync(new(new() { Name = "Turno de prueba", Description = "Supervisión operativa", Color = "purple" }, admin.Id));
        Assert.False(copy.Protected);
        Assert.All(copy.Permissions, grant => Assert.True(grant.View && grant.Edit && grant.Critical));

        var blank = await store.SaveRoleAsync(new(new() { Name = "Consulta de prueba", Description = "Perfil de consulta", Color = "secondary" }, null));
        Assert.All(blank.Permissions, grant => Assert.False(grant.View || grant.Edit || grant.Critical));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.SaveRoleAsync(new(new() { Name = "consulta de prueba", Description = "Otro perfil", Color = "info" }, null)));

        await store.DeleteRoleAsync(blank.Id);
        Assert.DoesNotContain(await store.GetRolesAsync(), x => x.Id == blank.Id);
    }

    /// <summary>Un rol con gente no se borra; una cuenta que nunca entró sí, y la bitácora conserva su nombre.</summary>
    [Fact]
    public async Task Assigned_roles_stay_and_deleting_a_member_keeps_the_log()
    {
        using var scope = SqlTestDatabase.Rollback();
        await using var desk = new Desk(database);
        var store = desk.Store;
        var role = await store.SaveRoleAsync(new(new() { Name = "Rol de prueba", Description = "Prueba", Color = "info" }, null));
        await store.SaveMemberAsync(new(Person("mariana@staff.test", role.Id), false));
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.DeleteRoleAsync(role.Id));

        var member = (await store.GetMembersAsync()).Single(x => x.Email == "mariana@staff.test");
        await store.DeleteMemberAsync(member.Id);

        Assert.DoesNotContain(await store.GetMembersAsync(), x => x.Id == member.Id);
        Assert.Contains(await store.GetAuditAsync(), x => x.Action.Contains(member.Name));
        await store.DeleteRoleAsync(role.Id);
    }

    /// <summary>A quien no ha entrado se le da otra clave temporal; restablecerla es para quien ya entró.</summary>
    [Fact]
    public async Task Resending_keeps_the_account_pending_and_reset_needs_someone_who_signed_in()
    {
        using var scope = SqlTestDatabase.Rollback();
        await using var desk = new Desk(database);
        var store = desk.Store;
        var role = (await store.GetRolesAsync()).First(x => !x.Protected);
        var first = await store.SaveMemberAsync(new(Person("elena@staff.test", role.Id), false));
        var invited = (await store.GetMembersAsync()).Single(x => x.Email == "elena@staff.test");

        Assert.NotEqual(first, await store.ResendInvitationAsync(invited.Id));
        Assert.True((await store.GetMembersAsync()).Single(x => x.Id == invited.Id).InvitationPending);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ResetPasswordAsync(invited.Id));

        var user = await desk.Db.Users.SingleAsync(u => u.Id == invited.Id);
        user.LastLoginAtUtc = DateTime.UtcNow;
        await desk.Db.SaveChangesAsync();
        Assert.NotEmpty(await store.ResetPasswordAsync(invited.Id));
        Assert.Contains("Restableció la clave", (await store.GetAuditAsync())[0].Action);
        await Assert.ThrowsAsync<InvalidOperationException>(() => store.DeleteMemberAsync(invited.Id));
    }

    private static StaffMemberRow Person(string email, Guid role) => new() { Name = "Persona Nueva", Email = email, RoleId = role };

    /// <summary>El servicio con la sesión del administrador y su propio contexto, como en un circuito.</summary>
    private sealed class Desk : IAsyncDisposable
    {
        private readonly ServiceProvider _identity;

        public AppDbContext Db { get; }
        public StaffAccessService Store { get; }

        public Desk(SqlTestDatabase database)
        {
            Db = database.CreateContext();
            var services = new ServiceCollection().AddLogging().AddDataProtection().Services.AddSingleton(Db);
            services.AddIdentityCore<E.User>().AddEntityFrameworkStores<AppDbContext>().AddDefaultTokenProviders();
            _identity = services.BuildServiceProvider();

            var user = new ClaimsPrincipal(new ClaimsIdentity(
            [
                new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
                new Claim(ClaimTypes.Role, nameof(UserRole.Admin)),
                new Claim(AuthClaims.PropertyId, SeedIds.Property.ToString())
            ], "test"));
            var principal = new PrincipalAccessor(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } },
                _identity, NullLogger<PrincipalAccessor>.Instance);
            var scopes = _identity.GetRequiredService<IServiceScopeFactory>();

            Store = new StaffAccessService(Db, _identity.GetRequiredService<UserManager<E.User>>(), new Tenant(), new SessionUser(principal), principal,
                new AccessGrantCache(scopes, NullLogger<AccessGrantCache>.Instance), new PropertyModuleCache(scopes, NullLogger<PropertyModuleCache>.Instance),
                null!, NullLogger<StaffAccessService>.Instance);
        }

        public ValueTask DisposeAsync() => _identity.DisposeAsync();
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
