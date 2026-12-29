using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Restaurant.Menus.Models;

/// <summary>
/// Un centro de consumo, tal y como lo pinta la pantalla.
/// </summary>
public sealed record Venue(
    Guid Id,
    string Name,
    string CuisineType,
    string DressCode,
    int MaxCapacityPerSlot,
    string? MenuPdfUrl,
    bool IsActive,
    IReadOnlyList<VenueSchedule> Schedules,
    bool HasTableHistory)
{
    /// <summary>Hay menú en PDF cargado.</summary>
    public bool HasMenuPdf => !string.IsNullOrWhiteSpace(MenuPdfUrl);

    /// <summary>
    /// Se puede borrar.
    /// </summary>
    public bool CanDelete => !HasTableHistory;

    /// <summary>Los turnos en el orden en que transcurre el día.</summary>
    public IReadOnlyList<VenueSchedule> OrderedSchedules =>
        [.. Schedules
            .OrderBy(s => Schedules.Where(x => x.Service.Id == s.Service.Id).Min(x => x.OpenTime))
            .ThenBy(s => s.Service.SortOrder).ThenBy(s => s.OpenTime)];

    /// <summary>Los servicios que ofrecen estos restaurantes, en el orden de Categorías.</summary>
    public static IReadOnlyList<CategoryTag> ServicesOf(IEnumerable<Venue> venues) =>
        [.. venues.SelectMany(v => v.Schedules).Select(s => s.Service).DistinctBy(s => s.Id).OrderBy(s => s.SortOrder).ThenBy(s => s.Name)];

    public bool Offers(Guid serviceId) => Schedules.Any(s => s.Service.Id == serviceId);
}

/// <summary>
/// Un turno: de qué servicio es, qué días y entre qué horas abre.
/// </summary>
public sealed record VenueSchedule(
    CategoryTag Service,
    IReadOnlyList<DayOfWeek> Days,
    TimeOnly OpenTime,
    TimeOnly CloseTime)
{
    /// <summary>«18:30 – 23:00».</summary>
    public string Range =>
        $"{OpenTime:HH\\:mm} – {CloseTime:HH\\:mm}";

    /// <summary>El cierre va después de la apertura.</summary>
    public bool IsValid => CloseTime > OpenTime;

    public bool OpensOn(DayOfWeek day) => Days.Contains(day);

    /// <summary>Abre todos los días.</summary>
    public bool IsEveryDay => Days.Count == 7;
}

/// <summary>Un platillo de la carta.</summary>
public sealed record Dish(
    Guid Id,
    Guid VenueId,
    string Name,
    string Description,
    CategoryTag Category,
    decimal Price,
    IReadOnlyList<DietTag> Tags,
    string? PhotoUrl,
    bool IsAvailableToday)
{
    /// <summary>Las etiquetas que escribió el restaurante.</summary>
    public IReadOnlyList<string> CustomTags { get; init; } = [];

    /// <summary>Va incluido en el plan en vez de cobrarse aparte.</summary>
    public bool IsIncluded => Price <= 0m;

    public bool HasPhoto => !string.IsNullOrWhiteSpace(PhotoUrl);

    /// <summary>Lo que se pinta en la columna del precio.</summary>
    public string PriceLabel => IsIncluded ? "Incluido en estancia" : Money.Format(Price);
}

/// <summary>
/// Dietas y alérgenos.
/// </summary>
public enum DietTag
{
    GlutenFree,
    Vegan,
    Vegetarian,
    LactoseFree,
    ContainsNuts,
    Shellfish
}

/// <summary>Cómo se enseña cada etiqueta de dieta o alérgeno.</summary>
public static class DietTagText
{
    public static readonly DietTag[] All = Enum.GetValues<DietTag>();

    /// <summary>El icono de las etiquetas que escribe el restaurante.</summary>
    public const string CustomIcon = "ti ti-tag";

    /// <summary>Las que el filtro ofrece.</summary>
    public static readonly DietTag[] Filterable =
    [
        DietTag.GlutenFree,
        DietTag.Vegan,
        DietTag.Vegetarian,
        DietTag.LactoseFree
    ];

    public static string Label(this DietTag tag) => tag switch
    {
        DietTag.GlutenFree => "Sin gluten",
        DietTag.Vegan => "Vegano",
        DietTag.Vegetarian => "Vegetariano",
        DietTag.LactoseFree => "Sin lactosa",
        DietTag.ContainsNuts => "Contiene nueces",
        _ => "Mariscos"
    };

    /// <summary>
    /// El color de la micro-pill.
    /// </summary>
    public static string BadgeClass(this DietTag tag) => tag switch
    {
        DietTag.GlutenFree => "bg-warning-transparent text-warning",
        DietTag.Vegan => "bg-success-transparent text-success",
        DietTag.Vegetarian => "bg-teal-transparent text-teal",
        DietTag.LactoseFree => "bg-info-transparent text-info",

        _ => "bg-danger-transparent text-danger"
    };

    public static string Icon(this DietTag tag) => tag switch
    {
        DietTag.GlutenFree => "ti ti-bread-off",
        DietTag.Vegan => "ti ti-plant-2",
        DietTag.Vegetarian => "ti ti-leaf",
        DietTag.LactoseFree => "ti ti-milk-off",
        DietTag.ContainsNuts => "ti ti-alert-triangle",
        _ => "ti ti-fish"
    };
}

/// <summary>Los días de la semana empezando en lunes.</summary>
public static class WeekDays
{
    public static readonly DayOfWeek[] MondayFirst =
    [
        DayOfWeek.Monday,
        DayOfWeek.Tuesday,
        DayOfWeek.Wednesday,
        DayOfWeek.Thursday,
        DayOfWeek.Friday,
        DayOfWeek.Saturday,
        DayOfWeek.Sunday
    ];

    /// <summary>La inicial del chip: «L M X J V S D».</summary>
    public static string Initial(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "L",
        DayOfWeek.Tuesday => "M",
        DayOfWeek.Wednesday => "X",
        DayOfWeek.Thursday => "J",
        DayOfWeek.Friday => "V",
        DayOfWeek.Saturday => "S",
        _ => "D"
    };

    public static string Name(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "lunes",
        DayOfWeek.Tuesday => "martes",
        DayOfWeek.Wednesday => "miércoles",
        DayOfWeek.Thursday => "jueves",
        DayOfWeek.Friday => "viernes",
        DayOfWeek.Saturday => "sábado",
        _ => "domingo"
    };

    /// <summary>«Todos los días», «L a V», o «L · X · V».</summary>
    public static string Describe(IReadOnlyList<DayOfWeek> days) => days.Count switch
    {
        0 => "Sin días",
        7 => "Todos los días",
        _ => string.Join(" · ", MondayFirst.Where(days.Contains).Select(Initial))
    };
}

/// <summary>Los cuatro indicadores de la cabecera.</summary>
public sealed record MenuKpis(
    int ActiveVenues,
    int TotalVenues,
    int CapacityPerSlot,
    int PublishedDishes,
    int SoldOutDishes,
    int VenuesWithPdf)
{
    public static MenuKpis Empty { get; } = new(0, 0, 0, 0, 0, 0);
}
