using AuraStay.Web.Common.Domain;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>Las categorías de platillos de la base de pruebas.</summary>
public static class DishTags
{
    public static readonly CategoryTag Breakfast = SeedCategories.Tag(1, "Desayunos", CategoryTone.Sand);
    public static readonly CategoryTag Starters = SeedCategories.Tag(2, "Entradas", CategoryTone.Green);
    public static readonly CategoryTag MainCourses = SeedCategories.Tag(3, "Platos fuertes", CategoryTone.Blue);
    public static readonly CategoryTag Grill = SeedCategories.Tag(4, "Brasas", CategoryTone.Peach);
    public static readonly CategoryTag Desserts = SeedCategories.Tag(5, "Postres", CategoryTone.Pink);
    public static readonly CategoryTag Drinks = SeedCategories.Tag(6, "Bebidas y mixología", CategoryTone.Lilac);
    public static IReadOnlyList<CategoryTag> All => [Breakfast, Starters, MainCourses, Grill, Desserts, Drinks];
}

/// <summary>Las categorías de servicios de la base de pruebas.</summary>
public static class ServiceTags
{
    public static readonly CategoryTag Spa = SeedCategories.Tag(11, "Spa y bienestar", CategoryTone.Lilac);
    public static readonly CategoryTag Assistance = SeedCategories.Tag(12, "Asistencia al huésped", CategoryTone.Green);
    public static readonly CategoryTag Maintenance = SeedCategories.Tag(13, "Mantenimiento", CategoryTone.Peach);
    public static IReadOnlyList<CategoryTag> All => [Spa, Assistance, Maintenance];
}

/// <summary>Las categorías de insumos de la base de pruebas.</summary>
public static class SupplyTags
{
    public static readonly CategoryTag Food = SeedCategories.Tag(21, "Alimentos y bebidas", CategoryTone.Peach);
    public static readonly CategoryTag Cleaning = SeedCategories.Tag(22, "Limpieza y amenidades", CategoryTone.Blue);
    public static readonly CategoryTag Linen = SeedCategories.Tag(23, "Blancos y lencería", CategoryTone.Lilac);
    public static readonly CategoryTag Maintenance = SeedCategories.Tag(24, "Mantenimiento y general", CategoryTone.Sand);
    public static IReadOnlyList<CategoryTag> All => [Food, Cleaning, Linen, Maintenance];
}

/// <summary>Las categorías de objetos perdidos de la base de pruebas.</summary>
public static class LostTags
{
    public static readonly CategoryTag Electronics = SeedCategories.Tag(31, "Electrónica", CategoryTone.Blue);
    public static readonly CategoryTag Documents = SeedCategories.Tag(32, "Documentos / Valor", CategoryTone.Peach);
    public static readonly CategoryTag Clothing = SeedCategories.Tag(33, "Ropa y Accesorios", CategoryTone.Lilac);
    public static readonly CategoryTag Jewelry = SeedCategories.Tag(34, "Joyería", CategoryTone.Sand);
    public static readonly CategoryTag Other = SeedCategories.Tag(35, "Otros", CategoryTone.Green);
    public static IReadOnlyList<CategoryTag> All => [Electronics, Documents, Clothing, Jewelry, Other];

    /// <summary>La que lleva ese nombre.</summary>
    public static CategoryTag Named(string name) => All.Single(x => x.Name == name);
}

/// <summary>Los servicios del restaurante de la base de pruebas.</summary>
public static class MealTags
{
    public static readonly CategoryTag Breakfast = SeedCategories.Tag(41, "Desayuno", CategoryTone.Sand);
    public static readonly CategoryTag Lunch = SeedCategories.Tag(42, "Comida", CategoryTone.Green);
    public static readonly CategoryTag Dinner = SeedCategories.Tag(43, "Cena", CategoryTone.Lilac);
    public static IReadOnlyList<CategoryTag> All => [Breakfast, Lunch, Dinner];
}

/// <summary>Las áreas de atención de la base de pruebas.</summary>
public static class AreaTags
{
    public static readonly CategoryTag Spa = SeedCategories.Tag(51, "Spa", CategoryTone.Lilac);
    public static readonly CategoryTag Cleaning = SeedCategories.Tag(52, "Limpieza", CategoryTone.Blue);
    public static readonly CategoryTag Reception = SeedCategories.Tag(53, "Recepción", CategoryTone.Sand);
    public static readonly CategoryTag Maintenance = SeedCategories.Tag(54, "Mantenimiento", CategoryTone.Green);
    public static IReadOnlyList<CategoryTag> All => [Spa, Cleaning, Reception, Maintenance];

    /// <summary>La que lleva ese nombre.</summary>
    public static CategoryTag Named(string name) => All.Single(x => x.Name == name);
}

/// <summary>Las filas que respaldan a las categorías de arriba.</summary>
public static class SeedCategories
{
    public static CategoryTag Tag(int number, string name, CategoryTone tone) =>
        new(Guid.Parse($"ca7e0000-0000-4000-8000-{number:D12}"), name, tone, number);

    public static IEnumerable<E.Category> Rows(Guid propertyId) =>
        new (CategoryCatalog Catalog, IReadOnlyList<CategoryTag> Tags)[]
        {
            (CategoryCatalog.Dishes, DishTags.All),
            (CategoryCatalog.Services, ServiceTags.All),
            (CategoryCatalog.Supplies, SupplyTags.All),
            (CategoryCatalog.LostItems, LostTags.All),
            (CategoryCatalog.MealServices, MealTags.All),
            (CategoryCatalog.ServiceAreas, AreaTags.All)
        }.SelectMany(group => group.Tags.Select(tag => new E.Category
        {
            Id = tag.Id,
            PropertyId = propertyId,
            Catalog = group.Catalog,
            Name = tag.Name,
            Tone = tag.Tone,
            SortOrder = tag.SortOrder
        }));
}
