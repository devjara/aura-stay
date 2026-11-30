using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;

namespace AuraStay.Web.Features.Restaurant.Menus.Services;

/// <summary>
/// Los centros de consumo y su carta, en memoria.
/// </summary>
/// <remarks>
/// <para>
/// <b>Por qué es un mock y no EF.</b> <c>restaurant.Restaurants</c> y
/// <c>restaurant.RestaurantSchedules</c> ya existen en la base, pero
/// <b>los platillos no tienen tabla</b>. La mitad de esta pantalla —la carta
/// digital, que es la mitad grande— no tiene de dónde leer. Servir los centros
/// desde SQL y la carta desde memoria dejaría una pantalla donde apagar un
/// restaurante persiste y agotar un platillo no, sin nada que lo distinga a la
/// vista. Hasta que la carta tenga su tabla, las dos pestañas mienten igual.
/// </para>
/// <para>
/// <b>Scoped, una copia por circuito</b>, como los otros mocks: cada pestaña
/// del navegador tiene su propia copia y los cambios de una no se ven en la
/// otra. Es lo que hay que recordar al verificar.
/// </para>
/// <para>
/// <b>Nada de fechas relativas a hoy.</b> El mock de reservas regenera sus
/// fechas en cada arranque y por eso Disponibilidad y Reservaciones enseñan
/// calendarios distintos, que es un pendiente anotado en la bitácora. Aquí los
/// horarios son horas del día y los agotados están escritos a mano, así que la
/// pantalla enseña lo mismo el lunes que en marzo.
/// </para>
/// <para>
/// Firma <c>async</c> aunque no haya E/S, como el resto de los mocks: el día
/// que esto pase a EF, los componentes no se enteran.
/// </para>
/// </remarks>
public sealed class MenuMockService
{
    private readonly List<Venue> _venues;
    private readonly List<Dish> _dishes;

    public MenuMockService()
    {
        _venues = [.. SeedVenues()];
        _dishes = [.. SeedDishes(_venues)];
    }

    // ───────────────────────── Lectura ─────────────────────────

    public Task<IReadOnlyList<Venue>> VenuesAsync() =>
        Task.FromResult<IReadOnlyList<Venue>>([.. _venues.OrderBy(v => v.Name)]);

    public Task<IReadOnlyList<Dish>> DishesAsync(Guid venueId) =>
        Task.FromResult<IReadOnlyList<Dish>>(
        [
            .. _dishes
                .Where(d => d.VenueId == venueId)
                .OrderBy(d => d.Category)
                .ThenBy(d => d.Name)
        ]);

    /// <summary>
    /// Los cuatro indicadores.
    /// </summary>
    /// <remarks>
    /// La capacidad suma <b>solo los centros activos</b>: un restaurante
    /// apagado no sienta a nadie, y contarlo daría una cifra que no se puede
    /// vender. Los platillos, en cambio, se cuentan de la carta entera, porque
    /// la carta de un centro apagado sigue existiendo y hay que poder editarla.
    /// </remarks>
    public Task<MenuKpis> KpisAsync() =>
        Task.FromResult(new MenuKpis(
            ActiveVenues: _venues.Count(v => v.IsActive),
            TotalVenues: _venues.Count,
            CapacityPerSlot: _venues.Where(v => v.IsActive).Sum(v => v.MaxCapacityPerSlot),
            PublishedDishes: _dishes.Count,
            SoldOutDishes: _dishes.Count(d => !d.IsAvailableToday),
            VenuesWithPdf: _venues.Count(v => v.HasMenuPdf)));

    // ───────────────────────── Centros ─────────────────────────

    /// <summary>Devuelve el error, o <c>null</c> si entró.</summary>
    public Task<string?> SaveVenueAsync(Venue venue)
    {
        if (string.IsNullOrWhiteSpace(venue.Name))
            return Task.FromResult<string?>("El restaurante necesita un nombre.");

        if (venue.MaxCapacityPerSlot < 1)
            return Task.FromResult<string?>("La capacidad por turno tiene que ser de al menos un comensal.");

        if (venue.Schedules.Count == 0)
            return Task.FromResult<string?>("Añade al menos un turno con su horario.");

        if (venue.Schedules.FirstOrDefault(s => !s.IsValid) is { } broken)
            return Task.FromResult<string?>(
                $"En el turno de {broken.Period.Label().ToLowerInvariant()}, la hora de cierre tiene que ser posterior a la de apertura.");

        if (venue.Schedules.FirstOrDefault(s => s.Days.Count == 0) is { } dayless)
            return Task.FromResult<string?>(
                $"El turno de {dayless.Period.Label().ToLowerInvariant()} no tiene ningún día marcado.");

        // Dos turnos del mismo periodo se pisarían en la fila de la tabla y en
        // la carta: el huésped vería dos horarios de cena sin saber cuál vale.
        var repeated = venue.Schedules
            .GroupBy(s => s.Period)
            .FirstOrDefault(g => g.Count() > 1);

        if (repeated is not null)
            return Task.FromResult<string?>(
                $"Hay dos turnos de {repeated.Key.Label().ToLowerInvariant()}. Junta sus días en uno solo.");

        var clash = _venues.FirstOrDefault(v =>
            v.Id != venue.Id
            && v.Name.Equals(venue.Name, StringComparison.OrdinalIgnoreCase));

        if (clash is not null)
            return Task.FromResult<string?>($"Ya hay un restaurante llamado «{clash.Name}».");

        var index = _venues.FindIndex(v => v.Id == venue.Id);

        if (index >= 0)
        {
            _venues[index] = venue;
        }
        else
        {
            _venues.Add(venue);
        }

        return Task.FromResult<string?>(null);
    }

    public Task<string?> ToggleVenueAsync(Guid venueId, bool active)
    {
        var index = _venues.FindIndex(v => v.Id == venueId);

        if (index < 0)
            return Task.FromResult<string?>("Ese restaurante ya no está en la lista.");

        _venues[index] = _venues[index] with { IsActive = active };
        return Task.FromResult<string?>(null);
    }

    /// <summary>
    /// Borra el centro y su carta.
    /// </summary>
    /// <remarks>
    /// Respeta el <c>DeleteBehavior.Restrict</c> que la base tendrá: un centro
    /// con reservas de mesa no se borra. La pantalla ya deshabilita el botón,
    /// pero la comprobación se repite aquí porque un botón deshabilitado no es
    /// una regla.
    /// </remarks>
    public Task<string?> DeleteVenueAsync(Guid venueId)
    {
        var venue = _venues.FirstOrDefault(v => v.Id == venueId);

        if (venue is null)
            return Task.FromResult<string?>("Ese restaurante ya no está en la lista.");

        if (!venue.CanDelete)
            return Task.FromResult<string?>(
                $"«{venue.Name}» tiene reservas de mesa registradas. Desactívalo en lugar de borrarlo.");

        _venues.Remove(venue);
        _dishes.RemoveAll(d => d.VenueId == venueId);

        return Task.FromResult<string?>(null);
    }

    // ───────────────────────── Platillos ─────────────────────────

    public Task<string?> SaveDishAsync(Dish dish)
    {
        if (string.IsNullOrWhiteSpace(dish.Name))
            return Task.FromResult<string?>("El platillo necesita un nombre.");

        if (dish.Price < 0m)
            return Task.FromResult<string?>("El precio no puede ser negativo.");

        if (_venues.All(v => v.Id != dish.VenueId))
            return Task.FromResult<string?>("Ese restaurante ya no está en la lista.");

        var clash = _dishes.FirstOrDefault(d =>
            d.Id != dish.Id
            && d.VenueId == dish.VenueId
            && d.Name.Equals(dish.Name, StringComparison.OrdinalIgnoreCase));

        if (clash is not null)
            return Task.FromResult<string?>($"Ese restaurante ya tiene un platillo llamado «{clash.Name}».");

        var index = _dishes.FindIndex(d => d.Id == dish.Id);

        if (index >= 0)
        {
            _dishes[index] = dish;
        }
        else
        {
            _dishes.Add(dish);
        }

        return Task.FromResult<string?>(null);
    }

    public Task<string?> ToggleDishAsync(Guid dishId, bool available)
    {
        var index = _dishes.FindIndex(d => d.Id == dishId);

        if (index < 0)
            return Task.FromResult<string?>("Ese platillo ya no está en la carta.");

        _dishes[index] = _dishes[index] with { IsAvailableToday = available };
        return Task.FromResult<string?>(null);
    }

    /// <summary>
    /// Duplica un platillo.
    /// </summary>
    /// <remarks>
    /// <b>La copia entra agotada</b>, no disponible. Se duplica para escribir
    /// una variante —el mismo pescado a la sal—, y publicarla en la carta del
    /// huésped antes de haberla terminado de editar es el fallo que se paga
    /// con una comanda de algo que no existe.
    /// </remarks>
    public Task<string?> DuplicateDishAsync(Guid dishId)
    {
        var original = _dishes.FirstOrDefault(d => d.Id == dishId);

        if (original is null)
            return Task.FromResult<string?>("Ese platillo ya no está en la carta.");

        var name = NextCopyName(original);

        _dishes.Add(original with
        {
            Id = Guid.NewGuid(),
            Name = name,
            IsAvailableToday = false
        });

        return Task.FromResult<string?>(null);
    }

    public Task<string?> DeleteDishAsync(Guid dishId)
    {
        var dish = _dishes.FirstOrDefault(d => d.Id == dishId);

        if (dish is null)
            return Task.FromResult<string?>("Ese platillo ya no está en la carta.");

        _dishes.Remove(dish);
        return Task.FromResult<string?>(null);
    }

    /// <summary>«Pulpo a la brasa (copia 2)» si la copia 1 ya existe.</summary>
    /// <remarks>
    /// Sin esto, duplicar dos veces chocaría contra la validación de nombre
    /// repetido y el segundo clic parecería no hacer nada.
    /// </remarks>
    private string NextCopyName(Dish original)
    {
        var siblings = _dishes.Where(d => d.VenueId == original.VenueId).ToList();

        var candidate = $"{original.Name} (copia)";
        var n = 2;

        while (siblings.Any(d => d.Name.Equals(candidate, StringComparison.OrdinalIgnoreCase)))
        {
            candidate = $"{original.Name} (copia {n})";
            n++;
        }

        return candidate;
    }

    // ───────────────────────── La semilla ─────────────────────────

    private static TimeOnly At(int hour, int minute) => new(hour, minute);

    private static readonly DayOfWeek[] EveryDay = WeekDays.MondayFirst;

    private static IEnumerable<Venue> SeedVenues()
    {
        yield return new Venue(
            Guid.Parse("b1a5a000-0000-4000-8000-000000000001"),
            "Brasa & Mar",
            "Parrilla y Mar",
            "Resort Elegante",
            48,
            "/assets/menus/brasa-y-mar.pdf",
            IsActive: true,
            Schedules:
            [
                new VenueSchedule(MealPeriod.Lunch, EveryDay, At(13, 0), At(16, 30)),
                new VenueSchedule(MealPeriod.Dinner, EveryDay, At(18, 30), At(23, 0))
            ],
            // Es el que más reservas de mesa tiene: no se puede borrar.
            HasTableHistory: true);

        yield return new Venue(
            Guid.Parse("b1a5a000-0000-4000-8000-000000000002"),
            "Olivo",
            "Mediterránea",
            "Casual Elegante",
            36,
            "/assets/menus/olivo.pdf",
            IsActive: true,
            Schedules:
            [
                new VenueSchedule(MealPeriod.Lunch, EveryDay, At(13, 30), At(17, 0)),
                new VenueSchedule(
                    MealPeriod.Dinner,
                    [DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday,
                     DayOfWeek.Saturday, DayOfWeek.Sunday],
                    At(19, 0),
                    At(23, 30))
            ],
            HasTableHistory: true);

        yield return new Venue(
            Guid.Parse("b1a5a000-0000-4000-8000-000000000003"),
            "Kōji",
            "Alta Cocina Asiática",
            "Resort Elegante",
            24,
            "/assets/menus/koji.pdf",
            IsActive: true,
            Schedules:
            [
                // Solo cena y cerrado lunes y martes: es el de plazas contadas.
                new VenueSchedule(
                    MealPeriod.Dinner,
                    [DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday,
                     DayOfWeek.Saturday, DayOfWeek.Sunday],
                    At(19, 30),
                    At(23, 0))
            ],
            HasTableHistory: false);

        yield return new Venue(
            Guid.Parse("b1a5a000-0000-4000-8000-000000000004"),
            "Terraza Alba",
            "Desayunos y Panadería",
            "Casual",
            60,
            "/assets/menus/terraza-alba.pdf",
            IsActive: true,
            Schedules:
            [
                new VenueSchedule(MealPeriod.Breakfast, EveryDay, At(7, 0), At(11, 30)),
                new VenueSchedule(MealPeriod.Lunch, EveryDay, At(12, 30), At(17, 30))
            ],
            HasTableHistory: false);
    }

    private static IEnumerable<Dish> SeedDishes(IReadOnlyList<Venue> venues)
    {
        var brasa = venues[0].Id;
        var olivo = venues[1].Id;
        var koji = venues[2].Id;
        var alba = venues[3].Id;

        // (restaurante, categoría, nombre, descripción, precio, etiquetas, disponible)
        (Guid Venue, DishCategory Category, string Name, string Description,
         decimal Price, DietTag[] Tags, bool Available)[] plan =
        [
            // ── Brasa & Mar · 14 ──
            (brasa, DishCategory.Starters, "Ostiones de Baja",
             "Media docena sobre hielo, mignonette de limón y chile serrano.",
             480m, [DietTag.GlutenFree, DietTag.Shellfish], true),

            (brasa, DishCategory.Starters, "Aguachile de camarón",
             "Camarón crudo curtido en limón, pepino y chiltepín.",
             390m, [DietTag.GlutenFree, DietTag.LactoseFree, DietTag.Shellfish], true),

            (brasa, DishCategory.Starters, "Tostada de atún",
             "Atún aleta azul, aguacate y chipotle sobre tostada de maíz.",
             310m, [DietTag.LactoseFree], true),

            (brasa, DishCategory.Starters, "Guacamole a la mesa",
             "Preparado al momento con totopos de maíz azul.",
             0m, [DietTag.Vegan, DietTag.GlutenFree], true),

            (brasa, DishCategory.Grill, "Pulpo a las brasas",
             "Pulpo del Pacífico, puré de papa ahumado y aceite de pimentón.",
             620m, [DietTag.GlutenFree, DietTag.Shellfish], true),

            (brasa, DishCategory.Grill, "Rib eye 400 g",
             "Maduración 30 días, sal de Colima y chimichurri de la casa.",
             890m, [DietTag.GlutenFree], true),

            (brasa, DishCategory.Grill, "Pesca del día a la sal",
             "Entera, con hierbas del huerto. Para dos personas.",
             1_150m, [DietTag.GlutenFree, DietTag.LactoseFree], false),

            (brasa, DishCategory.Grill, "Verduras del huerto al carbón",
             "Esparragos, calabaza y elote con alioli de cilantro.",
             280m, [DietTag.Vegetarian, DietTag.GlutenFree], true),

            (brasa, DishCategory.MainCourses, "Arroz caldoso de mariscos",
             "Camarón, almeja y pulpo en fondo de pescado de roca.",
             740m, [DietTag.Shellfish, DietTag.LactoseFree], true),

            (brasa, DishCategory.MainCourses, "Short rib braseado",
             "Ocho horas al vacío, puré de camote y jugo de su cocción.",
             790m, [], true),

            (brasa, DishCategory.Desserts, "Pastel de elote tibio",
             "Con nieve de vainilla de Papantla.",
             190m, [DietTag.Vegetarian], true),

            (brasa, DishCategory.Desserts, "Tarta de nuez pecana",
             "Con cajeta quemada y crema batida.",
             210m, [DietTag.Vegetarian, DietTag.ContainsNuts], true),

            (brasa, DishCategory.Drinks, "Margarita de tamarindo",
             "Tequila reposado, tamarindo natural y sal de gusano.",
             260m, [DietTag.Vegan, DietTag.GlutenFree], true),

            (brasa, DishCategory.Drinks, "Agua de pepino y menta",
             "Del día, sin azúcar añadida.",
             0m, [DietTag.Vegan, DietTag.GlutenFree], true),

            // ── Olivo · 10 ──
            (olivo, DishCategory.Starters, "Burrata de Puglia",
             "Con tomate confitado, albahaca y aceite de oliva virgen extra.",
             340m, [DietTag.Vegetarian], true),

            (olivo, DishCategory.Starters, "Hummus de la casa",
             "Garbanzo, tahini y pan plano recién hecho.",
             220m, [DietTag.Vegan, DietTag.ContainsNuts], true),

            (olivo, DishCategory.Starters, "Boquerones en vinagre",
             "Con pimiento asado y pan de cristal.",
             260m, [DietTag.LactoseFree], true),

            (olivo, DishCategory.MainCourses, "Risotto de hongos",
             "Arroz carnaroli, porcini y parmesano de 24 meses.",
             520m, [DietTag.Vegetarian, DietTag.GlutenFree], true),

            (olivo, DishCategory.MainCourses, "Cordero a la brasa",
             "Costillar con romero, ajo asado y patata panadera.",
             830m, [DietTag.GlutenFree], true),

            (olivo, DishCategory.MainCourses, "Linguini al limone",
             "Pasta fresca, mantequilla de limón amalfitano y albahaca.",
             460m, [DietTag.Vegetarian], false),

            (olivo, DishCategory.MainCourses, "Lubina a la plancha",
             "Con pisto de verduras y aceite de hierbas.",
             690m, [DietTag.GlutenFree, DietTag.LactoseFree], true),

            (olivo, DishCategory.Desserts, "Tiramisú clásico",
             "Mascarpone, café espresso y cacao amargo.",
             195m, [DietTag.Vegetarian], true),

            (olivo, DishCategory.Desserts, "Sorbete de limón y albahaca",
             "Hecho en casa, sin lácteos.",
             150m, [DietTag.Vegan, DietTag.GlutenFree, DietTag.LactoseFree], true),

            (olivo, DishCategory.Drinks, "Spritz de la casa",
             "Aperitivo italiano, cava y naranja sanguina.",
             240m, [DietTag.Vegan], true),

            // ── Kōji · 9 ──
            (koji, DishCategory.Starters, "Edamame con sal de yuzu",
             "Al vapor, con cítrico japonés y escamas de sal.",
             0m, [DietTag.Vegan, DietTag.GlutenFree], true),

            (koji, DishCategory.Starters, "Sashimi de hamachi",
             "Cinco cortes con ponzu de jalapeño.",
             520m, [DietTag.LactoseFree], true),

            (koji, DishCategory.Starters, "Gyozas de cerdo kurobuta",
             "Cinco piezas selladas, con vinagre negro.",
             330m, [], true),

            (koji, DishCategory.MainCourses, "Black cod en miso",
             "Marinado 72 horas, hoja de shiso y jengibre encurtido.",
             980m, [DietTag.LactoseFree], true),

            (koji, DishCategory.MainCourses, "Ramen tonkotsu",
             "Caldo de doce horas, chashu y huevo marinado.",
             420m, [DietTag.ContainsNuts], true),

            (koji, DishCategory.MainCourses, "Berenjena nasu dengaku",
             "Glaseada en miso dulce y ajonjolí tostado.",
             290m, [DietTag.Vegan, DietTag.LactoseFree], true),

            (koji, DishCategory.MainCourses, "Omakase de nigiri",
             "Doce piezas a elección del chef. Bajo disponibilidad del día.",
             1_480m, [DietTag.Shellfish, DietTag.LactoseFree], false),

            (koji, DishCategory.Desserts, "Mochi de té matcha",
             "Tres piezas con helado artesanal.",
             180m, [DietTag.Vegetarian, DietTag.GlutenFree], true),

            (koji, DishCategory.Drinks, "Sake junmai, copa",
             "Servido frío, de arroz pulido al 60 %.",
             290m, [DietTag.Vegan, DietTag.GlutenFree], true),

            // ── Terraza Alba · 11 ──
            (alba, DishCategory.Breakfast, "Buffet de desayuno",
             "Fruta, panadería, estación de huevos y zumos naturales.",
             0m, [], true),

            (alba, DishCategory.Breakfast, "Chilaquiles verdes",
             "Con pollo deshebrado, crema y queso fresco.",
             240m, [DietTag.Vegetarian, DietTag.GlutenFree], true),

            (alba, DishCategory.Breakfast, "Huevos rancheros",
             "Sobre tortilla de maíz, salsa de la casa y frijol refrito.",
             220m, [DietTag.Vegetarian, DietTag.GlutenFree], true),

            (alba, DishCategory.Breakfast, "Avena con fruta de temporada",
             "Cocida en leche de almendra, miel y semillas.",
             160m, [DietTag.Vegan, DietTag.ContainsNuts, DietTag.LactoseFree], true),

            (alba, DishCategory.Breakfast, "Pan de masa madre y aguacate",
             "Con tomate, aceite de oliva y chile en polvo.",
             210m, [DietTag.Vegan], true),

            (alba, DishCategory.Breakfast, "Hot cakes de la casa",
             "Con mantequilla de maple y nuez caramelizada.",
             200m, [DietTag.Vegetarian, DietTag.ContainsNuts], true),

            (alba, DishCategory.Starters, "Ensalada de quinoa",
             "Con jitomate deshidratado, pepino y vinagreta de limón.",
             230m, [DietTag.Vegan, DietTag.GlutenFree, DietTag.LactoseFree], true),

            (alba, DishCategory.MainCourses, "Club sándwich del resort",
             "Pollo, tocino, huevo y papas a la francesa.",
             280m, [], true),

            (alba, DishCategory.MainCourses, "Poke de atún",
             "Arroz de sushi, mango, aguacate y aderezo de ajonjolí.",
             340m, [DietTag.LactoseFree, DietTag.ContainsNuts], true),

            (alba, DishCategory.Desserts, "Concha de vainilla",
             "Recién salida del horno, con café de olla.",
             0m, [DietTag.Vegetarian], true),

            (alba, DishCategory.Drinks, "Jugo verde",
             "Nopal, piña, apio y jengibre.",
             110m, [DietTag.Vegan, DietTag.GlutenFree], true)
        ];

        return plan.Select(p => new Dish(
            Guid.NewGuid(),
            p.Venue,
            p.Name,
            p.Description,
            p.Category,
            p.Price,
            p.Tags,
            PhotoUrl: null,
            IsAvailableToday: p.Available));
    }
}
