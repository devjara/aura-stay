using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Security;
using Xunit;

namespace AuraStay.Tests.Modules;

/// <summary>
/// El menú según los permisos: qué se quita, cuándo es cinta y cuándo menú
/// lateral, y qué va en la barra del teléfono.
/// </summary>
public sealed class MenuPlanTests
{
    private static readonly IReadOnlySet<string> WithCms = new HashSet<string> { LicensedModules.Cms };

    private static MenuDataService MenuFor(params string[] modules)
    {
        var menu = new MenuDataService();
        menu.Restrict(isSuperAdmin: false, WithCms, new UserGrants(false, modules.ToDictionary(m => m, _ => (true, false, false))));
        return menu;
    }

    private static MenuPlan PlanFor(params string[] modules) => MenuPlan.Build(MenuFor(modules).GetMenuData());

    /// <summary>
    /// Quien solo tiene Restaurante no ve Reservas, Usuarios ni Apariencia, ni los títulos que se quedan vacíos.
    /// </summary>
    [Fact]
    public void A_restaurant_profile_only_sees_the_dashboard_and_the_restaurant()
    {
        var plan = PlanFor(ModuleAccess.Restaurant);

        Assert.Equal(["Principal", "Restaurante"], plan.Groups.Select(g => g.Name));
        Assert.Equal(5, plan.Screens.Count);
        Assert.DoesNotContain(MenuFor(ModuleAccess.Restaurant).GetMenuData(), i => i.MenuTitle is "Hospitality" or "Operación" or "Configuración");
    }

    /// <summary>
    /// Sin ningún permiso queda el Dashboard, que no pide ninguno.
    /// </summary>
    [Fact]
    public void A_profile_without_permissions_keeps_the_dashboard()
    {
        Assert.Equal("/index", Assert.Single(PlanFor().Screens).Path);
    }

    /// <summary>
    /// Toda entrada del menú exige un permiso que existe, salvo el Dashboard y lo de SuperAdmin.
    /// </summary>
    [Fact]
    public void Every_entry_declares_a_known_permission()
    {
        foreach (var item in new MenuDataService().GetMenuData().Where(i => string.IsNullOrEmpty(i.MenuTitle) && !i.SuperAdminOnly && i.Path != "/index"))
            Assert.All((item.Children ?? [item]).Select(c => c.Module ?? item.Module), module => Assert.Contains(module, ModuleAccess.Keys));
    }

    /// <summary>
    /// Housekeeping ve Unidades, Insumos y Objetos perdidos; ni Propiedad ni Guardaequipaje, que están en los mismos grupos.
    /// </summary>
    [Fact]
    public void A_group_only_shows_the_screens_the_profile_can_open()
    {
        var plan = PlanFor(ModuleAccess.Units, ModuleAccess.Supplies, ModuleAccess.LostProperty);

        Assert.Equal(["/index", "/hospitality/units", "/hospitality/supplies", "/luggage/lost-property"], plan.Screens.Select(s => s.Path));
        Assert.Equal(["Principal", "Inventario", "Equipaje"], plan.Groups.Select(g => g.Name));
    }

    /// <summary>
    /// Un grupo sin ninguna pantalla permitida desaparece entero.
    /// </summary>
    [Fact]
    public void A_group_without_screens_disappears()
    {
        Assert.DoesNotContain(MenuFor(ModuleAccess.Units).GetMenuData(), i => i.Title == "Equipaje");
    }

    /// <summary>
    /// Hasta doce pantallas caben en una banda, sin pestañas.
    /// </summary>
    [Fact]
    public void A_few_screens_fit_in_one_band()
    {
        var plan = PlanFor(ModuleAccess.Bookings, ModuleAccess.Restaurant);

        Assert.True(plan.UsesRibbon);
        Assert.False(plan.HasTabs);
    }

    /// <summary>
    /// Con más de doce salen pestañas, una por sección, y el Dashboard está en todas.
    /// </summary>
    [Fact]
    public void More_screens_split_into_tabs_that_all_start_with_the_dashboard()
    {
        var plan = PlanFor(ModuleAccess.Bookings, ModuleAccess.Pricing, ModuleAccess.Properties, ModuleAccess.Units, ModuleAccess.Supplies,
            ModuleAccess.Payments, ModuleAccess.Reports, ModuleAccess.Luggage, ModuleAccess.LostProperty, ModuleAccess.Notifications);

        Assert.Equal(18, plan.Screens.Count);
        Assert.Equal(["Hospitality", "Operación", "Módulos", "Configuración"], plan.Tabs.Select(t => t.Name));
        Assert.All(plan.Tabs, t => Assert.Equal("/index", t.Groups[0].Screens[0].Path));
        Assert.Equal("Operación", plan.TabOf(plan.Find("/operation/payments")).Name);
    }

    /// <summary>
    /// Con acceso completo se conserva el menú lateral de siempre.
    /// </summary>
    [Fact]
    public void Full_access_keeps_the_side_menu()
    {
        Assert.False(PlanFor([.. ModuleAccess.Keys]).UsesRibbon);
        Assert.False(PlanFor([.. ModuleAccess.Keys.Where(k => k != ModuleAccess.Cms)]).UsesRibbon);
    }

    /// <summary>
    /// La ficha de una persona marca Usuarios y Roles, y una ruta parecida no confunde.
    /// </summary>
    [Fact]
    public void A_nested_path_marks_its_parent_screen()
    {
        var plan = PlanFor(ModuleAccess.Users, ModuleAccess.Restaurant);

        Assert.Equal("Usuarios y Roles", plan.Find("/configuration/users-and-roles/0b8f")?.Title);
        Assert.Equal("Dashboard", plan.Find("/")?.Title);
        Assert.Null(plan.Find("/restaurant/service-extra"));
    }

    /// <summary>
    /// En el teléfono caben cinco; con más, cuatro de uso diario y «Más».
    /// </summary>
    [Fact]
    public void The_phone_bar_prefers_daily_screens()
    {
        Assert.Equal(5, PlanFor(ModuleAccess.Restaurant).BarScreens().Count);
        Assert.Equal(["/index", "/hospitality/bookings", "/services/guest-care", "/restaurant/service"],
            PlanFor(ModuleAccess.Bookings, ModuleAccess.Restaurant).BarScreens().Select(s => s.Path));
    }
}
