using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;

namespace AuraStay.Web.Features.Configuration.Categories.Models;

/// <summary>Cómo se presenta un catálogo, qué permisos pide y si admite subcategorías.</summary>
public sealed record CatalogInfo(CategoryCatalog Catalog, string Key, string Name, string Section, string Meaning, string Hint,
    string Singular, string Plural, string ViewModule, string EditModule, string EditLabel, string Example, bool Subdivided = true)
{
    /// <summary>«4 platillos», «1 platillo» o «Sin usar».</summary>
    public string Uses(int count) => count == 0 ? "Sin usar" : Counted(count);

    public string Counted(int count) => $"{count:N0} {(count == 1 ? Singular : Plural)}";
}

/// <summary>Los siete catálogos, en el orden en que los enseña la pantalla.</summary>
public static class CategoryCatalogs
{
    public static readonly IReadOnlyList<CatalogInfo> All =
    [
        new(CategoryCatalog.Units, "units", "Unidades", "Hospedaje",
            "Los tipos de alojamiento que rentas. Se ven en Disponibilidad, Precios y Reportes.", "Será un tipo de alojamiento.",
            "unidad", "unidades", ModuleAccess.Units, ModuleAccess.Units, "Unidades", "cabaña, suite, habitación…"),
        new(CategoryCatalog.Supplies, "supplies", "Insumos", "Hospedaje",
            "Lo que compras y guardas. Se ven en Existencias, Conteos y Compras.", "Será un grupo de insumos del almacén.",
            "insumo", "insumos", ModuleAccess.Supplies, ModuleAccess.Supplies, "Insumos", "limpieza, blancos, cocina…"),
        new(CategoryCatalog.Dishes, "dishes", "Platillos", "Restaurante",
            "Las secciones de tu carta. Se ven en Menús, Comandas y la carta pública.", "Será una sección de la carta que ve el comensal.",
            "platillo", "platillos", ModuleAccess.Restaurant, ModuleAccess.Restaurant, "Restaurante", "entradas, postres, bebidas…"),
        new(CategoryCatalog.MealServices, "meal-services", "Servicios del restaurante", "Restaurante",
            "Los turnos que ofreces. Se ven en los horarios, las reservas de mesa y la carta pública.", "Será un turno que cada restaurante puede ofrecer.",
            "horario", "horarios", ModuleAccess.Restaurant, ModuleAccess.Restaurant, "Restaurante", "desayuno, brunch, cena…", Subdivided: false),
        new(CategoryCatalog.Services, "services", "Servicios", "Módulos",
            "Lo que el huésped puede pedir. Se ven en el catálogo y en su portal.", "Será un grupo de servicios en el portal del huésped.",
            "servicio", "servicios", ModuleAccess.Bookings, ModuleAccess.Pricing, "Tarifas", "spa, asistencia, mantenimiento…"),
        new(CategoryCatalog.ServiceAreas, "service-areas", "Áreas de atención", "Módulos",
            "Quién atiende cada servicio. Se eligen en el catálogo y se ven en los pedidos.", "Será un área que puede atender servicios del huésped.",
            "servicio", "servicios", ModuleAccess.Bookings, ModuleAccess.Pricing, "Tarifas", "spa, limpieza, mantenimiento…", Subdivided: false),
        new(CategoryCatalog.LostItems, "lost-items", "Objetos perdidos", "Módulos",
            "Lo que se encuentra y se guarda. Se ven al registrar y buscar hallazgos.", "Servirá para clasificar y buscar hallazgos.",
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

    /// <summary>El color menos usado de un catálogo, para la siguiente categoría.</summary>
    public static CategoryTone NextTone(IEnumerable<CategoryTone> used)
    {
        var taken = used.ToList();
        return Tones.MinBy(t => taken.Count(x => x == t.Tone)).Tone;
    }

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

        if (names.Count > 0 && !CategoryCatalogs.For(draft.Catalog).Subdivided)
            return $"«{CategoryCatalogs.For(draft.Catalog).Name}» no lleva subcategorías.";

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
