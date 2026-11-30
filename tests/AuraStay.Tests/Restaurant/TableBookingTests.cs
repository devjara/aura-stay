using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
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
}
