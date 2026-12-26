using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Modules;

/// <summary>
/// Los módulos que se contratan por propiedad: qué permisos los exigen, qué
/// poda del menú y quién se salta la comprobación.
/// </summary>
public sealed class ContractedModulesTests
{
    private static readonly IReadOnlySet<string> NoModules = new HashSet<string>();
    private static readonly IReadOnlySet<string> WithCms = new HashSet<string> { LicensedModules.Cms };

    /// <summary>
    /// Solo el CMS se contrata; el resto de módulos dependen únicamente de los permisos.
    /// </summary>
    [Fact]
    public void Only_the_cms_permission_requires_a_contracted_module()
    {
        Assert.Equal(LicensedModules.Cms, LicensedModules.For(ModuleAccess.Cms));

        foreach (var module in ModuleAccess.Keys.Where(k => k != ModuleAccess.Cms))
            Assert.Null(LicensedModules.For(module));
    }

    /// <summary>
    /// Sin el sitio web contratado, el equipo no ve el CMS ni la pantalla de SuperAdmin.
    /// </summary>
    [Fact]
    public void The_menu_hides_the_cms_and_superadmin_entries_from_a_property_without_a_website()
    {
        var menu = new MenuDataService();

        menu.Restrict(isSuperAdmin: false, NoModules, UserGrants.Everything);

        Assert.DoesNotContain(menu.GetMenuData(), i => i.Title == "CMS");
        Assert.DoesNotContain(menu.GetMenuData(), i => i.SuperAdminOnly);
        Assert.Contains(menu.GetMenuData(), i => i.Title == "Reservas");
    }

    /// <summary>Lo que el negocio no usa desaparece hasta para el administrador; lo demás sigue.</summary>
    [Fact]
    public void The_menu_hides_what_the_business_does_not_use()
    {
        var menu = new MenuDataService();

        menu.Restrict(isSuperAdmin: false, NoModules, UserGrants.Everything, new HashSet<string> { ModuleAccess.Restaurant });

        var modules = menu.GetMenuData().SelectMany(i => (i.Children ?? []).Select(c => c.Module).Append(i.Module)).ToHashSet();
        Assert.DoesNotContain(ModuleAccess.Restaurant, modules);
        Assert.Contains(ModuleAccess.Luggage, modules);
    }

    /// <summary>Con web propia desaparece el CMS del menú aunque esté contratado, y ninguna otra pantalla.</summary>
    [Fact]
    public void An_own_website_removes_only_the_cms_from_the_menu()
    {
        Assert.Equal([ModuleAccess.Cms], Modules([]).Except(Modules([ModuleAccess.Cms])));

        static HashSet<string?> Modules(HashSet<string> off)
        {
            var menu = new MenuDataService();
            menu.Restrict(isSuperAdmin: false, WithCms, UserGrants.Everything, off);
            return menu.GetMenuData().SelectMany(i => (i.Children ?? []).Select(c => c.Module).Append(i.Module)).ToHashSet();
        }
    }

    /// <summary>Solo cuentan las filas propias de este ajuste: las que sembró la instalación no apagan nada.</summary>
    [Fact]
    public void Only_its_own_rows_turn_a_module_off()
    {
        var off = ModulesInUse.Off([("restaurant", false), ("events", false), (ModulesInUse.KeyFor(ModuleAccess.Luggage), false),
            (ModulesInUse.KeyFor(ModuleAccess.Reports), true), (ModulesInUse.KeyFor(ModuleAccess.Users), false)]);

        Assert.Equal([ModuleAccess.Luggage], off);
    }

    /// <summary>
    /// Con el sitio web contratado aparece el CMS, pero no la pantalla de SuperAdmin.
    /// </summary>
    [Fact]
    public void The_menu_shows_the_cms_when_the_property_has_a_website()
    {
        var menu = new MenuDataService();

        menu.Restrict(isSuperAdmin: false, WithCms, UserGrants.Everything);

        Assert.Contains(menu.GetMenuData(), i => i.Title == "CMS");
        Assert.DoesNotContain(menu.GetMenuData(), i => i.SuperAdminOnly);
    }

    /// <summary>
    /// SuperAdmin lo ve todo: prepara el contenido y activa los módulos.
    /// </summary>
    [Fact]
    public void SuperAdmin_sees_every_entry()
    {
        var menu = new MenuDataService();
        var before = menu.GetMenuData().Count;

        menu.Restrict(isSuperAdmin: true, NoModules, UserGrants.None);

        Assert.Equal(before, menu.GetMenuData().Count);
        Assert.Contains(menu.GetMenuData(), i => i.Title == "Módulos contratados");
    }

    /// <summary>
    /// SuperAdmin pasa sin consultar la base; una sesión sin propiedad no pasa.
    /// </summary>
    [Fact]
    public async Task SuperAdmin_is_always_allowed_and_a_session_without_property_never_is()
    {
        var cache = new PropertyModuleCache(
            new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            NullLogger<PropertyModuleCache>.Instance);

        Assert.True(await cache.IsAvailableAsync(TenantScope.AllProperties, LicensedModules.Cms));
        Assert.False(await cache.IsAvailableAsync(TenantScope.None, LicensedModules.Cms));
    }
}
