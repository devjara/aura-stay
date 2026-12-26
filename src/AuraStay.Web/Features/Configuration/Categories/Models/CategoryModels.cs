using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;

namespace AuraStay.Web.Features.Configuration.Categories.Models;

/// <summary>Cómo se presenta un catálogo y qué permisos pide.</summary>
public sealed record CatalogInfo(CategoryCatalog Catalog, string Key, string Name, string UsedIn, string Icon,
    string Singular, string Plural, string ViewModule, string EditModule, string EditLabel, string Example)
{
    /// <summary>«4 platillos», «1 platillo» o «Sin usar».</summary>
    public string Uses(int count) => count == 0 ? "Sin usar" : Counted(count);

    public string Counted(int count) => $"{count:N0} {(count == 1 ? Singular : Plural)}";
}

/// <summary>Los cinco catálogos, en el orden en que los enseña la pantalla.</summary>
public static class CategoryCatalogs
{
    public static readonly IReadOnlyList<CatalogInfo> All =
    [
        new(CategoryCatalog.Units, "units", "Unidades", "Unidades, disponibilidad, precios y reportes", "ti ti-home",
            "unidad", "unidades", ModuleAccess.Units, ModuleAccess.Units, "Unidades", "cabaña, suite, habitación…"),
        new(CategoryCatalog.Dishes, "dishes", "Platillos", "Menús, comandas y carta pública", "ti ti-tools-kitchen-2",
            "platillo", "platillos", ModuleAccess.Restaurant, ModuleAccess.Restaurant, "Restaurante", "entradas, postres, bebidas…"),
        new(CategoryCatalog.Services, "services", "Servicios", "Catálogo de servicios y portal del huésped", "ti ti-heart-handshake",
            "servicio", "servicios", ModuleAccess.Bookings, ModuleAccess.Pricing, "Tarifas", "spa, asistencia, mantenimiento…"),
        new(CategoryCatalog.Supplies, "supplies", "Insumos", "Existencias, conteos y compras", "ti ti-package",
            "insumo", "insumos", ModuleAccess.Supplies, ModuleAccess.Supplies, "Insumos", "limpieza, blancos, cocina…"),
        new(CategoryCatalog.LostItems, "lost-items", "Objetos perdidos", "Registro y búsqueda de hallazgos", "ti ti-search",
            "objeto", "objetos", ModuleAccess.LostProperty, ModuleAccess.LostProperty, "Objetos perdidos", "ropa, electrónica, documentos…")
    ];

    public static CatalogInfo For(CategoryCatalog catalog) => All.First(c => c.Catalog == catalog);

    public static string PathFor(CategoryCatalog catalog) => $"/configuration/categories?catalog={For(catalog).Key}";
}

/// <summary>Un catálogo que esta persona puede consultar.</summary>
public sealed record CatalogTab(CatalogInfo Info, int Count, bool CanEdit);

/// <summary>
/// Una categoría con lo que se cuelga de ella. <paramref name="MustMove"/> también cuenta las unidades dadas de baja.
/// </summary>
public sealed record CategoryCard(CategoryOption Option, int Uses, bool MustMove);

/// <summary>Una subcategoría en el panel de edición; sin id todavía no se guardó.</summary>
public sealed record SubcategoryDraft(Guid? Id, string Name);

/// <summary>Lo que se guarda desde el panel de edición.</summary>
public sealed record CategoryDraft(Guid? Id, CategoryCatalog Catalog, string Name, CategoryTone Tone, IReadOnlyList<SubcategoryDraft> Subcategories);

/// <summary>Lo que se puede comprobar de una categoría sin mirar la base.</summary>
public static class CategoryRules
{
    public const int MaxName = 80;

    public static readonly IReadOnlyList<(CategoryTone Tone, string Name)> Tones =
    [
        (CategoryTone.Blue, "Azul"), (CategoryTone.Peach, "Durazno"), (CategoryTone.Green, "Verde"),
        (CategoryTone.Lilac, "Lila"), (CategoryTone.Sand, "Arena"), (CategoryTone.Pink, "Rosa")
    ];

    /// <summary>El primer motivo por el que no se puede guardar, o <c>null</c>.</summary>
    public static string? Validate(CategoryDraft draft)
    {
        if (!Enum.IsDefined(draft.Catalog) || !Enum.IsDefined(draft.Tone))
            return "Elige un catálogo y un color de la lista.";

        if (string.IsNullOrWhiteSpace(draft.Name))
            return "Escribe un nombre para guardar.";

        if (draft.Name.Trim().Length > MaxName)
            return $"El nombre admite {MaxName} caracteres como máximo.";

        var names = draft.Subcategories.Select(s => s.Name.Trim()).ToList();

        if (names.Any(n => n.Length is 0 or > MaxName))
            return $"Cada subcategoría necesita un nombre de {MaxName} caracteres como máximo.";

        if (names.Distinct(StringComparer.CurrentCultureIgnoreCase).Count() != names.Count)
            return "Hay dos subcategorías con el mismo nombre.";

        return null;
    }

    /// <summary>La lista con esa categoría un lugar más arriba o más abajo; en un extremo no cambia.</summary>
    public static IReadOnlyList<Guid> Moved(IReadOnlyList<Guid> order, Guid id, int offset)
    {
        var result = order.ToList();
        var from = result.IndexOf(id);
        var to = from + offset;

        if (from < 0 || to < 0 || to >= result.Count)
            return order;

        result.RemoveAt(from);
        result.Insert(to, id);
        return result;
    }
}
