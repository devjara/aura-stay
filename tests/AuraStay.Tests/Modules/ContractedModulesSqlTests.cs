using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Persistence;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Modules.Services;
using AuraStay.Web.Features.Admin.Roles.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Modules;

/// <summary>
/// El sitio web contratado contra SQL Server: la autorización del CMS, el
/// interruptor de SuperAdmin y su bitácora.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class ContractedModulesSqlTests(SqlTestDatabase database)
{
    /// <summary>
    /// Ni siquiera un Admin entra al CMS sin el sitio web contratado; al
    /// activarlo entra al momento y al desactivarlo deja de entrar.
    /// </summary>
    [Fact]
    public async Task The_cms_follows_the_contracted_module_even_for_an_admin()
    {
        await WithPropertyAsync(cmsRow: false, async propertyId =>
        {
            var (handler, cache) = Handler();
            var service = Service(cache);

            Assert.False(await AllowsAsync(handler, Admin(propertyId), ModuleAccess.Cms));

            await service.SetCmsAsync(propertyId, enabled: true);
            Assert.True(await AllowsAsync(handler, Admin(propertyId), ModuleAccess.Cms));
            Assert.True(await AllowsAsync(handler, Admin(propertyId), ModuleAccess.Cms, AccessLevel.Edit));

            await service.SetCmsAsync(propertyId, enabled: false);
            Assert.False(await AllowsAsync(handler, Admin(propertyId), ModuleAccess.Cms));
        });
    }

    /// <summary>
    /// Los módulos que no se contratan no cambian: Reservas sigue abierta.
    /// </summary>
    [Fact]
    public async Task Modules_that_are_not_contracted_are_unaffected()
    {
        await WithPropertyAsync(cmsRow: false, async propertyId =>
        {
            var (handler, _) = Handler();

            Assert.True(await AllowsAsync(handler, Admin(propertyId), ModuleAccess.Bookings));
        });
    }

    /// <summary>
    /// Una propiedad anterior a la tabla de módulos no tiene fila: activar la
    /// crea. Cada cambio real queda en la bitácora; repetir el mismo no.
    /// </summary>
    [Fact]
    public async Task Enabling_creates_the_missing_row_and_each_real_change_is_audited()
    {
        await WithPropertyAsync(cmsRow: null, async propertyId =>
        {
            var (_, cache) = Handler();
            var service = Service(cache);

            await service.SetCmsAsync(propertyId, enabled: true);
            await service.SetCmsAsync(propertyId, enabled: true);
            await service.SetCmsAsync(propertyId, enabled: false);

            await using var db = database.CreateContext();
            var row = await db.PropertyModules.IgnoreQueryFilters()
                .SingleAsync(m => m.PropertyId == propertyId && m.ModuleKey == LicensedModules.Cms);
            Assert.False(row.IsEnabled);

            var actions = await db.AuditEntries.IgnoreQueryFilters()
                .Where(a => a.PropertyId == propertyId)
                .Select(a => a.Action)
                .ToListAsync();
            Assert.Equivalent(new[] { "Activó el sitio web (CMS)", "Desactivó el sitio web (CMS)" }, actions, strict: true);

            var listed = Assert.Single(await service.GetAsync(), r => r.PropertyId == propertyId);
            Assert.False(listed.CmsEnabled);
        });
    }

    /// <summary>
    /// Fuera de SuperAdmin no se activa ni se lista nada, ni se escribe en la base.
    /// </summary>
    [Fact]
    public async Task Only_superadmin_can_change_or_list_contracted_modules()
    {
        await WithPropertyAsync(cmsRow: false, async propertyId =>
        {
            var (_, cache) = Handler();
            var service = Service(cache, superAdmin: false);

            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetCmsAsync(propertyId, enabled: true));
            Assert.Equal(ContractedModuleService.NotAllowedMessage, error.Message);
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.GetAsync());

            await using var db = database.CreateContext();
            Assert.False(await db.PropertyModules.IgnoreQueryFilters()
                .AnyAsync(m => m.PropertyId == propertyId && m.IsEnabled));
        });
    }

    /// <summary>
    /// Apagar un módulo lo cierra al momento hasta para el administrador, y al volver a usarlo se abre igual que antes.
    /// </summary>
    [Fact]
    public async Task A_module_the_business_does_not_use_is_closed_until_it_is_used_again()
    {
        await WithPropertyAsync(cmsRow: false, async propertyId =>
        {
            var (handler, cache) = Handler();
            var user = Admin(propertyId);
            await using var db = database.CreateContext();
            var service = Access(db, cache, user, propertyId);

            Assert.True(await AllowsAsync(handler, user, ModuleAccess.Restaurant));

            await service.SetModuleInUseAsync(ModuleAccess.Restaurant, inUse: false);
            Assert.False(await AllowsAsync(handler, user, ModuleAccess.Restaurant));
            Assert.True(await AllowsAsync(handler, user, ModuleAccess.Luggage));
            Assert.Equal([ModuleAccess.Restaurant], await service.GetModulesOffAsync());

            await service.SetModuleInUseAsync(ModuleAccess.Restaurant, inUse: true);
            Assert.True(await AllowsAsync(handler, user, ModuleAccess.Restaurant));

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.SetModuleInUseAsync(ModuleAccess.Users, inUse: false));
        });
    }

    private static StaffAccessService Access(AppDbContext db, PropertyModuleCache cache, ClaimsPrincipal user, Guid propertyId)
    {
        var principal = new PrincipalAccessor(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } },
            new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);
        var empty = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

        return new StaffAccessService(db, null!, new OwnTenant(propertyId), new SessionUser(principal), principal,
            new AccessGrantCache(empty, NullLogger<AccessGrantCache>.Instance), cache, null!, NullLogger<StaffAccessService>.Instance);
    }

    private sealed class OwnTenant(Guid propertyId) : ITenantContext
    {
        public Guid? PropertyId => propertyId;
        public bool IsSuperAdmin => false;
    }

    private static async Task<bool> AllowsAsync(ModuleAccessHandler handler, ClaimsPrincipal user, string module,
        AccessLevel level = AccessLevel.View)
    {
        var context = new AuthorizationHandlerContext([new ModuleRequirement(module, level)], user, null);
        await handler.HandleAsync(context);
        return context.HasSucceeded;
    }

    private (ModuleAccessHandler Handler, PropertyModuleCache Cache) Handler()
    {
        var withDatabase = new ServiceCollection()
            .AddScoped(_ => database.CreateContext())
            .BuildServiceProvider()
            .GetRequiredService<IServiceScopeFactory>();
        var empty = new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>();

        var cache = new PropertyModuleCache(withDatabase, NullLogger<PropertyModuleCache>.Instance);
        return (new ModuleAccessHandler(new AccessGrantCache(empty, NullLogger<AccessGrantCache>.Instance), cache), cache);
    }

    private ContractedModuleService Service(PropertyModuleCache cache, bool superAdmin = true)
    {
        var principal = new PrincipalAccessor(
            new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = SuperAdmin } },
            new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);

        return new ContractedModuleService(new Factory(database), new FixedScope(superAdmin), new SessionUser(principal), cache);
    }

    private static ClaimsPrincipal Admin(Guid propertyId) => new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
        new Claim(ClaimTypes.Role, nameof(UserRole.Admin)),
        new Claim(AuthClaims.PropertyId, propertyId.ToString())
    ], "test"));

    private static ClaimsPrincipal SuperAdmin => new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
        new Claim(ClaimTypes.Role, nameof(UserRole.SuperAdmin))
    ], "test"));

    private async Task WithPropertyAsync(bool? cmsRow, Func<Guid, Task> test)
    {
        var id = Guid.NewGuid();

        await using (var db = database.CreateContext())
        {
            db.Properties.Add(new E.Property
            {
                Id = id,
                Name = "Módulos de prueba",
                Slug = $"modulos-{id:N}",
                ThemeKey = "aurea",
                CheckInTime = new TimeOnly(15, 0),
                CheckOutTime = new TimeOnly(12, 0)
            });

            if (cmsRow is { } enabled)
                db.PropertyModules.Add(new E.PropertyModule { PropertyId = id, ModuleKey = LicensedModules.Cms, IsEnabled = enabled });

            await db.SaveChangesAsync();
        }

        try
        {
            await test(id);
        }
        finally
        {
            await using var db = database.CreateContext();
            await db.AuditEntries.IgnoreQueryFilters().Where(a => a.PropertyId == id).ExecuteDeleteAsync();
            await db.PropertyModules.IgnoreQueryFilters().Where(m => m.PropertyId == id).ExecuteDeleteAsync();
            await db.Properties.IgnoreQueryFilters().Where(p => p.Id == id).ExecuteDeleteAsync();
        }
    }

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }

    private sealed class FixedScope(bool superAdmin) : ITenantContext
    {
        public Guid? PropertyId => null;
        public bool IsSuperAdmin => superAdmin;
    }
}
