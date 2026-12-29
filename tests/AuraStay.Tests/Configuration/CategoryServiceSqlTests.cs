using System.Security.Claims;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Modules;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Configuration.Categories.Models;
using AuraStay.Web.Features.Configuration.Categories.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Configuration;

/// <summary>Las categorías contra SQL Server. Cada prueba quita lo que crea.</summary>
[Collection(SqlCollection.Name)]
public sealed class CategoryServiceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private readonly string _mark = Guid.NewGuid().ToString("N")[..8];

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.SupplyItems.IgnoreQueryFilters().Where(i => i.Name.Contains(_mark)).ExecuteDeleteAsync();
        await db.Restaurants.IgnoreQueryFilters().Where(r => r.Name.Contains(_mark)).ExecuteDeleteAsync();
        await db.Categories.IgnoreQueryFilters().Where(c => c.Name.Contains(_mark)).ExecuteDeleteAsync();
    }

    [Fact]
    public async Task A_category_is_created_last_and_keeps_its_subcategories_in_order()
    {
        var service = Service();
        var id = await service.SaveAsync(Draft("Blancos", "Toallas", "Sábanas"));

        var options = await service.OptionsAsync(CategoryCatalog.Supplies);
        Assert.Equal(id, options[^1].Id);
        Assert.Equal(CategoryTone.Lilac, options[^1].Tone);
        Assert.Equal(["Toallas", "Sábanas"], options[^1].Subcategories.Select(s => s.Name));
        Assert.DoesNotContain(await service.OptionsAsync(CategoryCatalog.Dishes), o => o.Id == id);

        await using var db = database.CreateContext();
        Assert.True(await db.AuditEntries.AnyAsync(a => a.Module == ModuleAccess.Supplies && a.Action.Contains($"Creó la categoría «Blancos {_mark}»")));
    }

    /// <summary>El mismo nombre sí vale en otro catálogo.</summary>
    [Fact]
    public async Task A_name_repeats_across_catalogs_but_not_inside_one()
    {
        var service = Service();
        await service.SaveAsync(Draft("Varios"));

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.SaveAsync(Draft("VARIOS")));
        Assert.Contains("Ya existe", error.Message);
        await service.SaveAsync(Draft("Varios") with { Catalog = CategoryCatalog.Dishes });
    }

    /// <summary>Quitar una subcategoría deja sus artículos en la categoría.</summary>
    [Fact]
    public async Task Removing_a_subcategory_leaves_its_items_in_the_category()
    {
        var service = Service();
        var id = await service.SaveAsync(Draft("Blancos", "Toallas", "Sábanas"));
        var subs = (await OptionAsync(service, id)).Subcategories;
        var item = await ItemAsync(id, subs[0].Id);

        await service.SaveAsync(Draft("Ropa de cama") with { Id = id, Subcategories = [new(subs[1].Id, "Juegos de sábanas")] });

        Assert.Equal("Juegos de sábanas", Assert.Single((await OptionAsync(service, id)).Subcategories).Name);
        await using var db = database.CreateContext();
        var row = await db.SupplyItems.AsNoTracking().SingleAsync(i => i.Id == item);
        Assert.Equal(id, row.CategoryId);
        Assert.Null(row.SubcategoryId);
    }

    /// <summary>Con artículos no se quita sin decir a dónde pasan.</summary>
    [Fact]
    public async Task A_category_in_use_is_removed_only_after_moving_its_items()
    {
        var service = Service();
        var from = await service.SaveAsync(Draft("Viejos"));
        var to = await service.SaveAsync(Draft("Nuevos", "Pasillo"));
        var sub = (await OptionAsync(service, to)).Subcategories[0].Id;
        var item = await ItemAsync(from, null);

        Assert.Equal(1, Assert.Single(await service.CardsAsync(CategoryCatalog.Supplies), c => c.Option.Id == from).Uses);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RemoveAsync(CategoryCatalog.Supplies, from, null, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RemoveAsync(CategoryCatalog.Supplies, from, from, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RemoveAsync(CategoryCatalog.Supplies, from, DishTags.Drinks.Id, null));

        await service.RemoveAsync(CategoryCatalog.Supplies, from, to, sub);

        await using var db = database.CreateContext();
        var row = await db.SupplyItems.AsNoTracking().SingleAsync(i => i.Id == item);
        Assert.Equal((to, (Guid?)sub), (row.CategoryId, row.SubcategoryId));
        Assert.False(await db.Categories.AnyAsync(c => c.Id == from));
    }

    /// <summary>Un turno cuenta una vez aunque abra varios días, y al quitar su servicio conserva días y horas.</summary>
    [Fact]
    public async Task A_restaurant_service_in_use_passes_its_shifts_to_another()
    {
        var service = Service();
        var from = await service.SaveAsync(Meal("Brunch"));
        var to = await service.SaveAsync(Meal("Almuerzo"));
        var venue = await VenueAsync("Terraza", from, DayOfWeek.Saturday, DayOfWeek.Sunday);

        Assert.Equal(1, Assert.Single(await service.CardsAsync(CategoryCatalog.MealServices), c => c.Option.Id == from).Uses);
        await Assert.ThrowsAsync<InvalidOperationException>(() => service.RemoveAsync(CategoryCatalog.MealServices, from, null, null));
        await service.RemoveAsync(CategoryCatalog.MealServices, from, to, null);

        await using var db = database.CreateContext();
        var shifts = await db.RestaurantSchedules.AsNoTracking().Where(s => s.RestaurantId == venue).ToListAsync();
        Assert.Equal(2, shifts.Count);
        Assert.All(shifts, s => Assert.Equal((to, new TimeOnly(9, 0), new TimeOnly(12, 0)), (s.CategoryId, s.OpenTime, s.CloseTime)));
    }

    /// <summary>Si el restaurante ya ofrece el servicio de destino, juntarlos le dejaría dos horarios: se avisa y no cambia nada.</summary>
    [Fact]
    public async Task Two_services_of_one_restaurant_are_not_merged()
    {
        var service = Service();
        var from = await service.SaveAsync(Meal("Brunch"));
        var to = await service.SaveAsync(Meal("Almuerzo"));
        var venue = await VenueAsync("Terraza", from, DayOfWeek.Saturday);
        await ShiftAsync(venue, to, DayOfWeek.Monday);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() => service.RemoveAsync(CategoryCatalog.MealServices, from, to, null));

        Assert.Contains($"Terraza {_mark}", error.Message);
        await using var db = database.CreateContext();
        Assert.Equal(1, await db.RestaurantSchedules.CountAsync(s => s.CategoryId == from));
    }

    /// <summary>Un restaurante dado de baja no se puede corregir en pantalla: no debe impedir que se quite el servicio.</summary>
    [Fact]
    public async Task A_deleted_restaurant_does_not_block_removing_a_service()
    {
        var service = Service();
        var from = await service.SaveAsync(Meal("Brunch"));
        var to = await service.SaveAsync(Meal("Almuerzo"));
        var venue = await VenueAsync("Cerrado", from, DayOfWeek.Saturday);
        await ShiftAsync(venue, to, DayOfWeek.Saturday);
        await using var db = database.CreateContext();
        await db.Restaurants.Where(r => r.Id == venue).ExecuteUpdateAsync(s => s.SetProperty(r => r.IsDeleted, true));

        var card = Assert.Single(await service.CardsAsync(CategoryCatalog.MealServices), c => c.Option.Id == from);
        Assert.Equal((0, true), (card.Uses, card.MustMove));
        await service.RemoveAsync(CategoryCatalog.MealServices, from, to, null);

        Assert.Equal(to, (await db.RestaurantSchedules.AsNoTracking().SingleAsync(s => s.RestaurantId == venue)).CategoryId);
    }

    [Fact]
    public async Task Moving_changes_the_order_everywhere()
    {
        var service = Service();
        var first = await service.SaveAsync(Draft("Primera"));
        var second = await service.SaveAsync(Draft("Segunda"));

        await service.MoveAsync(CategoryCatalog.Supplies, second, -1);

        Assert.Equal([second, first], (await service.OptionsAsync(CategoryCatalog.Supplies)).Select(o => o.Id).Where(id => id == first || id == second));
    }

    /// <summary>El servidor lo rechaza aunque la pantalla enseñara el botón.</summary>
    [Fact]
    public async Task Without_permission_nothing_changes()
    {
        var id = await Service().SaveAsync(Draft("Fija"));
        var reader = Service(TestGuard.Deny);

        await Assert.ThrowsAnyAsync<Exception>(() => reader.SaveAsync(Draft("Otra")));
        await Assert.ThrowsAnyAsync<Exception>(() => reader.MoveAsync(CategoryCatalog.Supplies, id, -1));
        await Assert.ThrowsAnyAsync<Exception>(() => reader.RemoveAsync(CategoryCatalog.Supplies, id, null, null));

        await using var db = database.CreateContext();
        Assert.Equal([$"Fija {_mark}"], await db.Categories.Where(c => c.Name.Contains(_mark)).Select(c => c.Name).ToListAsync());
    }

    /// <summary>Un formulario no puede guardar la categoría de otro catálogo ni la subcategoría de otra categoría.</summary>
    [Fact]
    public async Task A_category_from_another_catalog_or_property_is_not_accepted()
    {
        var service = Service();
        var one = await OptionAsync(service, await service.SaveAsync(Draft("Una", "Suya")));
        var two = await OptionAsync(service, await service.SaveAsync(Draft("Dos", "Ajena")));
        await using var db = database.CreateContext();

        Task<CategoryTag> Resolve(CategoryCatalog catalog, Guid property, Guid category, Guid? sub) =>
            CategoryLookup.ResolveAsync(db, catalog, property, category, sub);

        Assert.Equal("Suya", (await Resolve(CategoryCatalog.Supplies, SeedIds.Property, one.Id, one.Subcategories[0].Id)).Subcategory);
        await Assert.ThrowsAsync<InvalidOperationException>(() => Resolve(CategoryCatalog.Supplies, SeedIds.Property, one.Id, two.Subcategories[0].Id));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Resolve(CategoryCatalog.Dishes, SeedIds.Property, one.Id, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Resolve(CategoryCatalog.Supplies, Guid.NewGuid(), one.Id, null));
        await Assert.ThrowsAsync<InvalidOperationException>(() => Resolve(CategoryCatalog.Supplies, SeedIds.Property, Guid.Empty, null));
    }

    private CategoryDraft Draft(string name, params string[] subcategories) =>
        new(null, CategoryCatalog.Supplies, $"{name} {_mark}", CategoryTone.Lilac, [.. subcategories.Select(s => new SubcategoryDraft(null, s))]);

    private CategoryDraft Meal(string name) => Draft(name) with { Catalog = CategoryCatalog.MealServices };

    private async Task<Guid> VenueAsync(string name, Guid category, params DayOfWeek[] days)
    {
        await using var db = database.CreateContext();
        var venue = new E.Restaurant { Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, Name = $"{name} {_mark}", CuisineType = "", MaxCapacityPerSlot = 10 };
        db.Restaurants.Add(venue);
        await db.SaveChangesAsync();
        await ShiftAsync(venue.Id, category, days);
        return venue.Id;
    }

    private async Task ShiftAsync(Guid venue, Guid category, params DayOfWeek[] days)
    {
        await using var db = database.CreateContext();
        db.RestaurantSchedules.AddRange(days.Select(day => new E.RestaurantSchedule
        {
            Id = Guid.CreateVersion7(), RestaurantId = venue, DayOfWeek = (byte)day, CategoryId = category, OpenTime = new(9, 0), CloseTime = new(12, 0)
        }));
        await db.SaveChangesAsync();
    }

    private static async Task<CategoryOption> OptionAsync(CategoryService service, Guid id) =>
        (await service.OptionsAsync(CategoryCatalog.Supplies)).Single(o => o.Id == id);

    private async Task<Guid> ItemAsync(Guid category, Guid? subcategory)
    {
        await using var db = database.CreateContext();
        var item = new E.SupplyItem
        {
            Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, Name = $"Insumo {_mark}", Sku = $"CAT-{_mark}",
            CategoryId = category, SubcategoryId = subcategory, CreatedAtUtc = DateTime.UtcNow, UpdatedAtUtc = DateTime.UtcNow
        };
        db.SupplyItems.Add(item);
        await db.SaveChangesAsync();
        return item.Id;
    }

    private CategoryService Service(TestGuard? guard = null)
    {
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()), new Claim(ClaimTypes.Role, nameof(UserRole.Admin))], "test"));
        var services = new ServiceCollection().BuildServiceProvider();
        var scopes = services.GetRequiredService<IServiceScopeFactory>();
        var principal = new PrincipalAccessor(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } },
            services, NullLogger<PrincipalAccessor>.Instance);

        return new CategoryService(new SqlContextFactory(database), new Tenant(), guard ?? TestGuard.Allow, principal,
            new AccessGrantCache(scopes, NullLogger<AccessGrantCache>.Instance), new PropertyModuleCache(scopes, NullLogger<PropertyModuleCache>.Instance),
            NullLogger<CategoryService>.Instance);
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
