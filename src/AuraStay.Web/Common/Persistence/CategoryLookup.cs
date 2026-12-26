using AuraStay.Web.Common.Domain;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Common.Persistence;

/// <summary>
/// Las categorías que se pueden elegir en cada catálogo y la comprobación que hace todo servicio antes de guardar una.
/// </summary>
public static class CategoryLookup
{
    /// <summary>Las de un catálogo, en el orden que eligió el negocio.</summary>
    public static async Task<IReadOnlyList<CategoryOption>> OptionsAsync(AppDbContext db, CategoryCatalog catalog, Guid? propertyId, CancellationToken ct = default)
    {
        var rows = await db.Categories.AsNoTracking()
            .Include(c => c.Subcategories)
            .Where(c => c.Catalog == catalog && (propertyId == null || c.PropertyId == propertyId))
            .OrderBy(c => c.SortOrder).ThenBy(c => c.Name)
            .ToListAsync(ct);

        return [.. rows.Select(ToOption)];
    }

    /// <summary>
    /// La categoría elegida, si es de este catálogo y de esta propiedad, y si la subcategoría es suya. Si no, dice qué falta.
    /// </summary>
    public static async Task<CategoryTag> ResolveAsync(AppDbContext db, CategoryCatalog catalog, Guid propertyId, Guid categoryId, Guid? subcategoryId, CancellationToken ct = default)
    {
        if (categoryId == Guid.Empty)
            throw new InvalidOperationException("Elige una categoría.");

        var row = await db.Categories.IgnoreQueryFilters().AsNoTracking()
            .Include(c => c.Subcategories)
            .FirstOrDefaultAsync(c => c.Id == categoryId && c.PropertyId == propertyId && c.Catalog == catalog, ct)
            ?? throw new InvalidOperationException("Esa categoría ya no existe. Elige otra.");

        if (subcategoryId is { } sub && row.Subcategories.All(s => s.Id != sub))
            throw new InvalidOperationException($"Esa subcategoría ya no está en «{row.Name}». Elige otra.");

        return ToOption(row).Tag(subcategoryId);
    }

    /// <summary>La categoría de un artículo que se leyó con las suyas incluidas.</summary>
    public static CategoryTag Tag(E.Category? category, E.Subcategory? subcategory) =>
        category is null
            ? CategoryTag.None
            : new(category.Id, category.Name, category.Tone, category.SortOrder, subcategory?.Id, subcategory?.Name, subcategory?.SortOrder ?? 0);

    /// <summary>La fila con sus subcategorías, lista para elegir.</summary>
    public static CategoryOption ToOption(E.Category row) => new(row.Id, row.Name, row.Tone, row.SortOrder,
        [.. row.Subcategories.OrderBy(s => s.SortOrder).ThenBy(s => s.Name).Select(s => new SubcategoryOption(s.Id, s.Name, s.SortOrder))]);
}
