using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Restaurant.Menus.Models;

/// <summary>
/// Un centro de consumo, tal y como lo pinta la pantalla.
/// </summary>
/// <remarks>
/// <para>
/// <b>Se llama <c>Venue</c> y no <c>Restaurant</c> a propósito.</b> La entidad
/// EF ya se llama <c>Restaurant</c>, y esta solución ya tiene el problema de
/// dos tipos <c>Unit</c> con el mismo nombre y verdades distintas, anotado en
/// la bitácora. Un nombre distinto cuesta nada hoy y evita el alias
/// <c>E.Restaurant</c> / <c>MRest.Restaurant</c> el día que esta vista pase a
/// SQL.
/// </para>
/// <para>
/// <b>Esta vista es maqueta.</b> <c>restaurant.Restaurants</c> y
/// <c>restaurant.RestaurantSchedules</c> existen en la base, pero
/// <b>los platillos no tienen tabla</b>: no hay nada que leer para la carta.
/// Mientras eso siga así, el centro también se sirve del mock, porque partir
/// la pantalla —centros de SQL y carta de memoria— dejaría media pantalla
/// mintiendo y la otra media no.
/// </para>
/// </remarks>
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
    /// <remarks>
    /// <c>restaurant.RestaurantReservations</c> apunta aquí con
    /// <c>DeleteBehavior.Restrict</c>: un centro con reservas de mesa no se
    /// borra, se apaga. La pantalla lo dice en el botón en vez de dejar que
    /// lo descubra el error de SQL.
    /// </remarks>
    public bool CanDelete => !HasTableHistory;

    /// <summary>Los turnos en el orden en que transcurre el día.</summary>
    /// <remarks>
    /// No en el orden en que se dieron de alta: una fila que enseña «Cena ·
    /// Desayuno · Comida» obliga a leerla dos veces, y la tabla existe para
    /// mirarla de un vistazo.
    /// </remarks>
    public IReadOnlyList<VenueSchedule> OrderedSchedules =>
        [.. Schedules.OrderBy(s => s.Period).ThenBy(s => s.OpenTime)];

    public bool ServesPeriod(MealPeriod period) =>
        Schedules.Any(s => s.Period == period);
}

/// <summary>
/// Un turno: qué días y entre qué horas abre.
/// </summary>
/// <remarks>
/// <para>
/// <b>Los días son una lista y no una máscara de bits, y es deliberado.</b>
/// Esta solución ya tiene dos convenios incompatibles: <c>RateRule</c> pone el
/// lunes en el bit 0, y <c>restaurant.RestaurantSchedules</c> guarda un día
/// suelto con el convenio de .NET, donde el domingo es el 0. Hay pruebas
/// dedicadas —<c>RateRuleMaskMappingTests</c>— solo para el puente entre esos
/// dos. Un tercer convenio aquí sería el tercer puente.
/// </para>
/// <para>
/// Una fila de la base por día y turno; una fila de esta pantalla por turno,
/// con sus días dentro. Es la agrupación que pide la interfaz —siete chips y
/// un rango horario—, y la traducción es un <c>GroupBy</c> el día que se
/// conecte.
/// </para>
/// </remarks>
public sealed record VenueSchedule(
    MealPeriod Period,
    IReadOnlyList<DayOfWeek> Days,
    TimeOnly OpenTime,
    TimeOnly CloseTime)
{
    /// <summary>«18:30 – 23:00».</summary>
    /// <remarks>
    /// Con guion largo y espacios finos alrededor, no con un guion corto
    /// pegado: «18:30-23:00» se lee como un número partido.
    /// </remarks>
    public string Range =>
        $"{OpenTime:HH\\:mm} – {CloseTime:HH\\:mm}";

    /// <summary>El cierre va después de la apertura.</summary>
    /// <remarks>
    /// Sin cruzar la medianoche: ningún turno de este resort lo hace, y
    /// admitirlo obligaría a que todo lo que compare horas supiera de días.
    /// Si un día hace falta un after, entra como turno propio del día
    /// siguiente.
    /// </remarks>
    public bool IsValid => CloseTime > OpenTime;

    public bool OpensOn(DayOfWeek day) => Days.Contains(day);

    /// <summary>Abre todos los días.</summary>
    public bool IsEveryDay => Days.Count == 7;
}

/// <summary>Un platillo de la carta.</summary>
/// <remarks>
/// No tiene tabla todavía. Cuando la tenga, el precio cero y el «incluido en
/// estancia» tendrán que ser dos cosas distintas en el esquema: hoy se
/// deducen una de otra —ver <see cref="IsIncluded"/>—, y eso aguanta mientras
/// nadie quiera un platillo de cortesía que no sea del plan.
/// </remarks>
public sealed record Dish(
    Guid Id,
    Guid VenueId,
    string Name,
    string Description,
    DishCategory Category,
    decimal Price,
    IReadOnlyList<DietTag> Tags,
    string? PhotoUrl,
    bool IsAvailableToday)
{
    /// <summary>Va incluido en el plan en vez de cobrarse aparte.</summary>
    public bool IsIncluded => Price <= 0m;

    public bool HasPhoto => !string.IsNullOrWhiteSpace(PhotoUrl);

    /// <summary>Lo que se pinta en la columna del precio.</summary>
    public string PriceLabel => IsIncluded ? "Incluido en estancia" : Money.Format(Price);
}

/// <summary>Las categorías de la carta, en el orden en que se come.</summary>
/// <remarks>
/// El orden del enum es el de la carta impresa, no el alfabético: un desplegable
/// que empieza en «Bebidas» y acaba en «Postres» obliga a buscar, y la lista
/// siempre se recorre pensando en el menú.
/// </remarks>
public enum DishCategory
{
    Breakfast,
    Starters,
    MainCourses,
    Grill,
    Desserts,
    Drinks
}

/// <summary>
/// Dietas y alérgenos.
/// </summary>
/// <remarks>
/// <b>Mezcla dos cosas a propósito, y conviene saberlo.</b> «Vegano» es una
/// elección y «Mariscos» es un aviso que puede mandar a alguien al hospital.
/// Van juntas porque el huésped las lee en el mismo sitio de la carta, pero
/// los colores las separan: las dietas en verdes y azules, los alérgenos en
/// ámbar y rojo. Ver <see cref="DietTagText.BadgeClass"/>.
/// </remarks>
public enum DietTag
{
    GlutenFree,
    Vegan,
    Vegetarian,
    LactoseFree,
    ContainsNuts,
    Shellfish
}

/// <summary>Cómo se enseña cada categoría.</summary>
public static class DishCategoryText
{
    public static readonly DishCategory[] All = Enum.GetValues<DishCategory>();

    public static string Label(this DishCategory category) => category switch
    {
        DishCategory.Breakfast => "Desayunos",
        DishCategory.Starters => "Entradas",
        DishCategory.MainCourses => "Platos fuertes",
        DishCategory.Grill => "Brasas",
        DishCategory.Desserts => "Postres",
        _ => "Bebidas y mixología"
    };
}

/// <summary>Cómo se enseña cada etiqueta de dieta o alérgeno.</summary>
/// <remarks>
/// Etiqueta y color en el mismo sitio, como <c>GuestKindText</c>: repartirlos
/// por los componentes garantiza que un día la carta y el modal pinten
/// distinto el mismo alérgeno.
/// </remarks>
public static class DietTagText
{
    public static readonly DietTag[] All = Enum.GetValues<DietTag>();

    /// <summary>Las que el filtro ofrece.</summary>
    /// <remarks>
    /// Solo las cuatro dietas. Los dos alérgenos se enseñan en la fila pero no
    /// se filtran: quien busca «sin nueces» no quiere los platillos
    /// <b>con</b> nueces, y un filtro que devuelve justo lo contrario de lo que
    /// parece es peor que no tenerlo. El día que haga falta, es un filtro de
    /// exclusión y lleva su propio texto.
    /// </remarks>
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
    /// <remarks>
    /// <b><c>bg-secondary</c> no aparece aquí</b>: suena neutro y en este tema
    /// es naranja. Y tampoco <c>bg-light-transparent</c>, que fija el color del
    /// texto a uno casi blanco y solo lo devuelve en <c>:hover</c> —la lista de
    /// invitados se quedó con el título invisible por eso—.
    /// </remarks>
    public static string BadgeClass(this DietTag tag) => tag switch
    {
        DietTag.GlutenFree => "bg-warning-transparent text-warning",
        DietTag.Vegan => "bg-success-transparent text-success",
        DietTag.Vegetarian => "bg-teal-transparent text-teal",
        DietTag.LactoseFree => "bg-info-transparent text-info",

        // Los dos alérgenos en rojo: no son una preferencia.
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

/// <summary>Cómo se enseña cada turno.</summary>
public static class MealPeriodText
{
    public static readonly MealPeriod[] All = Enum.GetValues<MealPeriod>();

    public static string Label(this MealPeriod period) => period switch
    {
        MealPeriod.Breakfast => "Desayuno",
        MealPeriod.Lunch => "Comida",
        _ => "Cena"
    };

    public static string BadgeClass(this MealPeriod period) => period switch
    {
        MealPeriod.Breakfast => "bg-warning-transparent text-warning",
        MealPeriod.Lunch => "bg-info-transparent text-info",
        _ => "bg-primary-transparent text-primary"
    };

    public static string Icon(this MealPeriod period) => period switch
    {
        MealPeriod.Breakfast => "ti ti-sunrise",
        MealPeriod.Lunch => "ti ti-sun",
        _ => "ti ti-moon"
    };
}

/// <summary>Los días de la semana empezando en lunes.</summary>
/// <remarks>
/// <b>No es el orden de <see cref="DayOfWeek"/>, que empieza en domingo.</b>
/// La agenda del resort ya tuvo ese fallo y tiene una prueba dedicada por él.
/// Aquí se escribe una sola vez y lo usan los chips del modal y la tabla.
/// </remarks>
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
    /// <remarks>
    /// El miércoles es «X» y no «M», que ya es el martes. Es la convención de
    /// toda la vida en castellano y la que usa el resto del panel.
    /// </remarks>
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
/// <remarks>
/// Hablan del catálogo entero y no de lo que el filtro deja ver, como en las
/// demás vistas: un indicador que cambiara al teclear en el buscador sería un
/// recuento de la tabla.
/// </remarks>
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
