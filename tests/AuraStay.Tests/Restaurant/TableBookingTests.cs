using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableBookings;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;
using AuraStay.Web.Features.Restaurant.TableBookings.Services;
using Xunit;

namespace AuraStay.Tests.Restaurant;

/// <summary>
/// La lógica pura de las reservas de mesa: el reparto de horarios de un turno,
/// los umbrales del aforo, los chips de dieta y lo que cada estado deja hacer.
/// </summary>
public class TableBookingTests
{
    private static TimeOnly At(int hour, int minute = 0) => new(hour, minute);

    private static readonly DayOfWeek[] EveryDay = [.. Enum.GetValues<DayOfWeek>()];

    private static Venue VenueWith(int capacity, params VenueSchedule[] schedules) =>
        new(Guid.NewGuid(), "Centro", "Cocina", "Casual", capacity, null, true, schedules, false);

    private static TableBooking BookingWith(TableStatus status, int party = 2, string? notes = null) =>
        new(Guid.NewGuid(), Guid.NewGuid(), new DateOnly(2026, 11, 30), At(20, 30),
            party, "Alguien", null, null, notes, status, DateTime.UtcNow);

    /// <summary>
    /// El caso que falló: el turno empieza a las 18:30 y las sentadas van a y
    /// media, no en punto.
    /// </summary>
    [Fact]
    public void Seatings_start_when_the_shift_opens_and_not_on_the_hour()
    {
        var dinner = new VenueSchedule(MealTags.Dinner, EveryDay, At(18, 30), At(23, 0));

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
        var lunch = new VenueSchedule(MealTags.Lunch, EveryDay, At(13, 0), At(16, 30));

        Assert.Equal([At(13, 0), At(14, 0), At(15, 0)], SlotPlan.Of(lunch));
    }

    /// <summary>
    /// Un turno de menos de una hora no ofrece ninguna sentada, en vez de
    /// ofrecer una que no cabe.
    /// </summary>
    [Fact]
    public void A_shift_shorter_than_one_seating_offers_nothing()
    {
        var sliver = new VenueSchedule(MealTags.Breakfast, EveryDay, At(7, 0), At(7, 30));

        Assert.Empty(SlotPlan.Of(sliver));
    }

    /// <summary>
    /// Un turno con el cierre antes de la apertura no se reparte: se descarta.
    /// </summary>
    [Fact]
    public void An_invalid_shift_offers_nothing()
    {
        var backwards = new VenueSchedule(MealTags.Dinner, EveryDay, At(22, 0), At(19, 0));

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
            MealTags.Dinner,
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
    [Fact]
    public void The_day_is_laid_out_in_chronological_order()
    {
        var venue = VenueWith(
            48,
            new VenueSchedule(MealTags.Dinner, EveryDay, At(19, 0), At(22, 0)),
            new VenueSchedule(MealTags.Breakfast, EveryDay, At(7, 0), At(9, 0)));

        var slots = SlotPlan.For(venue, new DateOnly(2026, 11, 30));

        Assert.Equal([At(7, 0), At(8, 0), At(19, 0), At(20, 0), At(21, 0)], slots.Select(s => s.Slot));
        Assert.Equal(MealTags.Breakfast, slots[0].Service);
        Assert.Equal(MealTags.Dinner, slots[^1].Service);
    }

    /// <summary>
    /// Quien llega sin reserva se sienta a cualquier minuto, y ocupa lugar en el horario que ya empezó.
    /// </summary>
    [Fact]
    public void A_walk_in_takes_the_seats_of_the_seating_under_way()
    {
        TimeOnly[] hours = [At(13, 0), At(14, 0), At(18, 30)];

        Assert.Equal(At(13, 0), SlotPlan.SlotOf(hours, At(13, 59)));
        Assert.Equal(At(14, 0), SlotPlan.SlotOf(hours, At(14, 0)));
        Assert.Null(SlotPlan.SlotOf(hours, At(12, 59)));
        Assert.Null(SlotPlan.SlotOf(hours, At(15, 0)));
    }

    /// <summary>
    /// Una mesa que se alarga resta lugares en el horario en curso, pero no en los que faltan ni en otro día.
    /// </summary>
    [Fact]
    public void A_table_still_seated_takes_seats_in_the_seating_under_way()
    {
        var venue = VenueWith(20, new VenueSchedule(MealTags.Dinner, EveryDay, At(18, 0), At(22, 0)));
        TableBooking[] day =
        [
            BookingWith(TableStatus.Seated, 5) with { Slot = At(18, 10) },
            BookingWith(TableStatus.Released, 4) with { Slot = At(18, 10) },
            BookingWith(TableStatus.Confirmed, 3) with { Slot = At(18, 0) },
            BookingWith(TableStatus.Seated, 2) with { Slot = At(20, 15) }
        ];

        var slots = TableBookingRules.Slots(venue, day[0].Date, day, At(20, 30));

        Assert.Equal([8, 0, 7, 0], slots.Select(s => s.Booked));
        Assert.Equal([0, 0, 5, 0], slots.Select(s => s.Staying));
        Assert.Equal("5 siguen de otra hora", slots[2].StayingLabel);
        Assert.Equal([8, 0, 2, 0], TableBookingRules.Slots(venue, day[0].Date, day, null).Select(s => s.Booked));
    }

    /// <summary>
    /// Una hora que ningún turno cubre no pertenece a ninguno.
    /// </summary>
    [Fact]
    public void An_hour_outside_every_shift_belongs_to_no_period()
    {
        var venue = VenueWith(48, new VenueSchedule(MealTags.Dinner, EveryDay, At(19, 0), At(23, 0)));

        Assert.Equal(MealTags.Dinner, SlotPlan.ServiceAt(venue, At(20, 0)));
        Assert.Null(SlotPlan.ServiceAt(venue, At(17, 0)));
    }

    /// <summary>
    /// Los tres colores de la barra se deciden en los mismos dos umbrales.
    /// </summary>
    [Theory]
    [InlineData(0, 48, "Disponible")]
    [InlineData(38, 48, "Disponible")]
    [InlineData(39, 48, "Casi lleno")]
    [InlineData(48, 48, "Lleno")]
    public void Capacity_crosses_from_available_to_nearly_full_at_eighty_per_cent(
        int booked, int max, string expected)
    {
        var slot = new SlotCapacity(At(20, 30), MealTags.Dinner, booked, max);

        Assert.Equal(expected, slot.Label);
    }

    /// <summary>
    /// Un turno sobrepasado dice «lleno», no «quedan menos seis».
    /// </summary>
    [Fact]
    public void An_overbooked_slot_never_reports_negative_seats()
    {
        var slot = new SlotCapacity(At(20, 30), MealTags.Dinner, 54, 48);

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
        var slot = new SlotCapacity(At(13, 0), MealTags.Lunch, 0, 0);

        Assert.Equal(0, slot.Percent);
        Assert.False(slot.IsFull);
    }

    private static readonly DateOnly Wednesday = new(2026, 12, 30);

    private static readonly Venue Dinner = VenueWith(20, new VenueSchedule(MealTags.Dinner, [DayOfWeek.Wednesday, DayOfWeek.Thursday], At(18, 30), At(23, 0)));

    /// <summary>Se llega a cualquier minuto del servicio, hasta una hora antes del cierre.</summary>
    [Theory]
    [InlineData(18, 30, true)]
    [InlineData(20, 47, true)]
    [InlineData(22, 0, true)]
    [InlineData(18, 29, false)]
    [InlineData(22, 1, false)]
    public void A_table_can_arrive_at_any_minute_of_the_service(int hour, int minute, bool valid) =>
        Assert.Equal(valid, TableBookingRules.ValidateTime(Dinner, Wednesday, At(hour, minute), Wednesday.ToDateTime(At(9))) is null);

    /// <summary>Hoy no se reserva para una hora que ya pasó; mañana sí a esa misma hora.</summary>
    [Fact]
    public void A_time_that_already_passed_is_refused_only_today()
    {
        var now = Wednesday.ToDateTime(At(20, 10));

        Assert.Equal("Esa hora ya pasó.", TableBookingRules.ValidateTime(Dinner, Wednesday, At(20, 5), now));
        Assert.Null(TableBookingRules.ValidateTime(Dinner, Wednesday, At(20, 10), now));
        Assert.Null(TableBookingRules.ValidateTime(Dinner, Wednesday.AddDays(1), At(20, 5), now));
    }

    /// <summary>Una mesa sentada fuera de horario se puede seguir corrigiendo sin moverla.</summary>
    [Fact]
    public void The_time_a_booking_already_had_is_kept()
    {
        var original = new ArrivalPoint(Dinner.Id, Wednesday, At(17, 15));
        var now = Wednesday.ToDateTime(At(21));

        Assert.Null(TableBookingRules.ValidateTime(Dinner, Wednesday, At(17, 15), now, original));
        Assert.NotNull(TableBookingRules.ValidateTime(Dinner, Wednesday, At(17, 20), now, original));
        Assert.Null(TableBookingRules.ValidateTime(Dinner, Wednesday, At(19), now, original));
    }

    [Fact]
    public void A_closed_day_offers_no_arrivals()
    {
        var friday = Wednesday.AddDays(2);

        Assert.Empty(SlotPlan.WindowsFor(Dinner, friday));
        Assert.Contains("no abre", TableBookingRules.ValidateTime(Dinner, friday, At(20), Wednesday.ToDateTime(At(9))));
        Assert.Equal(5, SlotPlan.ClosedDaysOf(Dinner).Count);
        Assert.DoesNotContain(DayOfWeek.Wednesday, SlotPlan.ClosedDaysOf(Dinner));
    }

    /// <summary>El contacto es opcional, pero lo que se escribe tiene que servir.</summary>
    [Theory]
    [InlineData(null, true)]
    [InlineData("", true)]
    [InlineData("+52 984 123 4567", true)]
    [InlineData("12345", false)]
    [InlineData("1234567890123456", false)]
    public void A_phone_needs_enough_digits(string? phone, bool valid) =>
        Assert.Equal(valid, TableBookingRules.ValidatePhone(phone) is null);

    [Theory]
    [InlineData(null, true)]
    [InlineData("camila@ejemplo.com", true)]
    [InlineData("camila", false)]
    [InlineData("camila@ejemplo", false)]
    [InlineData("camila@ejemplo.", false)]
    [InlineData("cami la@ejemplo.com", false)]
    public void An_email_needs_a_full_address(string? email, bool valid) =>
        Assert.Equal(valid, TableBookingRules.ValidateEmail(email) is null);

    /// <summary>Un servicio de más de doce horas se reparte en dos vueltas: si no, dos horas caerían en el mismo punto.</summary>
    [Fact]
    public void A_long_service_needs_two_turns_of_the_clock()
    {
        var single = ClockFace.Of([new ArrivalWindow(MealTags.Dinner, At(18, 30), At(22))]);
        var split = ClockFace.Of([new ArrivalWindow(MealTags.Lunch, At(8, 30), At(22))]);

        Assert.Equal(MealTags.Dinner.Name, Assert.Single(single).Name);
        Assert.Equal([(At(8, 30), At(19, 59)), (At(20), At(22))], split.Select(f => (f.First, f.Last)));
        Assert.All(split, face => Assert.Equal(face.Hours.Count(), face.Hours.Select(h => h % 12).Distinct().Count()));
    }

    /// <summary>
    /// La tarjeta dice lo más urgente del día, y calla lo que ya pasó.
    /// </summary>
    [Fact]
    public void The_state_names_the_tightest_hour_still_ahead()
    {
        SlotCapacity Slot(int hour, int booked) => new(At(hour, 0), MealTags.Dinner, booked, 10);
        string State(TimeOnly? now, params SlotCapacity[] slots) => Occupied(slots).StateAt(now).Text;

        Assert.Equal("No abre este día", State(null));
        Assert.Equal("Hay lugar todo el día", State(null, Slot(19, 0), Slot(20, 7)));
        Assert.Equal("Casi lleno a las 20:00", State(null, Slot(19, 0), Slot(20, 9)));
        Assert.Equal("Lleno a las 21:00", State(null, Slot(20, 9), Slot(21, 10)));
        Assert.Equal("Lleno en 2 horas", State(null, Slot(19, 0), Slot(20, 10), Slot(21, 10)));
        Assert.Equal("Lleno todo el día", State(null, Slot(20, 10), Slot(21, 10)));
        Assert.Equal("Hay lugar", State(At(20, 30), Slot(19, 10), Slot(20, 4)));
        Assert.Equal("Terminó por hoy", State(At(22, 0), Slot(19, 10), Slot(20, 4)));
    }

    private static VenueOccupancy Occupied(params SlotCapacity[] slots) =>
        new(Guid.NewGuid(), "Brasa", "Parrilla", new("peach", "mesa.webp"), 1, 1, slots);

    /// <summary>Un restaurante con una sola mesa no tiene «1 mesas».</summary>
    [Fact]
    public void A_venue_with_one_table_reads_in_the_singular()
    {
        var one = Occupied();

        Assert.Equal("1 comensal", one.GuestsLabel);
        Assert.Equal("1 mesa", one.ReservationsLabel);
    }

    /// <summary>
    /// El cerrado dice cuándo vuelve, y se calla si no lo sabe.
    /// </summary>
    [Fact]
    public void A_closed_card_promises_a_reopening_only_when_there_is_one()
    {
        Assert.Equal("Abre el martes a las 18:30", (Occupied() with { NextOpening = new DateTime(2026, 12, 1, 18, 30, 0) }).NextOpeningLabel);
        Assert.Equal("Sin horarios esta semana", Occupied().NextOpeningLabel);
    }

    /// <summary>
    /// En la agenda se enseña lo que queda, en singular cuando queda uno.
    /// </summary>
    [Theory]
    [InlineData(32, 48, "Quedan 16 lugares")]
    [InlineData(47, 48, "Queda 1 lugar")]
    [InlineData(48, 48, "Sin lugares")]
    [InlineData(54, 48, "Sin lugares")]
    public void The_agenda_headlines_the_seats_that_are_left(int booked, int max, string expected)
    {
        var slot = new SlotCapacity(At(20, 30), MealTags.Dinner, booked, max);

        Assert.Equal(expected, slot.RemainingLabel);
    }

    /// <summary>
    /// Las cuatro señales del cupo cuentan la misma historia.
    /// </summary>
    [Theory]
    [InlineData(10, 48, "success")]
    [InlineData(39, 48, "warning")]
    [InlineData(48, 48, "danger")]
    public void Every_capacity_cue_agrees_on_the_colour(int booked, int max, string colour)
    {
        var slot = new SlotCapacity(At(20, 30), MealTags.Dinner, booked, max);

        Assert.Contains(colour, slot.BadgeClass);
        Assert.Equal($"bg-{colour}", slot.BarClass);
        Assert.Equal($"border-{colour}", slot.BorderClass);
        Assert.Equal($"text-{colour}", slot.TextClass);
    }

    /// <summary>
    /// Un horario está en curso durante su hora, y ni un minuto más.
    /// </summary>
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
    [Fact]
    public void The_last_seating_of_the_night_does_not_wrap_around_midnight()
    {
        Assert.Equal(SlotPhase.Current, SlotTiming.PhaseOf(At(23, 30), At(23, 45)));
        Assert.Equal(SlotPhase.Upcoming, SlotTiming.PhaseOf(At(23, 30), At(0, 15)));
    }

    /// <summary>
    /// Una fecha que no es hoy no tiene horario en curso.
    /// </summary>
    [Fact]
    public void A_date_that_is_not_today_has_no_current_seating()
    {
        Assert.Null(SlotTiming.PhaseOf(At(20, 30), null));
    }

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
    [Fact]
    public void No_status_colour_uses_the_theme_classes_that_hide_text()
    {
        foreach (var css in TableStatusText.All.Select(s => s.BadgeClass()))
        {
            Assert.DoesNotContain("bg-secondary", css);
            Assert.DoesNotContain("bg-light-transparent", css);
        }
    }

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
    [Fact]
    public void Free_text_survives_pressing_a_chip()
    {
        var notes = DietaryChips.Toggle("Alergia al marisco salvo langostino", "Vegano");

        Assert.Contains("Alergia al marisco salvo langostino", notes);
        Assert.Contains("Vegano", notes);
    }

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
    [Fact]
    public void The_date_alone_is_not_a_filter()
    {
        var plain = new TableBookingFilter { Date = new DateOnly(2026, 11, 30) };
        var narrowed = plain with { Status = TableStatusFilter.Seated };

        Assert.False(plain.HasFilters);
        Assert.True(narrowed.HasFilters);
    }

    /// <summary>Limpiar deja la fecha donde estaba.</summary>
    [Fact]
    public void Clearing_the_filters_keeps_the_day()
    {
        var date = new DateOnly(2026, 12, 24);

        var cleared = new TableBookingFilter
        {
            Date = date,
            Search = "Toledo",
            Status = TableStatusFilter.NoShow,
            ServiceId = MealTags.Dinner.Id,
            VenueId = Guid.NewGuid()
        }.Cleared();

        Assert.Equal(date, cleared.Date);
        Assert.False(cleared.HasFilters);
    }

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
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("   ", false)]
    [InlineData("Sin gluten", true)]
    public void Only_real_notes_raise_the_kitchen_alert(string? notes, bool expected)
    {
        Assert.Equal(expected, BookingWith(TableStatus.Confirmed, notes: notes).HasDietaryNotes);
    }

    /// <summary>
    /// El resumen de un horario cuenta mesas vivas, no filas.
    /// </summary>
    [Fact]
    public void The_seating_summary_counts_live_tables_only()
    {
        var group = new SlotAgenda.SlotGroup(
            new SlotCapacity(At(20, 30), MealTags.Dinner, 9, 48),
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
    [Fact]
    public void A_cancelled_table_raises_no_kitchen_alert()
    {
        var group = new SlotAgenda.SlotGroup(
            new SlotCapacity(At(20, 30), MealTags.Dinner, 2, 48),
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
    [Fact]
    public void A_venue_header_adds_up_its_own_seatings()
    {
        var lunch = new SlotAgenda.SlotGroup(
            new SlotCapacity(At(13, 30), MealTags.Lunch, 4, 36),
            [BookingWith(TableStatus.Confirmed, party: 4)]);

        var dinner = new SlotAgenda.SlotGroup(
            new SlotCapacity(At(20, 30), MealTags.Dinner, 2, 36),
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
            new SlotCapacity(At(20, 30), MealTags.Dinner, 1, 48),
            [BookingWith(TableStatus.Confirmed, party: 1)]);

        Assert.Equal("1 mesa", group.TablesLabel);
        Assert.Equal("1 comensal", group.GuestsLabel);
    }
}
