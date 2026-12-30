using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Services.Catalog.Services;
using AuraStay.Web.Features.Services.GuestCare.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Services;

/// <summary>
/// El catálogo propio de servicios contra SQL Server.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class ServiceCatalogSqlTests(SqlTestDatabase database)
{
    /// <summary>La semilla deja el catálogo inicial completo, sin alimentos.</summary>
    [Fact]
    public async Task The_seed_leaves_the_initial_catalog()
    {
        var items = await Catalog().ListAsync();

        foreach (var seeded in ServiceCatalogSeed.Items)
            Assert.Contains(items, i => i.Name == seeded.Name && i.Price == seeded.Price);

        Assert.All(items, i => Assert.Contains(ServiceTags.All, tag => tag.Id == i.Category.Id));
    }

    /// <summary>
    /// Un servicio nuevo entra con su clave, se ofrece en el portal y deja de
    /// ofrecerse al apagarlo, sin borrarse.
    /// </summary>
    [Fact]
    public async Task A_new_service_is_offered_until_it_is_switched_off()
    {
        var catalog = Catalog();
        var item = NewItem();

        Assert.Null(await catalog.SaveAsync(item));
        var active = await ServiceCatalogService.ActiveForAsync(new Factory(database), SeedIds.Property);
        var offered = Assert.Single(active, i => i.Id == item.Id);
        Assert.Equal($"service:{item.Id}", offered.CatalogKey);

        Assert.Null(await catalog.ToggleAsync(item.Id, false));
        Assert.DoesNotContain(await ServiceCatalogService.ActiveForAsync(new Factory(database), SeedIds.Property), i => i.Id == item.Id);
        Assert.Contains(await catalog.ListAsync(), i => i.Id == item.Id && !i.IsActive);

        await using var db = database.CreateContext();
        Assert.True(await db.AuditEntries.AnyAsync(a => a.Module == "services" && a.Action == $"Desactivó el servicio «{item.Name}»"));
    }

    /// <summary>Un nombre repetido, un alimento o un precio negativo no entran.</summary>
    [Fact]
    public async Task Repeated_names_food_and_negative_prices_are_refused()
    {
        var catalog = Catalog();
        var item = NewItem();
        Assert.Null(await catalog.SaveAsync(item));

        Assert.Contains("Ya hay un servicio", await catalog.SaveAsync(NewItem() with { Name = item.Name.ToUpperInvariant() }));
        Assert.Contains("Elige una categoría", await catalog.SaveAsync(NewItem() with { Category = CareFood.Category }));
        Assert.Contains("negativo", await catalog.SaveAsync(NewItem() with { Price = -1m }));
    }

    /// <summary>
    /// Cambiar el precio guarda el nuevo; borrar lo saca del catálogo. Los
    /// pedidos ya hechos no dependen de esto porque guardan copia.
    /// </summary>
    [Fact]
    public async Task A_price_change_is_stored_and_a_delete_removes_it()
    {
        var catalog = Catalog();
        var item = NewItem();
        Assert.Null(await catalog.SaveAsync(item));

        Assert.Null(await catalog.SaveAsync(item with { Price = 1500m }));
        Assert.Equal(1500m, Assert.Single(await catalog.ListAsync(), i => i.Id == item.Id).Price);

        Assert.Null(await catalog.DeleteAsync(item.Id));
        Assert.DoesNotContain(await catalog.ListAsync(), i => i.Id == item.Id);
    }

    /// <summary>
    /// Sin «Tarifas · editar» se ve pero no se cambia: el servidor lo
    /// rechaza aunque la pantalla enseñara el botón.
    /// </summary>
    [Fact]
    public async Task Without_pricing_edit_nothing_is_written()
    {
        var catalog = Catalog(Anonymous);
        var item = NewItem();

        Assert.False(await catalog.CanEditAsync());
        Assert.Equal(ServiceCatalogService.NoEditMessage, await catalog.SaveAsync(item));
        await Assert.ThrowsAsync<InvalidOperationException>(() => catalog.ListAsync());

        await using var db = database.CreateContext();
        Assert.False(await db.ServiceCatalogItems.AnyAsync(i => i.Id == item.Id));
    }

    /// <summary>El área sale de la lista: una de otro catálogo no entra, y al renombrarla el servicio dice el nombre nuevo.</summary>
    [Fact]
    public async Task The_area_comes_from_its_list_and_follows_its_name()
    {
        var catalog = Catalog();
        var item = NewItem();

        Assert.Contains("área", await catalog.SaveAsync(item with { AreaId = null }));
        Assert.Contains("ya no existe", await catalog.SaveAsync(item with { AreaId = ServiceTags.Spa.Id }));
        Assert.Null(await catalog.SaveAsync(item));

        await using var db = database.CreateContext();
        try
        {
            await db.Categories.Where(c => c.Id == AreaTags.Spa.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Name, "Bienestar"));
            Assert.Equal("Bienestar", Assert.Single(await catalog.ListAsync(), i => i.Id == item.Id).Area);
        }
        finally
        {
            await db.Categories.Where(c => c.Id == AreaTags.Spa.Id).ExecuteUpdateAsync(s => s.SetProperty(c => c.Name, "Spa"));
            await catalog.DeleteAsync(item.Id);
        }
    }

    /// <summary>Lo que el formulario marca en rojo es lo mismo que el servidor rechaza.</summary>
    [Theory]
    [InlineData("", "Escribe")]
    [InlineData("ab", "al menos")]
    [InlineData("12345", "letras")]
    public void A_name_needs_real_text(string name, string expected) =>
        Assert.Contains(expected, ServiceCatalogRules.NameProblem(name));

    [Fact]
    public void A_price_has_two_decimals_and_a_ceiling()
    {
        Assert.Null(ServiceCatalogRules.PriceProblem(0m));
        Assert.Null(ServiceCatalogRules.PriceProblem(1200.50m));
        Assert.NotNull(ServiceCatalogRules.PriceProblem(null));
        Assert.NotNull(ServiceCatalogRules.PriceProblem(-1m));
        Assert.NotNull(ServiceCatalogRules.PriceProblem(10.555m));
        Assert.NotNull(ServiceCatalogRules.PriceProblem(1_000_000m));
    }

    private static ServiceItem NewItem() =>
        new(Guid.NewGuid(), $"Servicio {Guid.NewGuid():N}"[..24], "De prueba", ServiceTags.Spa, "Spa", 1200m, true, 0) { AreaId = AreaTags.Spa.Id };

    private static ClaimsPrincipal Admin => new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
        new Claim(ClaimTypes.Role, nameof(UserRole.Admin))
    ], "test"));

    private static ClaimsPrincipal Anonymous => new(new ClaimsIdentity());

    private ServiceCatalogService Catalog(ClaimsPrincipal? user = null)
    {
        var principal = new PrincipalAccessor(
            new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user ?? Admin } },
            new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);

        var grants = new AccessGrantCache(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(),
            NullLogger<AccessGrantCache>.Instance);

        return new ServiceCatalogService(new Factory(database), new FixedProperty(), new SessionUser(principal), principal, grants);
    }

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
