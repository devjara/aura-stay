using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Restaurant.Menus.Models;

/// <summary>Qué subconjunto de centros se está mirando.</summary>
public enum VenueScope
{
    Active,
    Inactive,
    All
}

/// <summary>Filtro por turno, con un «todos» delante.</summary>
/// <remarks>
/// Enum propio en vez de un <c>MealPeriod?</c> por lo mismo que en Servicios
/// premium: un <c>select</c> necesita un valor para la opción «todos», y el
/// nulo obligaría a tratarlo en cada comparación.
/// </remarks>
public enum MealPeriodFilter
{
    All,
    Breakfast,
    Lunch,
    Dinner
}

/// <summary>Cómo se enseña la lista de centros.</summary>
public enum VenueLayout
{
    Table,
    Cards
}

/// <summary>Lo que la barra de filtros de centros deja elegir.</summary>
/// <remarks>
/// Un <c>record</c> inmutable, como los filtros de las otras vistas: la barra
/// no guarda estado propio, emite uno nuevo y la página decide.
/// </remarks>
public sealed record VenueFilter
{
    public string? Search { get; init; }

    public VenueScope Scope { get; init; } = VenueScope.Active;

    public MealPeriodFilter Period { get; init; } = MealPeriodFilter.All;

    /// <summary>
    /// Tabla o tarjetas.
    /// </summary>
    /// <remarks>
    /// Vive en el filtro y no en la página porque es lo que el usuario eligió
    /// mirar, igual que el estado o el turno, y así se limpia con el resto.
    /// No cuenta como «filtro puesto»: ver <see cref="HasAnyFilter"/>.
    /// </remarks>
    public VenueLayout Layout { get; init; } = VenueLayout.Table;

    /// <summary>Hay algo que limpiar.</summary>
    /// <remarks>
    /// <c>Active</c> es el estado por defecto, no un filtro puesto, y el modo
    /// de presentación tampoco esconde nada: el botón de limpiar aparece
    /// cuando hay filas ocultas, no cuando se cambió de vista.
    /// </remarks>
    public bool HasAnyFilter =>
        !string.IsNullOrWhiteSpace(Search)
        || Scope != VenueScope.Active
        || Period != MealPeriodFilter.All;

    public bool Matches(Venue venue)
    {
        if (!MatchesSearch(venue) || !MatchesPeriod(venue))
            return false;

        return Scope switch
        {
            VenueScope.Active => venue.IsActive,
            VenueScope.Inactive => !venue.IsActive,
            _ => true
        };
    }

    /// <summary>Busca en el nombre y en el tipo de cocina.</summary>
    /// <remarks>
    /// También en la cocina porque es como se pregunta de verdad: nadie
    /// recuerda que el japonés se llama «Kōji», pero todo el mundo escribe
    /// «asiática».
    /// </remarks>
    private bool MatchesSearch(Venue venue)
    {
        if (string.IsNullOrWhiteSpace(Search))
            return true;

        var needle = Search.Trim();

        return venue.Name.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || venue.CuisineType.Contains(needle, StringComparison.OrdinalIgnoreCase);
    }

    private bool MatchesPeriod(Venue venue) => Period switch
    {
        MealPeriodFilter.Breakfast => venue.ServesPeriod(MealPeriod.Breakfast),
        MealPeriodFilter.Lunch => venue.ServesPeriod(MealPeriod.Lunch),
        MealPeriodFilter.Dinner => venue.ServesPeriod(MealPeriod.Dinner),
        _ => true
    };
}

/// <summary>Filtro por categoría de la carta, con un «todas» delante.</summary>
public enum DishCategoryFilter
{
    All,
    Breakfast,
    Starters,
    MainCourses,
    Grill,
    Desserts,
    Drinks
}

/// <summary>Filtro por dieta.</summary>
/// <remarks>
/// Solo las cuatro dietas, no los dos alérgenos: ver
/// <see cref="DietTagText.Filterable"/>.
/// </remarks>
public enum DietFilter
{
    All,
    GlutenFree,
    Vegan,
    Vegetarian,
    LactoseFree
}

/// <summary>Filtro por disponibilidad del día.</summary>
public enum AvailabilityFilter
{
    All,
    Available,
    SoldOut
}

/// <summary>Lo que la barra de filtros de la carta deja elegir.</summary>
public sealed record DishFilter
{
    public string? Search { get; init; }

    public DishCategoryFilter Category { get; init; } = DishCategoryFilter.All;

    public DietFilter Diet { get; init; } = DietFilter.All;

    public AvailabilityFilter Availability { get; init; } = AvailabilityFilter.All;

    /// <summary>Hay algo que limpiar.</summary>
    /// <remarks>
    /// El restaurante elegido no cuenta: siempre hay uno, y es el contexto de
    /// la pestaña, no un filtro.
    /// </remarks>
    public bool HasAnyFilter =>
        !string.IsNullOrWhiteSpace(Search)
        || Category != DishCategoryFilter.All
        || Diet != DietFilter.All
        || Availability != AvailabilityFilter.All;

    public bool Matches(Dish dish) =>
        MatchesSearch(dish)
        && MatchesCategory(dish)
        && MatchesDiet(dish)
        && MatchesAvailability(dish);

    /// <summary>Busca en el nombre y en la descripción.</summary>
    /// <remarks>
    /// En la descripción también porque es donde están los ingredientes:
    /// «pulpo» aparece en «Tostada de la casa» y en ningún título.
    /// </remarks>
    private bool MatchesSearch(Dish dish)
    {
        if (string.IsNullOrWhiteSpace(Search))
            return true;

        var needle = Search.Trim();

        return dish.Name.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || dish.Description.Contains(needle, StringComparison.OrdinalIgnoreCase);
    }

    private bool MatchesCategory(Dish dish) => Category switch
    {
        DishCategoryFilter.All => true,
        DishCategoryFilter.Breakfast => dish.Category == DishCategory.Breakfast,
        DishCategoryFilter.Starters => dish.Category == DishCategory.Starters,
        DishCategoryFilter.MainCourses => dish.Category == DishCategory.MainCourses,
        DishCategoryFilter.Grill => dish.Category == DishCategory.Grill,
        DishCategoryFilter.Desserts => dish.Category == DishCategory.Desserts,
        _ => dish.Category == DishCategory.Drinks
    };

    private bool MatchesDiet(Dish dish) => Diet switch
    {
        DietFilter.All => true,
        DietFilter.GlutenFree => dish.Tags.Contains(DietTag.GlutenFree),
        DietFilter.Vegan => dish.Tags.Contains(DietTag.Vegan),
        DietFilter.Vegetarian => dish.Tags.Contains(DietTag.Vegetarian),
        _ => dish.Tags.Contains(DietTag.LactoseFree)
    };

    private bool MatchesAvailability(Dish dish) => Availability switch
    {
        AvailabilityFilter.Available => dish.IsAvailableToday,
        AvailabilityFilter.SoldOut => !dish.IsAvailableToday,
        _ => true
    };
}

/// <summary>Textos de los desplegables.</summary>
public static class MenuFilterText
{
    public static string Label(this VenueScope scope) => scope switch
    {
        VenueScope.Active => "Activos",
        VenueScope.Inactive => "Inactivos",
        _ => "Todos"
    };

    public static string Label(this MealPeriodFilter period) => period switch
    {
        MealPeriodFilter.Breakfast => "Desayuno",
        MealPeriodFilter.Lunch => "Comida",
        MealPeriodFilter.Dinner => "Cena",
        _ => "Todos los turnos"
    };

    public static string Label(this DishCategoryFilter category) => category switch
    {
        DishCategoryFilter.Breakfast => "Desayunos",
        DishCategoryFilter.Starters => "Entradas",
        DishCategoryFilter.MainCourses => "Platos fuertes",
        DishCategoryFilter.Grill => "Brasas",
        DishCategoryFilter.Desserts => "Postres",
        DishCategoryFilter.Drinks => "Bebidas y mixología",
        _ => "Todas las categorías"
    };

    public static string Label(this DietFilter diet) => diet switch
    {
        DietFilter.GlutenFree => "Sin gluten",
        DietFilter.Vegan => "Vegano",
        DietFilter.Vegetarian => "Vegetariano",
        DietFilter.LactoseFree => "Sin lactosa",
        _ => "Todas las dietas"
    };

    public static string Label(this AvailabilityFilter availability) => availability switch
    {
        AvailabilityFilter.Available => "Disponibles",
        AvailabilityFilter.SoldOut => "Agotados hoy",
        _ => "Toda la carta"
    };
}
