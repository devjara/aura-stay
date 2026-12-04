using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;

namespace AuraStay.Web.Common.Persistence.Seed;

/// <summary>
/// Los cuatro restaurantes de la semilla, con sus turnos y su carta.
/// </summary>
/// <remarks>
/// <para>
/// Son los datos que vivían en <c>MenuMockService</c>, traídos a un sitio que
/// no es un servicio: los escribe <see cref="DatabaseSeeder"/> en
/// <c>restaurant.*</c> y las pruebas los usan como catálogo en memoria. Un
/// solo origen, para que lo sembrado y lo probado no se separen.
/// </para>
/// <para>
/// <b>Los ids son fijos</b>, también los de los platillos. Un pedido de
/// Atención al huésped guarda la clave <c>dish:{id}</c>; con ids al azar
/// cambiaría en cada base nueva.
/// </para>
/// </remarks>
public static class RestaurantSeed
{
    private static TimeOnly At(int hour, int minute) => new(hour, minute);

    private static readonly DayOfWeek[] EveryDay = WeekDays.MondayFirst;

    private static readonly DayOfWeek[] WednesdayToSunday =
        [DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    public static readonly Guid BrasaId = Guid.Parse("b1a5a000-0000-4000-8000-000000000001");
    public static readonly Guid OlivoId = Guid.Parse("b1a5a000-0000-4000-8000-000000000002");
    public static readonly Guid KojiId = Guid.Parse("b1a5a000-0000-4000-8000-000000000003");
    public static readonly Guid AlbaId = Guid.Parse("b1a5a000-0000-4000-8000-000000000004");

    public static readonly IReadOnlyList<Venue> Venues =
    [
        new(BrasaId, "Brasa & Mar", "Parrilla y Mar", "Resort Elegante", 48, "/assets/menus/brasa-y-mar.pdf", true,
            [
                new VenueSchedule(MealPeriod.Lunch, EveryDay, At(13, 0), At(16, 30)),
                new VenueSchedule(MealPeriod.Dinner, EveryDay, At(18, 30), At(23, 0))
            ],
            HasTableHistory: false),

        new(OlivoId, "Olivo", "Mediterránea", "Casual Elegante", 36, "/assets/menus/olivo.pdf", true,
            [
                new VenueSchedule(MealPeriod.Lunch, EveryDay, At(13, 30), At(17, 0)),
                new VenueSchedule(MealPeriod.Dinner, WednesdayToSunday, At(19, 0), At(23, 30))
            ],
            HasTableHistory: false),

        // Solo cena y cerrado lunes y martes: es el de plazas contadas.
        new(KojiId, "Kōji", "Alta Cocina Asiática", "Resort Elegante", 24, "/assets/menus/koji.pdf", true,
            [new VenueSchedule(MealPeriod.Dinner, WednesdayToSunday, At(19, 30), At(23, 0))],
            HasTableHistory: false),

        new(AlbaId, "Terraza Alba", "Desayunos y Panadería", "Casual", 60, "/assets/menus/terraza-alba.pdf", true,
            [
                new VenueSchedule(MealPeriod.Breakfast, EveryDay, At(7, 0), At(11, 30)),
                new VenueSchedule(MealPeriod.Lunch, EveryDay, At(12, 30), At(17, 30))
            ],
            HasTableHistory: false)
    ];

    /// <summary>La carta: 44 platillos, con ids fijos derivados de su posición.</summary>
    public static readonly IReadOnlyList<Dish> Dishes = BuildDishes();

    private static IReadOnlyList<Dish> BuildDishes()
    {
        (Guid Venue, DishCategory Category, string Name, string Description,
         decimal Price, DietTag[] Tags, bool Available)[] plan =
        [
            // ── Brasa & Mar · 14 ──
            (BrasaId, DishCategory.Starters, "Ostiones de Baja",
             "Media docena sobre hielo, mignonette de limón y chile serrano.",
             480m, [DietTag.GlutenFree, DietTag.Shellfish], true),
            (BrasaId, DishCategory.Starters, "Aguachile de camarón",
             "Camarón crudo curtido en limón, pepino y chiltepín.",
             390m, [DietTag.GlutenFree, DietTag.LactoseFree, DietTag.Shellfish], true),
            (BrasaId, DishCategory.Starters, "Tostada de atún",
             "Atún aleta azul, aguacate y chipotle sobre tostada de maíz.",
             310m, [DietTag.LactoseFree], true),
            (BrasaId, DishCategory.Starters, "Guacamole a la mesa",
             "Preparado al momento con totopos de maíz azul.",
             0m, [DietTag.Vegan, DietTag.GlutenFree], true),
            (BrasaId, DishCategory.Grill, "Pulpo a las brasas",
             "Pulpo del Pacífico, puré de papa ahumado y aceite de pimentón.",
             620m, [DietTag.GlutenFree, DietTag.Shellfish], true),
            (BrasaId, DishCategory.Grill, "Rib eye 400 g",
             "Maduración 30 días, sal de Colima y chimichurri de la casa.",
             890m, [DietTag.GlutenFree], true),
            (BrasaId, DishCategory.Grill, "Pesca del día a la sal",
             "Entera, con hierbas del huerto. Para dos personas.",
             1_150m, [DietTag.GlutenFree, DietTag.LactoseFree], false),
            (BrasaId, DishCategory.Grill, "Verduras del huerto al carbón",
             "Esparragos, calabaza y elote con alioli de cilantro.",
             280m, [DietTag.Vegetarian, DietTag.GlutenFree], true),
            (BrasaId, DishCategory.MainCourses, "Arroz caldoso de mariscos",
             "Camarón, almeja y pulpo en fondo de pescado de roca.",
             740m, [DietTag.Shellfish, DietTag.LactoseFree], true),
            (BrasaId, DishCategory.MainCourses, "Short rib braseado",
             "Ocho horas al vacío, puré de camote y jugo de su cocción.",
             790m, [], true),
            (BrasaId, DishCategory.Desserts, "Pastel de elote tibio",
             "Con nieve de vainilla de Papantla.",
             190m, [DietTag.Vegetarian], true),
            (BrasaId, DishCategory.Desserts, "Tarta de nuez pecana",
             "Con cajeta quemada y crema batida.",
             210m, [DietTag.Vegetarian, DietTag.ContainsNuts], true),
            (BrasaId, DishCategory.Drinks, "Margarita de tamarindo",
             "Tequila reposado, tamarindo natural y sal de gusano.",
             260m, [DietTag.Vegan, DietTag.GlutenFree], true),
            (BrasaId, DishCategory.Drinks, "Agua de pepino y menta",
             "Del día, sin azúcar añadida.",
             0m, [DietTag.Vegan, DietTag.GlutenFree], true),

            // ── Olivo · 10 ──
            (OlivoId, DishCategory.Starters, "Burrata de Puglia",
             "Con tomate confitado, albahaca y aceite de oliva virgen extra.",
             340m, [DietTag.Vegetarian], true),
            (OlivoId, DishCategory.Starters, "Hummus de la casa",
             "Garbanzo, tahini y pan plano recién hecho.",
             220m, [DietTag.Vegan, DietTag.ContainsNuts], true),
            (OlivoId, DishCategory.Starters, "Boquerones en vinagre",
             "Con pimiento asado y pan de cristal.",
             260m, [DietTag.LactoseFree], true),
            (OlivoId, DishCategory.MainCourses, "Risotto de hongos",
             "Arroz carnaroli, porcini y parmesano de 24 meses.",
             520m, [DietTag.Vegetarian, DietTag.GlutenFree], true),
            (OlivoId, DishCategory.MainCourses, "Cordero a la brasa",
             "Costillar con romero, ajo asado y patata panadera.",
             830m, [DietTag.GlutenFree], true),
            (OlivoId, DishCategory.MainCourses, "Linguini al limone",
             "Pasta fresca, mantequilla de limón amalfitano y albahaca.",
             460m, [DietTag.Vegetarian], false),
            (OlivoId, DishCategory.MainCourses, "Lubina a la plancha",
             "Con pisto de verduras y aceite de hierbas.",
             690m, [DietTag.GlutenFree, DietTag.LactoseFree], true),
            (OlivoId, DishCategory.Desserts, "Tiramisú clásico",
             "Mascarpone, café espresso y cacao amargo.",
             195m, [DietTag.Vegetarian], true),
            (OlivoId, DishCategory.Desserts, "Sorbete de limón y albahaca",
             "Hecho en casa, sin lácteos.",
             150m, [DietTag.Vegan, DietTag.GlutenFree, DietTag.LactoseFree], true),
            (OlivoId, DishCategory.Drinks, "Spritz de la casa",
             "Aperitivo italiano, cava y naranja sanguina.",
             240m, [DietTag.Vegan], true),

            // ── Kōji · 9 ──
            (KojiId, DishCategory.Starters, "Edamame con sal de yuzu",
             "Al vapor, con cítrico japonés y escamas de sal.",
             0m, [DietTag.Vegan, DietTag.GlutenFree], true),
            (KojiId, DishCategory.Starters, "Sashimi de hamachi",
             "Cinco cortes con ponzu de jalapeño.",
             520m, [DietTag.LactoseFree], true),
            (KojiId, DishCategory.Starters, "Gyozas de cerdo kurobuta",
             "Cinco piezas selladas, con vinagre negro.",
             330m, [], true),
            (KojiId, DishCategory.MainCourses, "Black cod en miso",
             "Marinado 72 horas, hoja de shiso y jengibre encurtido.",
             980m, [DietTag.LactoseFree], true),
            (KojiId, DishCategory.MainCourses, "Ramen tonkotsu",
             "Caldo de doce horas, chashu y huevo marinado.",
             420m, [DietTag.ContainsNuts], true),
            (KojiId, DishCategory.MainCourses, "Berenjena nasu dengaku",
             "Glaseada en miso dulce y ajonjolí tostado.",
             290m, [DietTag.Vegan, DietTag.LactoseFree], true),
            (KojiId, DishCategory.MainCourses, "Omakase de nigiri",
             "Doce piezas a elección del chef. Bajo disponibilidad del día.",
             1_480m, [DietTag.Shellfish, DietTag.LactoseFree], false),
            (KojiId, DishCategory.Desserts, "Mochi de té matcha",
             "Tres piezas con helado artesanal.",
             180m, [DietTag.Vegetarian, DietTag.GlutenFree], true),
            (KojiId, DishCategory.Drinks, "Sake junmai, copa",
             "Servido frío, de arroz pulido al 60 %.",
             290m, [DietTag.Vegan, DietTag.GlutenFree], true),

            // ── Terraza Alba · 11 ──
            (AlbaId, DishCategory.Breakfast, "Buffet de desayuno",
             "Fruta, panadería, estación de huevos y zumos naturales.",
             0m, [], true),
            (AlbaId, DishCategory.Breakfast, "Chilaquiles verdes",
             "Con pollo deshebrado, crema y queso fresco.",
             240m, [DietTag.Vegetarian, DietTag.GlutenFree], true),
            (AlbaId, DishCategory.Breakfast, "Huevos rancheros",
             "Sobre tortilla de maíz, salsa de la casa y frijol refrito.",
             220m, [DietTag.Vegetarian, DietTag.GlutenFree], true),
            (AlbaId, DishCategory.Breakfast, "Avena con fruta de temporada",
             "Cocida en leche de almendra, miel y semillas.",
             160m, [DietTag.Vegan, DietTag.ContainsNuts, DietTag.LactoseFree], true),
            (AlbaId, DishCategory.Breakfast, "Pan de masa madre y aguacate",
             "Con tomate, aceite de oliva y chile en polvo.",
             210m, [DietTag.Vegan], true),
            (AlbaId, DishCategory.Breakfast, "Hot cakes de la casa",
             "Con mantequilla de maple y nuez caramelizada.",
             200m, [DietTag.Vegetarian, DietTag.ContainsNuts], true),
            (AlbaId, DishCategory.Starters, "Ensalada de quinoa",
             "Con jitomate deshidratado, pepino y vinagreta de limón.",
             230m, [DietTag.Vegan, DietTag.GlutenFree, DietTag.LactoseFree], true),
            (AlbaId, DishCategory.MainCourses, "Club sándwich del resort",
             "Pollo, tocino, huevo y papas a la francesa.",
             280m, [], true),
            (AlbaId, DishCategory.MainCourses, "Poke de atún",
             "Arroz de sushi, mango, aguacate y aderezo de ajonjolí.",
             340m, [DietTag.LactoseFree, DietTag.ContainsNuts], true),
            (AlbaId, DishCategory.Desserts, "Concha de vainilla",
             "Recién salida del horno, con café de olla.",
             0m, [DietTag.Vegetarian], true),
            (AlbaId, DishCategory.Drinks, "Jugo verde",
             "Nopal, piña, apio y jengibre.",
             110m, [DietTag.Vegan, DietTag.GlutenFree], true)
        ];

        return
        [
            .. plan.Select((p, i) => new Dish(
                Guid.Parse($"d15a0000-0000-4000-8000-{i + 1:D12}"),
                p.Venue,
                p.Name,
                p.Description,
                p.Category,
                p.Price,
                p.Tags,
                PhotoUrl: null,
                IsAvailableToday: p.Available))
        ];
    }

    /// <summary>
    /// Una reserva de mesa de la semilla, con el día relativo a la fecha de sembrar.
    /// </summary>
    public sealed record SeedTable(
        Guid VenueId, int DayOffset, int Hour, int Minute, int Party,
        string Name, string? Phone, string? Email, string? Notes, TableStatus Status);

    /// <summary>
    /// La agenda de ejemplo: ayer, hoy y mañana respecto al día en que se siembra.
    /// </summary>
    /// <remarks>
    /// Kōji abre de miércoles a domingo: el sembrador lleva sus reservas al
    /// primer día que abra desde el de sembrar. Las horas son las que ofrece
    /// cada turno; la que no encaje se descarta en vez de dejar una reserva en
    /// un horario que no existe.
    /// </remarks>
    public static readonly IReadOnlyList<SeedTable> Tables =
    [
        new(BrasaId, 0, 18, 30, 2, "Mariana Peralta", "5255 2211 0044", "mariana.peralta@gmail.com", null, TableStatus.Seated),
        new(BrasaId, 0, 18, 30, 4, "Familia Rangel", "5255 8800 1177", null, "Alergia a mariscos · Sin gluten", TableStatus.Seated),
        new(BrasaId, 0, 19, 30, 6, "Grupo Arena", "5255 9080 7060", "eventos@grupoarena.mx", "Celebración / Aniversario", TableStatus.Confirmed),
        new(BrasaId, 0, 19, 30, 2, "Luis Carranza", "5255 3344 9900", null, null, TableStatus.Confirmed),
        new(BrasaId, 0, 20, 30, 8, "Cena de egresados", "5255 1212 3434", null, "Vegetariano · Sin lactosa", TableStatus.Pending),
        new(BrasaId, 0, 20, 30, 3, "Paola Núñez", null, "paola.nunez@outlook.com", null, TableStatus.Pending),
        new(BrasaId, 0, 21, 30, 2, "Rodrigo Elizalde", "5255 7766 5544", null, null, TableStatus.Cancelled),
        new(BrasaId, 0, 13, 0, 4, "Comida Zepeda", "5255 1414 2525", null, null, TableStatus.Confirmed),
        new(OlivoId, 0, 13, 30, 4, "Andrea Molina", "5255 6655 4433", "andrea.molina@gmail.com", "Vegano", TableStatus.Seated),
        new(OlivoId, 0, 14, 30, 2, "Gabriel Sandoval", "5255 2020 3030", null, null, TableStatus.Confirmed),
        new(OlivoId, 0, 15, 30, 5, "Mesa de trabajo Tech Nova", "5255 4545 6767", "d.ortega@technova.mx", "Sin gluten", TableStatus.Confirmed),
        new(AlbaId, 0, 7, 0, 2, "Elena Vidal", "5255 1010 2020", null, null, TableStatus.Seated),
        new(AlbaId, 0, 8, 0, 3, "Familia Lozano", "5255 3131 4141", null, "Alergia a nueces", TableStatus.Seated),
        new(AlbaId, 0, 9, 0, 2, "Tomás Iriarte", null, "tomas.iriarte@proton.me", null, TableStatus.NoShow),
        new(AlbaId, 0, 12, 30, 4, "Sofía Bermúdez", "5255 5151 6161", null, null, TableStatus.Confirmed),
        new(KojiId, 0, 19, 30, 2, "Renata Quiroga", "5255 7878 8989", "renata.q@gmail.com", "Sin lactosa", TableStatus.Confirmed),
        new(KojiId, 0, 20, 30, 4, "Aniversario Beltrán", "5255 9393 1212", null, "Celebración / Aniversario · Alergia a mariscos", TableStatus.Confirmed),
        new(KojiId, 0, 20, 30, 2, "Iván Prado", "5255 6464 7373", null, null, TableStatus.Pending),
        new(KojiId, 0, 21, 30, 2, "Natalia Esparza", "5255 8181 9292", null, null, TableStatus.Pending),
        new(BrasaId, -1, 19, 30, 4, "Claudia Reyna", "5255 1133 5577", null, null, TableStatus.Seated),
        new(BrasaId, -1, 20, 30, 2, "Emilio Vargas", "5255 2244 6688", null, null, TableStatus.NoShow),
        new(OlivoId, 1, 14, 30, 6, "Comida de cierre Grupo Arena", "5255 9080 7060", "eventos@grupoarena.mx", "Vegetariano", TableStatus.Confirmed),
        new(AlbaId, 1, 8, 0, 4, "Familia Lozano", "5255 3131 4141", null, "Alergia a nueces", TableStatus.Pending)
    ];
}
