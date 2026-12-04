using System.Reflection;
using System.Security.Claims;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;
using AuraStay.Web.Features.Admin.Roles.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Admin;

/// <summary>
/// Las reglas de Usuarios y roles y la autorización por módulo.
/// </summary>
public class StaffAccessRulesTests
{
    // ── Contraseña temporal y PIN ──

    [Fact]
    public void Temporary_passwords_satisfy_the_password_policy_and_differ()
    {
        var passwords = Enumerable.Range(0, 50).Select(_ => StaffAccessRules.TemporaryPassword()).ToList();

        Assert.All(passwords, p => Assert.True(PasswordPolicy.IsAcceptable(p, out _), p));
        Assert.Equal(passwords.Count, passwords.Distinct().Count());
    }

    /// <summary>Se dictan en voz alta: sin 0/O ni 1/l/I.</summary>
    [Fact]
    public void Temporary_passwords_avoid_ambiguous_characters() =>
        Assert.All(Enumerable.Range(0, 50).Select(_ => StaffAccessRules.TemporaryPassword()),
            p => Assert.DoesNotContain(p, c => "0O1lI".Contains(c)));

    [Fact]
    public void Generated_pins_have_four_digits() =>
        Assert.All(Enumerable.Range(0, 50).Select(_ => StaffAccessRules.GeneratePin()), p => Assert.Matches("^[0-9]{4}$", p));

    // ── Normalización ──

    [Fact]
    public void Members_are_normalized_and_an_empty_pin_means_keep()
    {
        var clean = StaffAccessRules.NormalizeMember(new StaffMemberRow { Name = " Lucía Pérez ", Email = " Lucia@Hotel.MX ", Phone = "+52 998 555 0100", Pin = " " });

        Assert.Equal("lucia@hotel.mx", clean.Email);
        Assert.Equal("", clean.Pin);
    }

    [Theory]
    [InlineData("sin-arroba", "")]
    [InlineData("a@localhost", "")]
    [InlineData("a@hotel.mx", "12a4")]
    [InlineData("a@hotel.mx", "12345")]
    public void Invalid_emails_and_pins_are_rejected(string email, string pin) =>
        Assert.Throws<InvalidOperationException>(() => StaffAccessRules.NormalizeMember(new StaffMemberRow { Name = "Lucía", Email = email, Pin = pin }));

    [Fact]
    public void Permissions_require_view_and_every_module()
    {
        var full = AccessCatalog.Modules.Select(m => new ModuleGrantRow(m.Key) { View = true }).ToList();
        StaffAccessRules.ValidatePermissions(full);

        Assert.Throws<InvalidOperationException>(() => StaffAccessRules.ValidatePermissions(full.Skip(1).ToList()));

        var editWithoutView = full.Select(x => x with { }).ToList();
        editWithoutView[0].View = false;
        editWithoutView[0].Edit = true;
        Assert.Throws<InvalidOperationException>(() => StaffAccessRules.ValidatePermissions(editWithoutView));
    }

    // ── Quién está protegido ──

    /// <summary>
    /// La propiedad no se queda sin administrador, y nadie se quita el acceso a sí mismo.
    /// </summary>
    [Theory]
    [InlineData(true, false, true, 3, true)]
    [InlineData(false, true, true, 1, true)]
    [InlineData(false, true, true, 2, false)]
    [InlineData(false, true, false, 1, false)]
    [InlineData(false, false, true, 1, false)]
    public void Only_yourself_and_the_last_active_admin_are_protected(bool isCurrent, bool isAdmin, bool isActive, int activeAdmins, bool expected) =>
        Assert.Equal(expected, StaffAccessRules.IsProtected(isCurrent, isAdmin, isActive, activeAdmins));

    // ── Catálogo y políticas ──

    /// <summary>Las claves de la pantalla son las que se guardan y las que piden las políticas.</summary>
    [Fact]
    public void The_screen_catalog_and_the_policy_keys_are_the_same() =>
        Assert.Equal(ModuleAccess.Keys, AccessCatalog.Modules.Select(m => m.Key));

    [Theory]
    [InlineData("module:bookings:view", "bookings", AccessLevel.View)]
    [InlineData("module:users:critical", "users", AccessLevel.Critical)]
    public void Module_policies_round_trip(string policy, string module, AccessLevel level)
    {
        Assert.True(ModuleAccess.TryParse(policy, out var parsedModule, out var parsedLevel));
        Assert.Equal((module, level), (parsedModule, parsedLevel));
        Assert.Equal(policy, ModuleAccess.Policy(module, level));
    }

    [Theory]
    [InlineData("module:unknown:view")]
    [InlineData("module:bookings:delete")]
    [InlineData("module:bookings:5")]
    [InlineData("bookings:view")]
    public void Unknown_policies_are_not_module_policies(string policy) =>
        Assert.False(ModuleAccess.TryParse(policy, out _, out _));

    /// <summary>Editar o hacer críticas sin ver no da nada, aunque la fila lo diga.</summary>
    [Fact]
    public void Grants_need_view_for_every_level()
    {
        var grants = new UserGrants(false, new Dictionary<string, (bool, bool, bool)>
        {
            ["bookings"] = (true, true, false),
            ["payments"] = (false, true, true)
        });

        Assert.True(grants.Allows("bookings", AccessLevel.Edit));
        Assert.False(grants.Allows("bookings", AccessLevel.Critical));
        Assert.False(grants.Allows("payments", AccessLevel.Edit));
        Assert.False(grants.Allows("devices", AccessLevel.View));
        Assert.True(UserGrants.Everything.Allows("devices", AccessLevel.Critical));
    }

    /// <summary>Admin y SuperAdmin no consultan la base: su rol ya viaja firmado en la cookie.</summary>
    [Theory]
    [InlineData(nameof(UserRole.Admin))]
    [InlineData(nameof(UserRole.SuperAdmin))]
    public async Task Admins_get_everything_without_a_database(string role)
    {
        var cache = new AccessGrantCache(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), NullLogger<AccessGrantCache>.Instance);
        var user = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, role)], "test"));

        Assert.Same(UserGrants.Everything, await cache.ForAsync(user));
    }

    [Fact]
    public async Task Anonymous_users_get_nothing()
    {
        var cache = new AccessGrantCache(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), NullLogger<AccessGrantCache>.Instance);

        Assert.Same(UserGrants.None, await cache.ForAsync(new ClaimsPrincipal(new ClaimsIdentity())));
    }

    /// <summary>
    /// Cada pantalla del panel pide su módulo. Una página nueva sin política
    /// quedaría abierta a cualquiera con sesión, y esta prueba lo impide.
    /// </summary>
    [Fact]
    public void Every_panel_page_requires_a_module_policy()
    {
        // El portal del huésped no es del panel: se entra con el PIN de la
        // estancia, sin sesión de personal. La carta pública tampoco: es lo
        // que abre el QR de la mesa, y solo lee.
        string[] open = ["/", "/home", "/index", "/login", "/logout", "/Error", "/error/error401", "/access-denied",
            "/guest/{UnitSlug}", "/guest/{PropertySlug}/{UnitSlug}", "/menu/{VenueId:guid}"];

        var pages = typeof(AccessCatalog).Assembly.GetTypes()
            .Select(t => (Type: t, Routes: t.GetCustomAttributes<RouteAttribute>().Select(r => r.Template).ToList()))
            .Where(x => x.Routes.Count > 0 && !x.Routes.Any(r => open.Contains(r)))
            .ToList();

        Assert.NotEmpty(pages);
        Assert.All(pages, page =>
        {
            var policy = page.Type.GetCustomAttribute<AuthorizeAttribute>()?.Policy;
            Assert.True(policy is not null && ModuleAccess.TryParse(policy, out _, out _), $"{page.Type.Name} ({page.Routes[0]}) no pide ningún módulo.");
        });
    }
}
