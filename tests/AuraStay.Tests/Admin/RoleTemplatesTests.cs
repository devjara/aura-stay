using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;
using Xunit;

namespace AuraStay.Tests.Admin;

/// <summary>
/// Los perfiles con los que nace una propiedad.
/// </summary>
public sealed class RoleTemplatesTests
{
    /// <summary>
    /// Nombres sin repetir, módulos y colores que existen, y nadie edita o autoriza lo que no ve.
    /// </summary>
    [Fact]
    public void Every_template_is_valid()
    {
        Assert.Equal(RoleTemplates.All.Count, RoleTemplates.All.Select(t => t.Name).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        foreach (var template in RoleTemplates.All)
        {
            var role = template.ToRole(Guid.NewGuid(), DateTime.UtcNow);

            Assert.False(role.IsSystem);
            Assert.Contains(AccessCatalog.Colors, c => c.Key == role.Color);
            Assert.All(role.Grants, g => Assert.Contains(g.Module, ModuleAccess.Keys));
            Assert.All(role.Grants, g => Assert.True(g.CanView));
            Assert.Equal(role.Grants.Count, role.Grants.Select(g => g.Module).Distinct().Count());
        }
    }

    /// <summary>
    /// Housekeeping no entra a Propiedad, Guardaequipaje ni Apariencia, y las unidades solo las consulta.
    /// </summary>
    [Fact]
    public void Housekeeping_has_only_what_it_needs()
    {
        var grants = RoleTemplates.All.Single(t => t.Name == RoleTemplates.Housekeeping).ToRole(Guid.NewGuid(), DateTime.UtcNow).Grants;

        Assert.Equal([ModuleAccess.Cleaning, ModuleAccess.LostProperty, ModuleAccess.Supplies, ModuleAccess.Units], grants.Select(g => g.Module).Order());
        Assert.False(grants.Single(g => g.Module == ModuleAccess.Units).CanEdit);
        Assert.True(grants.Single(g => g.Module == ModuleAccess.Cleaning).CanEdit);
    }

    /// <summary>
    /// Solo el Administrador administra usuarios y autoriza acciones críticas: ningún perfil de partida lo hace.
    /// </summary>
    [Fact]
    public void No_template_handles_users_or_critical_actions()
    {
        Assert.All(RoleTemplates.All, t =>
        {
            Assert.Empty(t.Critical);
            Assert.DoesNotContain(ModuleAccess.Users, t.View.Union(t.Edit));
        });
    }
}
