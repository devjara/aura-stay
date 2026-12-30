namespace AuraStay.Web.Common.Domain;

/// <summary>Los seis catálogos que se ordenan por categorías.</summary>
public enum CategoryCatalog
{
    Units,
    Dishes,
    Services,
    Supplies,
    LostItems,
    MealServices,
    ServiceAreas
}

/// <summary>El color suave con que se pinta una categoría en todas las pantallas.</summary>
public enum CategoryTone
{
    Blue,
    Peach,
    Green,
    Lilac,
    Sand,
    Pink
}

/// <summary>El nombre y el color de una categoría, como quedaron copiados en el historial.</summary>
public sealed record CategoryLabel(string Name, CategoryTone Tone);

/// <summary>La categoría de un artículo, con su subcategoría si la tiene.</summary>
public sealed record CategoryTag(Guid Id, string Name, CategoryTone Tone, int SortOrder = 0,
    Guid? SubcategoryId = null, string? Subcategory = null, int SubcategoryOrder = 0)
{
    /// <summary>La de un registro nuevo mientras no se elige una.</summary>
    public static readonly CategoryTag None = new(Guid.Empty, "Sin categoría", CategoryTone.Blue);

    public CategoryLabel Label => new(Name, Tone);

    /// <summary>«Brasas» o «Brasas · Cortes».</summary>
    public string FullName => Subcategory is null ? Name : $"{Name} · {Subcategory}";
}

/// <summary>Una subcategoría que se puede elegir.</summary>
public sealed record SubcategoryOption(Guid Id, string Name, int SortOrder);

/// <summary>Una categoría que se puede elegir, con sus subcategorías en orden.</summary>
public sealed record CategoryOption(Guid Id, string Name, CategoryTone Tone, int SortOrder, IReadOnlyList<SubcategoryOption> Subcategories)
{
    public CategoryTag Tag(Guid? subcategoryId = null) =>
        Subcategories.FirstOrDefault(s => s.Id == subcategoryId) is { } sub
            ? new(Id, Name, Tone, SortOrder, sub.Id, sub.Name, sub.SortOrder)
            : new(Id, Name, Tone, SortOrder);
}

/// <summary>El filtro de una lista por categoría y, si se elige, por subcategoría.</summary>
public sealed record CategoryFilter(Guid? CategoryId = null, Guid? SubcategoryId = null)
{
    public static readonly CategoryFilter All = new();

    public bool HasValue => CategoryId is not null;

    public bool Matches(CategoryTag? tag) =>
        (CategoryId is null || tag?.Id == CategoryId) && (SubcategoryId is null || tag?.SubcategoryId == SubcategoryId);
}
