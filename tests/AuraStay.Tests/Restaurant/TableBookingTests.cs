using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableBookings;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;
using Xunit;

namespace AuraStay.Tests.Restaurant;

/// <summary>
/// La lógica pura de las reservas de mesa: el reparto de horarios de un turno,
/// los umbrales del aforo, los chips de dieta y lo que cada estado deja hacer.
/// </summary>
/// <remarks>
/// <para>
/// El alta, la edición y los cambios de estado no se prueban aquí: viven en
/// <c>TableBookingMockService</c>, que es una lista en memoria y no tiene nada
/// que descubrir. Lo que sí tiene lógica es todo lo que está debajo, y lo
/// tiene por una razón concreta.
/// </para>
/// <para>
/// <b>Estas pruebas existen por un fallo real.</b> La semilla de la pantalla
/// se escribió con cenas a las 19:00, 20:00 y 21:00 para un restaurante que
/// abre de 18:30 a 23:00 y reparte las sentadas cada hora desde que abre:
/// 18:30, 19:30, 20:30 y 21:30. Las siete reservas se descartaron en silencio
/// —la guarda hizo lo correcto— y la agenda salió medio vacía sin un solo
/// error. Un desfase de treinta minutos en <see cref="SlotPlan"/> no se ve
/// mirando la pantalla: se ve aquí.
/// </para>
/// </remarks>
public class TableBookingTests
{
    private static TimeOnly At(int hour, int minute = 0) => new(hour, minute);

    private static readonly DayOfWeek[] EveryDay = [.. Enum.GetValues<DayOfWeek>()];

    private static Venue VenueWith(int capacity, params VenueSchedule[] schedules) =>
        new(Guid.NewGuid(), "Centro", "Cocina", "Casual", capacity, null, true, schedules, false);

    private static TableBooking BookingWith(TableStatus status, int party = 2, string? notes = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 11, 30), At(20, 30),
            party, "Alguien", null, null, notes, status, DateTime.UtcNow);

    // ───────────────────────── el reparto de horarios ─────────────────────────

    /// <summary>
    /// El caso que falló: el turno empieza a las 18:30 y las sentadas van a y
    /// media, no en punto.
    /// </summary>
    [Fact]
    public void Seatings_start_when_the_shift_opens_and_not_on_the_hour()
    {
        var dinner = new VenueSchedule(MealPeriod.Dinner, EveryDay, At(18, 30), At(23, 0));

        Assert.Equal(
            [At(18, 30), At(19, 30), At(20, 30), At(21, 30)],
            SlotPlan.Of(dinner));
    }

    /// <summary>
    /// Nadie se sienta a cenar quince minutos antes de que la cocina cierre.
    /// </summary>
    [Fact]
    public void The_last_seating_leaves_an_hour_before_closing()
    {
        var lunch = new VenueSchedule(MealPeriod.Lunch, EveryDay, At(13, 0), At(16, 30));

        Assert.Equal([At(13, 0), At(14, 0), At(15, 0)], SlotPlan.Of(lunch));
    }

    /// <summary>
    /// Un turno de menos de una hora no ofrece ninguna sentada, en vez de
    /// ofrecer una que no cabe.
    /// </summary>
    [Fact]
    public void A_shift_shorter_than_one_seating_offers_nothing()
    {
        var sliver = new VenueSchedule(MealPeriod.Breakfast, EveryDay, At(7, 0), At(7, 30));

        Assert.Empty(SlotPlan.Of(sliver));
    }

    /// <summary>
    /// Un turno con el cierre antes de la apertura no se reparte: se descarta.
    /// </summary>
    [Fact]
    public void An_invalid_shift_offers_nothing()
    {
        var backwards = new VenueSchedule(MealPeriod.Dinner, EveryDay, At(22, 0), At(19, 0));

        Assert.Empty(SlotPlan.Of(backwards));
    }

    /// <summary>
    /// Un martes no se puede reservar en un turno que solo opera en fin de
    /// semana, aunque el restaurante exista.
    /// </summary>
    [Fact]
    public void A_shift_that_does_not_open_that_weekday_offers_no_slots()
    {
        var venue = VenueWith(24, new VenueSchedule(
            MealPeriod.Dinner,
            [DayOfWeek.Saturday, DayOfWeek.Sunday],
            At(19, 30),
            At(23, 0)));

        var tuesday = new DateOnly(2026, 12, 1);
        var saturday = new DateOnly(2026, 12, 5);

        Assert.Empty(SlotPlan.For(venue, tuesday));
        Assert.NotEmpty(SlotPlan.For(venue, saturday));
    }

    /// <summary>
    /// Los horarios del día salen en el orden en que transcurre, aunque los
    /// turnos se hayan dado de alta al revés.
    /// </summary>
    /// <remarks>
    /// Una agenda que empieza por la cena obliga a leerla dos veces, y es la
    /// pantalla que se mira de pie en la puerta.
    /// </remarks>
    [Fact]
    public void The_day_is_laid_out_in_chronological_order()
    {
        var venue = VenueWith(
            48,
            new VenueSchedule(MealPeriod.Dinner, EveryDay, At(19, 0), At(22, 0)),
            new VenueSchedule(MealPeriod.Breakfast, EveryDay, At(7, 0), At(9, 0)));

        var slots = SlotPlan.For(venue, new DateOnly(2026, 11, 30));

        Assert.Equal([At(7, 0), At(8, 0), At(19, 0), At(20, 0), At(21, 0)], slots.Select(s => s.Slot));
        Assert.Equal(MealPeriod.Breakfast, slots[0].Period);
        Assert.Equal(MealPeriod.Dinner, slots[^1].Period);
    }

    /// <summary>
    /// Una hora que ningún turno cubre no pertenece a ninguno.
    /// </summary>
    /// <remarks>
    /// Pasa con una reserva vieja cuyo horario se cambió después. La fila la
    /// enseña igual: la mesa existió aunque el turno ya no.
    /// </remarks>
    [Fact]
    public void An_hour_outside_every_shift_belongs_to_no_period()
    {
        var venue = VenueWith(48, new VenueSchedule(MealPeriod.Dinner, EveryDay, At(19, 0), At(23, 0)));

        Assert.Equal(MealPeriod.Dinner, SlotPlan.PeriodAt(venue, At(20, 0)));
        Assert.Null(SlotPlan.PeriodAt(venue, At(17, 0)));
    }

    // ──────────────────────────── el aforo ────────────────────────────

    /// <summary>
    /// Los tres colores de la barra se deciden en los mismos dos umbrales.
    /// </summary>
    [Theory]
    [InlineData(0, 48, "Disponible")]
    [InlineData(38, 48, "Disponible")]   // 79 %
    [InlineData(39, 48, "Casi lleno")]   // 81 %
    [InlineData(48, 48, "Lleno")]
    public void Capacity_crosses_from_available_to_nearly_full_at_eighty_per_cent(
        int booked, int max, string expected)
    {
        var slot = new SlotCapacity(At(20, 30), MealPeriod.Dinner, booked, max);

        Assert.Equal(expected, slot.Label);
    }

    /// <summary>
    /// Un turno sobrepasado dice «lleno», no «quedan menos seis».
    /// </summary>
    /// <remarks>
    /// Pasa al bajar el aforo de un restaurante que ya tenía reservas. Un
    /// número negativo en la puerta no ayuda a nadie.
    /// </remarks>
    [Fact]
    public void An_overbooked_slot_never_reports_negative_seats()
    {
        var slot = new SlotCapacity(At(20, 30), MealPeriod.Dinner, 54, 48);

        Assert.Equal(0, slot.Remaining);
        Assert.Equal(100, slot.Percent);
        Assert.True(slot.IsFull);
        Assert.False(slot.IsNearlyFull);
    }

    /// <summary>
    /// Un aforo de cero no divide entre cero.
    /// </summary>
    [Fact]
    public void A_venue_without_capacity_does_not_divide_by_zero()
    {
        var slot = new SlotCapacity(At(13, 0), MealPeriod.Lunch, 0, 0);

        Assert.Equal(0, slot.Percent);
        Assert.False(slot.IsFull);
    }

    /// <summary>El chip del modal dice lo que queda, no lo que hay.</summary>
    [Fact]
    public void The_slot_chip_shows_the_seats_that_are_left()
    {
        Assert.Equal("19:30 · 16 disp.", new SlotCapacity(At(19, 30), MealPeriod.Dinner, 32, 48).ChipLabel);
        Assert.Equal("19:30 · lleno", new SlotCapacity(At(19, 30), MealPeriod.Dinner, 48, 48).ChipLabel);
    }

    /// <summary>
    /// Un restaurante que no abre ese día no es lo mismo que uno vacío.
    /// </summary>
    /// <remarks>
    /// Una barra al 0 % se lee como «abierto y sin nadie», que es justo lo
    /// contrario de estar cerrado.
    /// </remarks>
    [Fact]
    public void A_closed_venue_is_not_the_same_as_an_empty_one()
    {
        var closed = new VenueOccupancy(Guid.NewGuid(), "Kōji", 0, 0, null);
        var empty = new VenueOccupancy(Guid.NewGuid(), "Olivo", 0, 0,
            new SlotCapacity(At(13, 30), MealPeriod.Lunch, 0, 36));

        Assert.True(closed.IsClosed);
        Assert.False(empty.IsClosed);
    }

    /// <summary>
    /// La tira distingue tres estados, no dos.
    /// </summary>
    /// <remarks>
    /// Cerrado, abierto y sin nadie, y abierto con mesas. El del medio es el
    /// que se perdía: con el comedor abierto y vacío la barra al 0 % es
    /// cierta, pero sin escribirlo se lee igual que un día de cierre, y el
    /// encargado da por cerrado un restaurante que está esperando gente.
    /// </remarks>
    [Fact]
    public void An_open_but_empty_venue_is_its_own_state()
    {
        var closed = new VenueOccupancy(Guid.NewGuid(), "Kōji", 0, 0, null);
        var empty = new VenueOccupancy(Guid.NewGuid(), "Olivo", 0, 0,
            new SlotCapacity(At(13, 30), MealPeriod.Lunch, 0, 36));
        var busy = new VenueOccupancy(Guid.NewGuid(), "Brasa", 11, 7,
            new SlotCapacity(At(20, 30), MealPeriod.Dinner, 11, 48));

        Assert.False(closed.IsEmpty);
        Assert.True(empty.IsEmpty);
        Assert.False(busy.IsEmpty);
    }

    /// <summary>
    /// El pie de cada bloque dice que la hora es el pico, no la apertura.
    /// </summary>
    /// <remarks>
    /// Un «20:30» suelto debajo del nombre parece la hora a la que abre el
    /// restaurante. Lo que marca es el turno más cargado.
    /// </remarks>
    [Fact]
    public void The_meter_names_its_hour_as_the_peak()
    {
        var busy = new VenueOccupancy(Guid.NewGuid(), "Brasa", 11, 7,
            new SlotCapacity(At(20, 30), MealPeriod.Dinner, 11, 48));

        Assert.Equal("Pico 20:30 · 11 / 48", busy.PeakLabel);
        Assert.Equal("11 comensales", busy.GuestsLabel);
        Assert.Equal("7 mesas", busy.ReservationsLabel);
    }

    /// <summary>Un restaurante con una sola mesa no tiene «1 mesas».</summary>
    [Fact]
    public void A_venue_with_one_table_reads_in_the_singular()
    {
        var one = new VenueOccupancy(Guid.NewGuid(), "Alba", 1, 1,
            new SlotCapacity(At(8, 0), MealPeriod.Breakfast, 1, 90));

        Assert.Equal("1 comensal", one.GuestsLabel);
        Assert.Equal("1 mesa", one.ReservationsLabel);
    }

    /// <summary>
    /// La mini-gráfica solo dibuja los horarios que tienen gente.
    /// </summary>
    /// <remarks>
    /// Una barra de altura cero no es un dato: es una muesca que se cuenta
    /// como horario y ensucia la lectura de los que sí importan. Lo que queda
    /// libre ya lo dice el anillo.
    /// </remarks>
    [Fact]
    public void The_mini_chart_only_draws_seatings_that_have_people()
    {
        var venue = new VenueOccupancy(Guid.NewGuid(), "Brasa", 11, 4,
            new SlotCapacity(At(20, 30), MealPeriod.Dinner, 11, 48),
            Slots:
            [
                new SlotCapacity(At(18, 30), MealPeriod.Dinner, 6, 48),
                new SlotCapacity(At(19, 30), MealPeriod.Dinner, 0, 48),
                new SlotCapacity(At(20, 30), MealPeriod.Dinner, 11, 48),
                new SlotCapacity(At(21, 30), MealPeriod.Dinner, 0, 48)
            ]);

        Assert.Equal([At(18, 30), At(20, 30)], venue.BookedSlots.Select(s => s.Slot));
    }

    /// <summary>
    /// Las barritas salen en orden de reloj, no en el que vinieran.
    /// </summary>
    /// <remarks>
    /// Una gráfica de horarios desordenada no es una gráfica: el pico de la
    /// cena aparecería a la izquierda del desayuno y la forma del servicio
    /// diría lo contrario de lo que pasó.
    /// </remarks>
    [Fact]
    public void The_mini_chart_runs_in_clock_order()
    {
        var venue = new VenueOccupancy(Guid.NewGuid(), "Alba", 9, 3, null,
            Slots:
            [
                new SlotCapacity(At(20, 30), MealPeriod.Dinner, 4, 90),
                new SlotCapacity(At(7, 0), MealPeriod.Breakfast, 2, 90),
                new SlotCapacity(At(13, 0), MealPeriod.Lunch, 3, 90)
            ]);

        Assert.Equal([At(7, 0), At(13, 0), At(20, 30)], venue.BookedSlots.Select(s => s.Slot));
    }

    /// <summary>
    /// El detalle de una barrita se basta solo.
    /// </summary>
    /// <remarks>
    /// Es lo único que el ratón enseña de ella. Una barra de tres píxeles no
    /// dice de qué hora es, y contar barras hasta la tercera no es forma de
    /// saber si la cena cabe.
    /// </remarks>
    [Fact]
    public void A_bar_tooltip_stands_on_its_own()
    {
        var slot = new SlotCapacity(At(20, 30), MealPeriod.Dinner, 11, 48);

        Assert.Equal("20:30 · 11 / 48 comensales (23 %)", slot.DetailLabel);
    }

    /// <summary>El techo de cada sentada, para la tarjeta.</summary>
    [Fact]
    public void The_card_states_the_seating_capacity()
    {
        var venue = new VenueOccupancy(Guid.NewGuid(), "Brasa", 11, 4,
            new SlotCapacity(At(20, 30), MealPeriod.Dinner, 11, 48));

        Assert.Equal("Cap. 48/turno", venue.CapacityLabel);
        Assert.Equal(23, venue.Percent);
    }

    /// <summary>
    /// El cerrado dice cuándo vuelve, y se calla si no lo sabe.
    /// </summary>
    /// <remarks>
    /// «No opera este día» a secas deja sin el paso siguiente a quien busca
    /// mesa. Pero un restaurante apagado para la temporada no tiene próxima
    /// apertura que prometer, y ahí una fecha inventada es peor que el
    /// silencio.
    /// </remarks>
    [Fact]
    public void A_closed_card_promises_a_reopening_only_when_there_is_one()
    {
        var reopens = new VenueOccupancy(Guid.NewGuid(), "Kōji", 0, 0, null,
            NextOpening: new DateTime(2026, 12, 1, 18, 30, 0));

        var dark = new VenueOccupancy(Guid.NewGuid(), "Kōji", 0, 0, null);

        Assert.Contains("18:30", reopens.NextOpeningLabel);
        Assert.StartsWith("Próxima apertura:", reopens.NextOpeningLabel);
        Assert.Equal("", dark.NextOpeningLabel);
    }

    /// <summary>
    /// Un restaurante cerrado no tiene pico que enseñar.
    /// </summary>
    /// <remarks>
    /// Cadena vacía y no una hora inventada: el bloque de un día de cierre
    /// pinta «No abre este día» y no llega a usarla, pero una hora falsa ahí
    /// dentro es la que aparece el día que alguien reordene la plantilla.
    /// </remarks>
    [Fact]
    public void A_closed_venue_has_no_peak_to_show()
    {
        var closed = new VenueOccupancy(Guid.NewGuid(), "Kōji", 0, 0, null);

        Assert.Equal("", closed.PeakLabel);
    }

    /// <summary>
    /// En la agenda se enseña lo que queda, en singular cuando queda uno.
    /// </summary>
    /// <remarks>
    /// Es la frase que se le dice al huésped sin reserva, y «Quedan 1 lugares»
    /// delante de un cliente es la clase de detalle que hace dudar del resto
    /// del número.
    /// </remarks>
    [Theory]
    [InlineData(32, 48, "Quedan 16 lugares")]
    [InlineData(47, 48, "Queda 1 lugar")]
    [InlineData(48, 48, "Sin lugares")]
    [InlineData(54, 48, "Sin lugares")]
    public void The_agenda_headlines_the_seats_that_are_left(int booked, int max, string expected)
    {
        var slot = new SlotCapacity(At(20, 30), MealPeriod.Dinner, booked, max);

        Assert.Equal(expected, slot.RemainingLabel);
    }

    /// <summary>
    /// Las cuatro señales del cupo cuentan la misma historia.
    /// </summary>
    /// <remarks>
    /// Pastilla, barra, filo y texto salen de los mismos dos umbrales. Si una
    /// se calculara aparte, un día habría un filo verde con la pastilla en
    /// rojo y nadie sabría cuál creer.
    /// </remarks>
    [Theory]
    [InlineData(10, 48, "success")]
    [InlineData(39, 48, "warning")]
    [InlineData(48, 48, "danger")]
    public void Every_capacity_cue_agrees_on_the_colour(int booked, int max, string colour)
    {
        var slot = new SlotCapacity(At(20, 30), MealPeriod.Dinner, booked, max);

        Assert.Contains(colour, slot.BadgeClass);
        Assert.Equal($"bg-{colour}", slot.BarClass);
        Assert.Equal($"border-{colour}", slot.BorderClass);
        Assert.Equal($"text-{colour}", slot.TextClass);
    }

    // ──────────────────── el horario en curso de la agenda ────────────────────

    /// <summary>
    /// Un horario está en curso durante su hora, y ni un minuto más.
    /// </summary>
    /// <remarks>
    /// La ventana es cerrada por la izquierda y abierta por la derecha: a las
    /// 20:30 en punto empieza el de las 20:30, y a las 21:30 en punto ya le
    /// toca al siguiente. Con los dos bordes cerrados habría dos horarios
    /// marcados «en curso» a la vez.
    /// </remarks>
    [Theory]
    [InlineData(19, 45, SlotPhase.Upcoming)]
    [InlineData(20, 29, SlotPhase.Upcoming)]
    [InlineData(20, 30, SlotPhase.Current)]
    [InlineData(21, 29, SlotPhase.Current)]
    [InlineData(21, 30, SlotPhase.Past)]
    [InlineData(23, 00, SlotPhase.Past)]
    public void A_seating_is_current_for_exactly_its_own_hour(int hour, int minute, SlotPhase expected)
    {
        Assert.Equal(expected, SlotTiming.PhaseOf(At(20, 30), At(hour, minute)));
    }

    /// <summary>
    /// La última sentada de la noche no se da por pasada al cruzar las 00:00.
    /// </summary>
    /// <remarks>
    /// <c>TimeOnly.Add</c> da la vuelta a medianoche, así que un horario de
    /// las 23:30 se comparaba contra las 00:30 y a las 23:45 salía «ya pasó»
    /// estando en plena sentada. Un bar que cierre a la una lo habría
    /// enseñado mal cada noche.
    /// </remarks>
    [Fact]
    public void The_last_seating_of_the_night_does_not_wrap_around_midnight()
    {
        Assert.Equal(SlotPhase.Current, SlotTiming.PhaseOf(At(23, 30), At(23, 45)));
        Assert.Equal(SlotPhase.Upcoming, SlotTiming.PhaseOf(At(23, 30), At(0, 15)));
    }

    /// <summary>
    /// Una fecha que no es hoy no tiene horario en curso.
    /// </summary>
    /// <remarks>
    /// Sin reloj no se marca nada: teñir de pasada la agenda de ayer entera
    /// estorba justo cuando lo que se va a hacer es corregirla.
    /// </remarks>
    [Fact]
    public void A_date_that_is_not_today_has_no_current_seating()
    {
        Assert.Null(SlotTiming.PhaseOf(At(20, 30), null));
    }

    // ───────────────────────── estados y acciones ─────────────────────────

    /// <summary>
    /// Pendiente se confirma, confirmada se sienta, y lo que ya terminó no
    /// ofrece ningún botón.
    /// </summary>
    [Theory]
    [InlineData(TableStatus.Pending, TableStatus.Confirmed)]
    [InlineData(TableStatus.Confirmed, TableStatus.Seated)]
    [InlineData(TableStatus.Seated, null)]
    [InlineData(TableStatus.Cancelled, null)]
    [InlineData(TableStatus.NoShow, null)]
    public void The_one_click_button_follows_the_service(TableStatus from, TableStatus? expected)
    {
        Assert.Equal(expected, BookingWith(from).QuickTarget);
    }

    /// <summary>
    /// Una cancelación y un no-show <b>liberan la mesa</b>.
    /// </summary>
    /// <remarks>
    /// Si contaran para el aforo, el comedor diría «lleno» con media sala
    /// vacía, y la hostess rechazaría gente sin motivo.
    /// </remarks>
    [Theory]
    [InlineData(TableStatus.Pending, true)]
    [InlineData(TableStatus.Confirmed, true)]
    [InlineData(TableStatus.Seated, true)]
    [InlineData(TableStatus.Cancelled, false)]
    [InlineData(TableStatus.NoShow, false)]
    public void Only_live_reservations_take_up_seats(TableStatus status, bool occupies)
    {
        Assert.Equal(occupies, BookingWith(status).IsActive);
    }

    /// <summary>Cada estado tiene etiqueta, color e icono propios.</summary>
    [Fact]
    public void Every_status_reads_and_looks_different()
    {
        var labels = TableStatusText.All.Select(s => s.Label()).ToList();
        var colours = TableStatusText.All.Select(s => s.BadgeClass()).ToList();
        var icons = TableStatusText.All.Select(s => s.Icon()).ToList();

        Assert.All(labels, l => Assert.False(string.IsNullOrWhiteSpace(l)));
        Assert.Equal(labels.Count, labels.Distinct().Count());
        Assert.Equal(colours.Count, colours.Distinct().Count());
        Assert.Equal(icons.Count, icons.Distinct().Count());
    }

    /// <summary>
    /// Ningún color de estado usa las dos clases del tema que engañan.
    /// </summary>
    /// <remarks>
    /// <c>bg-secondary</c> suena neutro y aquí es naranja;
    /// <c>bg-light-transparent</c> fija el texto a un blanco que solo se lee
    /// en <c>:hover</c> —la lista de invitados se quedó con el título
    /// invisible por eso—. Es más barato vigilarlo que volver a descubrirlo.
    /// </remarks>
    [Fact]
    public void No_status_colour_uses_the_theme_classes_that_hide_text()
    {
        foreach (var css in TableStatusText.All.Select(s => s.BadgeClass()))
        {
            Assert.DoesNotContain("bg-secondary", css);
            Assert.DoesNotContain("bg-light-transparent", css);
        }
    }

    // ───────────────────────── notas de dieta ─────────────────────────

    /// <summary>El mismo chip pulsado dos veces se quita.</summary>
    [Fact]
    public void A_dietary_chip_toggles_instead_of_piling_up()
    {
        var once = DietaryChips.Toggle(null, "Vegano");
        var twice = DietaryChips.Toggle(once, "Vegano");

        Assert.Equal("Vegano", once);
        Assert.Equal("", twice);
    }

    /// <summary>Los chips se encadenan con el mismo separador que el resto.</summary>
    [Fact]
    public void Several_chips_chain_with_one_separator()
    {
        var notes = DietaryChips.Toggle(DietaryChips.Toggle(null, "Sin gluten"), "Alergia a nueces");

        Assert.Equal("Sin gluten · Alergia a nueces", notes);
        Assert.True(DietaryChips.Contains(notes, "Sin gluten"));
        Assert.True(DietaryChips.Contains(notes, "Alergia a nueces"));
    }

    /// <summary>
    /// Quitar el de en medio no parte el texto ni deja separadores sueltos.
    /// </summary>
    [Fact]
    public void Removing_a_middle_chip_leaves_the_text_clean()
    {
        var notes = "Sin gluten · Vegano · Alergia a nueces";

        Assert.Equal("Sin gluten · Alergia a nueces", DietaryChips.Toggle(notes, "Vegano"));
    }

    /// <summary>
    /// Lo escrito a mano sobrevive a pulsar un chip.
    /// </summary>
    /// <remarks>
    /// El textarea es la verdad: los chips solo ahorran teclear lo que más se
    /// repite, y «alergia al marisco salvo langostino» no cabe en ninguna lista
    /// cerrada.
    /// </remarks>
    [Fact]
    public void Free_text_survives_pressing_a_chip()
    {
        var notes = DietaryChips.Toggle("Alergia al marisco salvo langostino", "Vegano");

        Assert.Contains("Alergia al marisco salvo langostino", notes);
        Assert.Contains("Vegano", notes);
    }

    // ───────────────────────────── el filtro ─────────────────────────────

    /// <summary>
    /// «Activas» deja pasar las tres que ocupan mesa y ninguna baja.
    /// </summary>
    [Fact]
    public void The_default_filter_shows_the_service_and_not_the_cancellations()
    {
        var filter = new TableBookingFilter();

        Assert.True(filter.Matches(TableStatus.Pending));
        Assert.True(filter.Matches(TableStatus.Confirmed));
        Assert.True(filter.Matches(TableStatus.Seated));
        Assert.False(filter.Matches(TableStatus.Cancelled));
        Assert.False(filter.Matches(TableStatus.NoShow));
    }

    /// <summary>«Todas» no esconde nada.</summary>
    [Fact]
    public void Showing_all_hides_nothing()
    {
        var filter = new TableBookingFilter { Status = TableStatusFilter.All };

        Assert.All(TableStatusText.All, s => Assert.True(filter.Matches(s)));
    }

    /// <summary>
    /// La fecha no cuenta como filtro puesto.
    /// </summary>
    /// <remarks>
    /// Siempre hay una, así que si contara el botón de limpiar estaría
    /// encendido desde que se abre la pantalla y no significaría nada.
    /// </remarks>
    [Fact]
    public void The_date_alone_is_not_a_filter()
    {
        var plain = new TableBookingFilter { Date = new DateOnly(2026, 11, 30) };
        var narrowed = plain with { Status = TableStatusFilter.Seated };

        Assert.False(plain.HasFilters);
        Assert.True(narrowed.HasFilters);
    }

    /// <summary>Limpiar deja la fecha donde estaba.</summary>
    /// <remarks>
    /// Quitar los filtros y acabar en otro día obligaría a volver a navegar
    /// hasta el servicio que se estaba mirando.
    /// </remarks>
    [Fact]
    public void Clearing_the_filters_keeps_the_day()
    {
        var date = new DateOnly(2026, 12, 24);

        var cleared = new TableBookingFilter
        {
            Date = date,
            Search = "Toledo",
            Status = TableStatusFilter.NoShow,
            Period = MealPeriod.Dinner,
            VenueId = Guid.NewGuid()
        }.Cleared();

        Assert.Equal(date, cleared.Date);
        Assert.False(cleared.HasFilters);
    }

    // ───────────────────────── lo que la fila enseña ─────────────────────────

    /// <summary>
    /// Una mesa sin estancia es un visitante externo, no una estancia a medias.
    /// </summary>
    [Fact]
    public void A_table_without_a_stay_is_an_outside_visitor()
    {
        Assert.False(BookingWith(TableStatus.Confirmed).IsInHouse);

        var inHouse = BookingWith(TableStatus.Confirmed) with
        {
            BookingId = Guid.NewGuid(),
            StayCode = "AUR-2026-0087",
            StayUnitName = "Suite Aura"
        };

        Assert.True(inHouse.IsInHouse);
        Assert.Equal("En casa · Suite Aura (AUR-2026-0087)", inHouse.StayLabel);
    }

    /// <summary>Una persona no son «1 personas».</summary>
    [Fact]
    public void One_diner_reads_in_the_singular()
    {
        Assert.Equal("1 persona", BookingWith(TableStatus.Confirmed, party: 1).PartyLabel);
        Assert.Equal("4 personas", BookingWith(TableStatus.Confirmed, party: 4).PartyLabel);
    }

    /// <summary>Una nota en blanco no enciende la alerta de cocina.</summary>
    /// <remarks>
    /// El indicador de la cabecera cuenta estas notas. Si un espacio contara,
    /// cocina dejaría de fiarse del número, que es lo único que hace útil
    /// tenerlo.
    /// </remarks>
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("Sin gluten", true)]
    public void Only_real_notes_raise_the_kitchen_alert(string? notes, bool expected)
    {
        Assert.Equal(expected, BookingWith(TableStatus.Confirmed, notes: notes).HasDietaryNotes);
    }

    // ────────────────── los recuentos de la agenda por turno ──────────────────

    /// <summary>
    /// El resumen de un horario cuenta mesas vivas, no filas.
    /// </summary>
    /// <remarks>
    /// Una cancelación y un no-show siguen en la lista para poder revisarlos,
    /// pero contarlos como mesa diría que el comedor está más lleno de lo que
    /// está, que es el mismo error que ya libera el cupo en
    /// <see cref="TableBooking.IsActive"/>. Aquí había dos sitios donde
    /// equivocarse: el recuento de la cabecera y el del bloque.
    /// </remarks>
    [Fact]
    public void The_seating_summary_counts_live_tables_only()
    {
        var group = new SlotAgenda.SlotGroup(
            new SlotCapacity(At(20, 30), MealPeriod.Dinner, 9, 48),
            [
                BookingWith(TableStatus.Pending, party: 2),
                BookingWith(TableStatus.Confirmed, party: 3),
                BookingWith(TableStatus.Seated, party: 4),
                BookingWith(TableStatus.Cancelled, party: 6),
                BookingWith(TableStatus.NoShow, party: 8)
            ]);

        Assert.Equal(3, group.Tables);
        Assert.Equal(9, group.Guests);
        Assert.Equal(1, group.Pending);
        Assert.Equal(1, group.Seated);
    }

    /// <summary>
    /// La alergia de una mesa cancelada no se le canta a cocina.
    /// </summary>
    /// <remarks>
    /// Es el aviso rojo del bloque. Un «1 alergia» que viene de una mesa que
    /// no va a venir manda a preguntar por una comanda que no existe.
    /// </remarks>
    [Fact]
    public void A_cancelled_table_raises_no_kitchen_alert()
    {
        var group = new SlotAgenda.SlotGroup(
            new SlotCapacity(At(20, 30), MealPeriod.Dinner, 2, 48),
            [
                BookingWith(TableStatus.Cancelled, notes: "Alergia a mariscos"),
                BookingWith(TableStatus.Confirmed, notes: "Sin gluten")
            ]);

        Assert.Equal(1, group.Alerts);
        Assert.Equal("1 alergia", group.AlertsLabel);
    }

    /// <summary>
    /// La cabecera del restaurante suma sus horarios, sin recontar por su cuenta.
    /// </summary>
    /// <remarks>
    /// Dos recuentos del mismo día acabarían discrepando el día que cambie el
    /// criterio de qué mesa cuenta, y la cabecera es justo donde no se
    /// comprueba porque parece un rótulo.
    /// </remarks>
    [Fact]
    public void A_venue_header_adds_up_its_own_seatings()
    {
        var lunch = new SlotAgenda.SlotGroup(
            new SlotCapacity(At(13, 30), MealPeriod.Lunch, 4, 36),
            [BookingWith(TableStatus.Confirmed, party: 4)]);

        var dinner = new SlotAgenda.SlotGroup(
            new SlotCapacity(At(20, 30), MealPeriod.Dinner, 2, 36),
            [
                BookingWith(TableStatus.Pending, party: 2),
                BookingWith(TableStatus.Cancelled, party: 9)
            ]);

        var venue = new SlotAgenda.VenueGroup(VenueWith(36), [lunch, dinner]);

        Assert.Equal(2, venue.Tables);
        Assert.Equal(6, venue.Guests);
        Assert.Equal(1, venue.Pending);
        Assert.Equal("2 mesas", venue.TablesLabel);
        Assert.Equal("6 comensales", venue.GuestsLabel);
    }

    /// <summary>Un comensal solo no son «1 comensales».</summary>
    [Fact]
    public void A_single_diner_reads_in_the_singular_in_the_agenda()
    {
        var group = new SlotAgenda.SlotGroup(
            new SlotCapacity(At(20, 30), MealPeriod.Dinner, 1, 48),
            [BookingWith(TableStatus.Confirmed, party: 1)]);

        Assert.Equal("1 mesa", group.TablesLabel);
        Assert.Equal("1 comensal", group.GuestsLabel);
    }
}
