using System.Security.Claims;
using AuraStay.Tests.Support.Database;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;
using AuraStay.Web.Features.Restaurant.TableBookings.Services;
using AuraStay.Web.Features.Services.Catalog.Services;
using AuraStay.Web.Features.Services.GuestCare.Models;
using AuraStay.Web.Features.Services.GuestCare.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Restaurant;

/// <summary>
/// La carta y la agenda de mesas contra SQL Server.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class RestaurantSqlTests(SqlTestDatabase database)
{
    private static readonly DayOfWeek[] EveryDay = [.. Enum.GetValues<DayOfWeek>()];

    /// <summary>La semilla deja los cuatro restaurantes y su carta completa.</summary>
    [Fact]
    public async Task The_seed_leaves_the_four_venues_and_their_menu()
    {
        var menu = Menu();
        var venues = await menu.VenuesAsync();

        foreach (var seeded in RestaurantSeed.Venues)
        {
            var venue = Assert.Single(venues, v => v.Id == seeded.Id);
            Assert.Equal(seeded.Name, venue.Name);
            Assert.Equal(seeded.Schedules.Count, venue.Schedules.Count);

            var dishes = await menu.DishesAsync(seeded.Id);
            Assert.Equal(RestaurantSeed.Dishes.Count(d => d.VenueId == seeded.Id), dishes.Count);
        }
    }

    /// <summary>
    /// Un turno de la pantalla son varias filas, una por día: al releerlo
    /// vuelve a ser un solo turno con sus días.
    /// </summary>
    [Fact]
    public async Task A_shift_is_stored_per_day_and_read_back_as_one()
    {
        var menu = Menu();
        var venue = NewVenue(new VenueSchedule(MealTags.Dinner,
            [DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday], new(19, 0), new(23, 0)));

        Assert.Null(await menu.SaveVenueAsync(venue));

        await using (var db = database.CreateContext())
            Assert.Equal(3, await db.RestaurantSchedules.CountAsync(s => s.RestaurantId == venue.Id));

        var read = Assert.Single(await menu.VenuesAsync(), v => v.Id == venue.Id);
        var shift = Assert.Single(read.Schedules);
        Assert.Equal(3, shift.Days.Count);
        Assert.Equal(MealTags.Dinner, shift.Service);
        Assert.Equal(new TimeOnly(19, 0), shift.OpenTime);
    }

    /// <summary>Alguien quitó el servicio mientras se editaba el restaurante: se dice cuál y no se guarda nada.</summary>
    [Fact]
    public async Task A_shift_of_a_missing_service_is_refused()
    {
        var menu = Menu();
        var venue = NewVenue(new VenueSchedule(new(Guid.NewGuid(), "Brunch", CategoryTone.Pink), EveryDay, new(9, 0), new(12, 0)));

        Assert.Contains("«Brunch» ya no existe", await menu.SaveVenueAsync(venue));
        Assert.DoesNotContain(await menu.VenuesAsync(), v => v.Id == venue.Id);
        Assert.Contains(await menu.ServicesAsync(), s => s.Id == MealTags.Breakfast.Id);
    }

    /// <summary>Dos restaurantes con el mismo nombre confundirían la agenda: el segundo se rechaza.</summary>
    [Fact]
    public async Task A_repeated_venue_name_is_refused()
    {
        var menu = Menu();
        var venue = NewVenue();
        Assert.Null(await menu.SaveVenueAsync(venue));

        var twin = NewVenue() with { Name = venue.Name.ToUpperInvariant() };
        var error = await menu.SaveVenueAsync(twin);

        Assert.NotNull(error);
        Assert.Contains("Ya hay un restaurante", error);
    }

    /// <summary>
    /// Un platillo entra con sus etiquetas; duplicarlo dos veces numera las
    /// copias y cada copia entra agotada.
    /// </summary>
    [Fact]
    public async Task A_dish_keeps_its_tags_and_its_copies_start_sold_out()
    {
        var menu = Menu();
        var venue = NewVenue();
        Assert.Null(await menu.SaveVenueAsync(venue));

        var dish = new Dish(Guid.NewGuid(), venue.Id, "Ceviche", "Pesca del día", DishTags.Starters, 240m,
            [DietTag.GlutenFree, DietTag.Shellfish], null, true);
        Assert.Null(await menu.SaveDishAsync(dish));

        Assert.Null(await menu.DuplicateDishAsync(dish.Id));
        Assert.Null(await menu.DuplicateDishAsync(dish.Id));

        var dishes = await menu.DishesAsync(venue.Id);
        Assert.Equal(
            new[] { "Ceviche", "Ceviche (copia)", "Ceviche (copia 2)" }.Order(StringComparer.Ordinal),
            dishes.Select(d => d.Name).Order(StringComparer.Ordinal));

        var original = Assert.Single(dishes, d => d.Name == "Ceviche");
        Assert.Equal([DietTag.GlutenFree, DietTag.Shellfish], original.Tags.Order());
        Assert.All(dishes.Where(d => d.Name != "Ceviche"), d =>
        {
            Assert.False(d.IsAvailableToday);
            Assert.Equal(2, d.Tags.Count);
        });

        await using var db = database.CreateContext();
        Assert.True(await db.AuditEntries.AnyAsync(a => a.Module == "restaurant" && a.Action == "Duplicó «Ceviche» como «Ceviche (copia 2)»"));
    }

    /// <summary>
    /// La foto se sube con el platillo. La copia comparte la suya, y solo se borra cuando ya nadie la usa.
    /// </summary>
    [Fact]
    public async Task A_dish_photo_lives_until_no_dish_uses_it()
    {
        var images = new AuraStay.Tests.Support.FakeImageStore();
        var menu = Menu(images: images);
        var venue = NewVenue();
        Assert.Null(await menu.SaveVenueAsync(venue));
        var dish = new Dish(Guid.NewGuid(), venue.Id, "Flan", "", DishTags.Starters, 90m, [], null, true);

        Assert.Contains("JPG", await menu.SaveDishAsync(dish, [1, 2, 3]));
        Assert.Empty(images.Stored);

        Assert.Null(await menu.SaveDishAsync(dish, Png));
        var first = Assert.Single(images.Stored).Key;
        var saved = Assert.Single(await menu.DishesAsync(venue.Id));
        Assert.Contains(first, saved.PhotoUrl);

        Assert.Null(await menu.SaveDishAsync(saved with { Price = 95m }));
        Assert.Null(await menu.DuplicateDishAsync(dish.Id));
        Assert.Null(await menu.SaveDishAsync(saved, Png));
        Assert.Empty(images.Deleted);

        var copy = Assert.Single(await menu.DishesAsync(venue.Id), d => d.Id != dish.Id);
        Assert.Contains(first, copy.PhotoUrl);
        Assert.Null(await menu.DeleteDishAsync(copy.Id));
        Assert.Equal(first, Assert.Single(images.Deleted));

        Assert.Null(await menu.SaveDishAsync(saved with { PhotoUrl = null }));
        Assert.Empty(images.Stored);
        Assert.False(Assert.Single(await menu.DishesAsync(venue.Id)).HasPhoto);
    }

    /// <summary>Si el platillo no entra, su foto no queda huérfana en Cloudinary; y si Cloudinary falla, no se guarda nada.</summary>
    [Fact]
    public async Task A_failed_photo_upload_saves_nothing()
    {
        var images = new AuraStay.Tests.Support.FakeImageStore { Fails = true };
        var menu = Menu(images: images);
        var venue = NewVenue();
        Assert.Null(await menu.SaveVenueAsync(venue));

        Assert.NotNull(await menu.SaveDishAsync(new Dish(Guid.NewGuid(), venue.Id, "Flan", "", DishTags.Starters, 90m, [], null, true), Png));
        Assert.Empty(await menu.DishesAsync(venue.Id));
    }

    /// <summary>
    /// Las etiquetas propias se guardan, se copian, llegan a la carta pública y se ofrecen a los demás platillos.
    /// </summary>
    [Fact]
    public async Task Custom_tags_travel_with_the_dish()
    {
        var menu = Menu();
        var venue = NewVenue();
        Assert.Null(await menu.SaveVenueAsync(venue));
        var dish = new Dish(Guid.NewGuid(), venue.Id, "Curry", "", DishTags.Starters, 90m, [], null, true) { CustomTags = ["Picante", " picante ", "Contiene  soya", "vegano"] };

        Assert.Null(await menu.SaveDishAsync(dish));
        Assert.Null(await menu.DuplicateDishAsync(dish.Id));

        Assert.All(await menu.DishesAsync(venue.Id), d =>
        {
            Assert.Equal(["Contiene soya", "Picante"], d.CustomTags);
            Assert.Equal([DietTag.Vegan], d.Tags);
        });
        Assert.Equal(["Contiene soya", "Picante"], Assert.Single((await new PublicMenuReader(new Factory(database)).ReadAsync(venue.Id))!.Dishes).CustomTags);
        Assert.Superset(new HashSet<string> { "Contiene soya", "Picante" }, (await menu.CustomTagsAsync()).ToHashSet());

        Assert.Null(await menu.SaveDishAsync(dish with { CustomTags = ["picante"] }));
        Assert.Single(Assert.Single(await menu.DishesAsync(venue.Id), d => d.Id == dish.Id).CustomTags);

        Assert.Contains("hasta 6", await menu.SaveDishAsync(dish with { CustomTags = ["a1", "a2", "a3", "a4", "a5", "a6", "a7"] }));
    }

    private static byte[] Png =>
        Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNk+M9QDwADhgGAWjR9awAAAABJRU5ErkJggg==");

    /// <summary>
    /// Un restaurante con reservas de mesa no se borra: se desactiva. Uno sin
    /// historial se retira y deja de aparecer.
    /// </summary>
    [Fact]
    public async Task A_venue_with_table_history_cannot_be_deleted()
    {
        var menu = Menu();
        var busy = NewVenue();
        var empty = NewVenue();
        Assert.Null(await menu.SaveVenueAsync(busy));
        Assert.Null(await menu.SaveVenueAsync(empty));

        var tables = Tables();
        var slot = (await tables.SlotsAsync(busy.Id, Tomorrow))[0].Slot;
        Assert.Null(await tables.SaveAsync(Table(busy.Id, slot, 2)));

        var refused = await menu.DeleteVenueAsync(busy.Id);
        Assert.NotNull(refused);
        Assert.Contains("Desactívalo", refused);

        Assert.Null(await menu.DeleteVenueAsync(empty.Id));

        var venues = await menu.VenuesAsync();
        Assert.True(Assert.Single(venues, v => v.Id == busy.Id).HasTableHistory);
        Assert.DoesNotContain(venues, v => v.Id == empty.Id);

        await using var db = database.CreateContext();
        Assert.True(await db.Restaurants.IgnoreQueryFilters().AnyAsync(r => r.Id == empty.Id && r.IsDeleted));
    }

    /// <summary>
    /// El equipo se entera de cada mesa nueva: una vez, no al editarla ni cuando se rechaza por cupo.
    /// </summary>
    [Fact]
    public async Task A_new_table_tells_the_restaurant_team_once()
    {
        var venue = NewVenue() with { MaxCapacityPerSlot = 6 };
        Assert.Null(await Menu().SaveVenueAsync(venue));

        var alerts = new AuraStay.Tests.Support.RecordedStaffAlerts();
        var tables = Tables(alerts: alerts);
        var slot = (await tables.SlotsAsync(venue.Id, Tomorrow))[0].Slot;
        var table = Table(venue.Id, slot, 4) with { DietaryNotes = "Alergia al cacahuate" };

        Assert.Null(await tables.SaveAsync(table));

        var alert = Assert.Single(alerts.Raised);
        var id = await IdOfAsync(venue.Id);
        Assert.Equal(TableBookingService.CreatedEvent, alert.EventKey);
        Assert.Equal(id, alert.RelatedId);
        Assert.Contains("4 personas", alert.Message);
        Assert.Contains(venue.Name, alert.Message);
        Assert.Contains($"{slot:HH\\:mm}", alert.Message);
        Assert.Contains("notas de dieta", alert.Message);
        Assert.DoesNotContain("cacahuate", alert.Message);

        Assert.NotNull(await tables.SaveAsync(Table(venue.Id, slot, 3)));
        Assert.Null(await tables.SaveAsync(table with { Id = id, PartySize = 5 }));
        Assert.Single(alerts.Raised);
    }

    /// <summary>
    /// Sin permiso de edición, cada escritura devuelve el motivo y la base no
    /// cambia: el permiso se comprueba en el servidor, no en el botón.
    /// </summary>
    [Fact]
    public async Task Without_edit_permission_nothing_is_written()
    {
        var menu = Menu(Anonymous);
        var tables = Tables(Anonymous);
        var venue = NewVenue();

        Assert.Equal(MenuService.NoEditMessage, await menu.SaveVenueAsync(venue));
        Assert.Equal(MenuService.NoEditMessage, await menu.ToggleDishAsync(RestaurantSeed.Dishes[0].Id, false));
        Assert.Equal(TableBookingService.NoEditMessage,
            await tables.SaveAsync(Table(RestaurantSeed.BrasaId, new TimeOnly(13, 0), 2)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => menu.VenuesAsync());

        await using var db = database.CreateContext();
        Assert.False(await db.Restaurants.IgnoreQueryFilters().AnyAsync(r => r.Id == venue.Id));
        Assert.True((await db.Dishes.SingleAsync(d => d.Id == RestaurantSeed.Dishes[0].Id)).IsAvailableToday);
    }

    /// <summary>
    /// El cupo del turno manda: lo que no cabe se rechaza con lo que queda, y
    /// una cancelación libera los lugares.
    /// </summary>
    [Fact]
    public async Task The_slot_capacity_refuses_what_does_not_fit_and_a_cancellation_frees_it()
    {
        var menu = Menu();
        var venue = NewVenue() with { MaxCapacityPerSlot = 6 };
        Assert.Null(await menu.SaveVenueAsync(venue));

        var tables = Tables();
        var slot = (await tables.SlotsAsync(venue.Id, Tomorrow))[0].Slot;

        var first = Table(venue.Id, slot, 4);
        Assert.Null(await tables.SaveAsync(first));

        var error = await tables.SaveAsync(Table(venue.Id, slot, 3));
        Assert.NotNull(error);
        Assert.Contains("Solo quedan 2 lugares", error);

        Assert.Null(await tables.TransitionAsync(await IdOfAsync(venue.Id), TableStatus.Cancelled));
        Assert.Null(await tables.SaveAsync(Table(venue.Id, slot, 6)));

        var capacity = Assert.Single(await tables.SlotsAsync(venue.Id, Tomorrow), s => s.Slot == slot);
        Assert.Equal(6, capacity.Booked);
    }

    /// <summary>
    /// Una mesa a media hora ocupa el cupo del horario en curso, y el servidor rechaza la hora y el contacto que no sirven.
    /// </summary>
    [Fact]
    public async Task An_arrival_between_seatings_takes_seats_and_bad_data_is_refused()
    {
        var menu = Menu();
        var venue = NewVenue() with { MaxCapacityPerSlot = 6 };
        Assert.Null(await menu.SaveVenueAsync(venue));

        var tables = Tables();
        var slot = (await tables.SlotsAsync(venue.Id, Tomorrow))[0].Slot;
        var between = slot.AddMinutes(17);

        Assert.Null(await tables.SaveAsync(Table(venue.Id, between, 4)));
        Assert.Contains("Solo quedan 2 lugares", await tables.SaveAsync(Table(venue.Id, slot.AddMinutes(45), 3)));
        Assert.Equal(4, (await tables.SlotsAsync(venue.Id, Tomorrow))[0].Booked);

        Assert.Contains("recibe de", await tables.SaveAsync(Table(venue.Id, slot.AddMinutes(-1), 1)));
        Assert.Contains("teléfono", await tables.SaveAsync(Table(venue.Id, slot, 1) with { GuestPhone = "123" }));
        Assert.Contains("correo", await tables.SaveAsync(Table(venue.Id, slot, 1) with { GuestEmail = "camila@" }));

        await using var db = database.CreateContext();
        Assert.Equal(between, await db.RestaurantReservations.Where(r => r.RestaurantId == venue.Id).Select(r => r.TimeSlot).SingleAsync());
    }

    /// <summary>
    /// Una mesa sentada sin reserva a media hora también quita lugares a quien reserva ese horario.
    /// </summary>
    [Fact]
    public async Task A_walk_in_leaves_fewer_seats_for_its_hour()
    {
        var menu = Menu();
        var venue = NewVenue() with { MaxCapacityPerSlot = 6 };
        Assert.Null(await menu.SaveVenueAsync(venue));

        var tables = Tables();
        var slot = (await tables.SlotsAsync(venue.Id, Tomorrow))[0].Slot;
        Assert.Null(await tables.SaveAsync(Table(venue.Id, slot, 4)));

        await using (var db = database.CreateContext())
            await db.RestaurantReservations.Where(r => r.RestaurantId == venue.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(r => r.TimeSlot, slot.AddMinutes(37)).SetProperty(r => r.Status, TableStatus.Seated));

        var capacity = Assert.Single(await tables.SlotsAsync(venue.Id, Tomorrow), s => s.Slot == slot);
        Assert.Equal(4, capacity.Booked);
        Assert.Contains("Solo quedan 2 lugares", await tables.SaveAsync(Table(venue.Id, slot, 3)));
        Assert.Null(await tables.SaveAsync(Table(venue.Id, slot, 2)));
    }

    /// <summary>Un horario en que el restaurante no abre no se reserva.</summary>
    [Fact]
    public async Task A_time_outside_the_shifts_is_refused()
    {
        var menu = Menu();
        var venue = NewVenue();
        Assert.Null(await menu.SaveVenueAsync(venue));

        var tables = Tables();
        var error = await tables.SaveAsync(Table(venue.Id, new TimeOnly(4, 0), 2));

        Assert.NotNull(error);
        Assert.Contains("recibe de", error);
    }

    /// <summary>
    /// El portal pide de la carta de la base y del catálogo propio de
    /// servicios: un platillo agotado no aparece, y los servicios ya no salen
    /// de los extras de reserva.
    /// </summary>
    [Fact]
    public async Task The_guest_catalog_comes_from_the_database_menu_and_service_catalog()
    {
        var menu = Menu();
        var venue = NewVenue();
        Assert.Null(await menu.SaveVenueAsync(venue));

        var served = new Dish(Guid.NewGuid(), venue.Id, "Tostada", "", DishTags.Starters, 95m, [], null, true);
        var soldOut = new Dish(Guid.NewGuid(), venue.Id, "Langosta", "", DishTags.Grill, 890m, [], null, false);
        Assert.Null(await menu.SaveDishAsync(served));
        Assert.Null(await menu.SaveDishAsync(soldOut));

        var source = new PropertyMenuCatalog(new Factory(database), SeedIds.Property);
        var services = await ServiceCatalogService.ActiveForAsync(new Factory(database), SeedIds.Property);
        var catalog = await GuestCareCatalog.BuildAsync(source, services);

        Assert.Contains(catalog, x => x.Key == "dish:" + served.Id && x.Price == 95m && x.Source == venue.Name);
        Assert.DoesNotContain(catalog, x => x.Key == "dish:" + soldOut.Id);
        Assert.NotEmpty(services);
        Assert.All(catalog.Where(x => !x.IsFood), x => Assert.StartsWith("service:", x.Key));
        Assert.DoesNotContain(catalog, x => x.Key.StartsWith("addon:") || x.Key.StartsWith("assist:"));
    }

    /// <summary>
    /// Lo que abre el QR: solo los platillos disponibles hoy, y nada si el
    /// restaurante está apagado. Se lee sin sesión.
    /// </summary>
    [Fact]
    public async Task The_public_menu_shows_today_dishes_and_nothing_for_a_closed_venue()
    {
        var menu = Menu();
        var venue = NewVenue();
        Assert.Null(await menu.SaveVenueAsync(venue));

        var served = new Dish(Guid.NewGuid(), venue.Id, "Aguachile", "", DishTags.Starters, 210m, [DietTag.Shellfish], null, true);
        var soldOut = new Dish(Guid.NewGuid(), venue.Id, "Pulpo", "", DishTags.Grill, 480m, [], null, false);
        Assert.Null(await menu.SaveDishAsync(served));
        Assert.Null(await menu.SaveDishAsync(soldOut));

        var reader = new PublicMenuReader(new Factory(database));

        var view = await reader.ReadAsync(venue.Id);
        Assert.NotNull(view);
        Assert.Equal(venue.Name, view.Venue.Name);
        Assert.Equal(SeedIds.Property, view.PropertyId);
        var dish = Assert.Single(view.Dishes);
        Assert.Equal("Aguachile", dish.Name);
        Assert.Equal([DietTag.Shellfish], dish.Tags);

        Assert.Contains(await reader.VenuesAsync(SeedIds.Property), v => v.Id == venue.Id);
        Assert.DoesNotContain(await reader.VenuesAsync(Guid.NewGuid()), v => v.Id == venue.Id);

        Assert.Null(await menu.ToggleVenueAsync(venue.Id, false));
        Assert.DoesNotContain(await reader.VenuesAsync(SeedIds.Property), v => v.Id == venue.Id);
        Assert.Null(await reader.ReadAsync(venue.Id));
        Assert.Null(await reader.ReadAsync(Guid.NewGuid()));
    }

    private static byte[] FakePdf(int size = 2048)
    {
        var bytes = new byte[size];
        "%PDF-1.7\n"u8.CopyTo(bytes);
        return bytes;
    }

    /// <summary>
    /// El PDF subido queda en la base, la ficha apunta a su ruta con versión y
    /// la ruta lo sirve sin sesión. Guardar la ficha después no lo borra.
    /// </summary>
    [Fact]
    public async Task An_uploaded_pdf_is_served_and_survives_saving_the_venue()
    {
        var menu = Menu();
        var venue = NewVenue();
        Assert.Null(await menu.SaveVenueAsync(venue));

        var pdf = FakePdf();
        Assert.Null(await menu.UploadPdfAsync(venue.Id, "C:\\carpeta\\Carta \"invierno\".pdf", new MemoryStream(pdf)));

        var read = Assert.Single(await menu.VenuesAsync(), v => v.Id == venue.Id);
        Assert.StartsWith($"/menu/{venue.Id}/pdf?v=", read.MenuPdfUrl);

        Assert.Null(await menu.SaveVenueAsync(venue with { CuisineType = "Otra cocina" }));
        Assert.NotNull(Assert.Single(await menu.VenuesAsync(), v => v.Id == venue.Id).MenuPdfUrl);

        await using var scoped = database.CreateContext();
        var file = await MenuPdfEndpoint.ReadAsync(venue.Id, isStaff: false, new Factory(database), scoped, default);
        Assert.NotNull(file);
        Assert.Equal("Carta invierno.pdf", file.FileName);
        Assert.Equal(pdf, file.Content);
    }

    /// <summary>
    /// Un archivo que no es PDF o que pasa de 10 MB se rechaza y no toca la
    /// ficha.
    /// </summary>
    [Fact]
    public async Task A_non_pdf_or_oversized_file_is_refused()
    {
        var menu = Menu();
        var venue = NewVenue();
        Assert.Null(await menu.SaveVenueAsync(venue));

        Assert.Equal("El archivo no es un PDF.",
            await menu.UploadPdfAsync(venue.Id, "carta.pdf", new MemoryStream("no soy un pdf"u8.ToArray())));
        Assert.Contains("10 MB",
            await menu.UploadPdfAsync(venue.Id, "carta.pdf", new MemoryStream(FakePdf(MenuService.MaxPdfBytes + 1))));

        Assert.Null(Assert.Single(await menu.VenuesAsync(), v => v.Id == venue.Id).MenuPdfUrl);
    }

    /// <summary>
    /// El PDF de un restaurante apagado no se sirve sin sesión, pero el
    /// personal sí lo ve. Quitarlo lo borra y vacía la ficha.
    /// </summary>
    [Fact]
    public async Task A_closed_venue_pdf_is_staff_only_and_can_be_removed()
    {
        var menu = Menu();
        var venue = NewVenue() with { IsActive = false };
        Assert.Null(await menu.SaveVenueAsync(venue));
        Assert.Null(await menu.UploadPdfAsync(venue.Id, "carta.pdf", new MemoryStream(FakePdf())));

        await using (var scoped = database.CreateContext())
        {
            Assert.Null(await MenuPdfEndpoint.ReadAsync(venue.Id, isStaff: false, new Factory(database), scoped, default));
            Assert.NotNull(await MenuPdfEndpoint.ReadAsync(venue.Id, isStaff: true, new Factory(database), scoped, default));
        }

        Assert.Null(await menu.RemovePdfAsync(venue.Id));
        Assert.Null(Assert.Single(await menu.VenuesAsync(), v => v.Id == venue.Id).MenuPdfUrl);

        await using var check = database.CreateContext();
        Assert.False(await check.RestaurantMenuDocuments.AnyAsync(d => d.RestaurantId == venue.Id));
    }

    /// <summary>
    /// Varias personas reservan el mismo turno a la vez: pasan una por una, se llena la capacidad justa y ninguna ve un error técnico.
    /// </summary>
    [Fact]
    public async Task Simultaneous_bookings_never_overfill_or_break()
    {
        var venue = NewVenue() with { MaxCapacityPerSlot = 6 };
        Assert.Null(await Menu().SaveVenueAsync(venue));

        var answers = await Task.WhenAll(Enumerable.Range(0, 8)
            .Select(_ => Task.Run(() => Tables().SaveAsync(Table(venue.Id, new(20, 0), 2)))));

        await using var db = database.CreateContext();
        var seated = await db.RestaurantReservations.Where(r => r.RestaurantId == venue.Id).SumAsync(r => r.PartySize);

        Assert.Equal(6, seated);
        Assert.Equal(3, answers.Count(a => a is null));
        Assert.All(answers.Where(a => a is not null), a => Assert.Contains("están llenas", a));
    }

    private static readonly DateOnly Tomorrow = DateOnly.FromDateTime(DateTime.Today).AddDays(1);

    private static Venue NewVenue(params VenueSchedule[] schedules) => new(
        Guid.NewGuid(),
        $"Prueba {Guid.NewGuid():N}"[..20],
        "Cocina de prueba",
        "",
        20,
        null,
        true,
        schedules.Length > 0 ? schedules : [new VenueSchedule(MealTags.Dinner, EveryDay, new(18, 0), new(22, 0))],
        false);

    private static TableBooking Table(Guid venueId, TimeOnly slot, int party) =>
        new(Guid.NewGuid(), venueId, Tomorrow, slot, party, "Comensal de prueba", null, null, null,
            TableStatus.Confirmed, DateTime.UtcNow);

    /// <summary>El id con que quedó la única reserva de un restaurante de prueba.</summary>
    private async Task<Guid> IdOfAsync(Guid venueId)
    {
        await using var db = database.CreateContext();
        return await db.RestaurantReservations.Where(r => r.RestaurantId == venueId).Select(r => r.Id).SingleAsync();
    }

    private static ClaimsPrincipal Admin => new(new ClaimsIdentity(
    [
        new Claim(ClaimTypes.NameIdentifier, SeedIds.Management.ToString()),
        new Claim(ClaimTypes.Role, nameof(UserRole.Admin))
    ], "test"));

    private static ClaimsPrincipal Anonymous => new(new ClaimsIdentity());

    private MenuService Menu(ClaimsPrincipal? user = null, AuraStay.Tests.Support.FakeImageStore? images = null)
    {
        var principal = Principal(user ?? Admin);
        return new MenuService(new Factory(database), new FixedProperty(), new SessionUser(principal), principal, Grants(), images ?? new AuraStay.Tests.Support.FakeImageStore());
    }

    private TableBookingService Tables(ClaimsPrincipal? user = null, AuraStay.Tests.Support.RecordedStaffAlerts? alerts = null)
    {
        var principal = Principal(user ?? Admin);
        var bookings = new BookingService(new SqlContextFactory(database), new FixedProperty(), new SessionUser(principal),
            AuraStay.Tests.Support.TestGuard.Allow, NullLogger<BookingService>.Instance);
        return new TableBookingService(new Factory(database), bookings, new FixedProperty(), new SessionUser(principal), principal, Grants(),
            alerts ?? new AuraStay.Tests.Support.RecordedStaffAlerts());
    }

    private static PrincipalAccessor Principal(ClaimsPrincipal user) =>
        new(new HttpContextAccessor { HttpContext = new DefaultHttpContext { User = user } },
            new ServiceCollection().BuildServiceProvider(), NullLogger<PrincipalAccessor>.Instance);

    private static AccessGrantCache Grants() =>
        new(new ServiceCollection().BuildServiceProvider().GetRequiredService<IServiceScopeFactory>(), NullLogger<AccessGrantCache>.Instance);

    private sealed class Factory(SqlTestDatabase database) : IDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext() => database.CreateContext();
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
