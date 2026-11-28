using AuraStay.Web.Features.Events.Agenda.Models;
using AuraStay.Web.Features.Events.Agenda.Services;
using Xunit;

namespace AuraStay.Tests.Events;

/// <summary>
/// La lógica pura de la agenda: dónde empieza una semana, qué fechas crea el
/// atajo de repetir y qué deja pasar el filtro.
/// </summary>
/// <remarks>
/// Son las tres cosas que se pueden equivocar en silencio. Un lunes mal
/// calculado mueve el cuadrante entero una casilla, y nadie lo nota hasta que
/// alguien busca el taller del jueves y le sale en miércoles.
/// </remarks>
public class AgendaTests
{
    // 2026-11-27 es viernes; la semana va del lunes 23 al domingo 29.
    private static readonly DateOnly Friday = new(2026, 11, 27);

    private static ActivityRow Row(
        DateOnly date,
        string title = "Yoga frente al mar",
        string? description = null,
        string? location = "Terraza Océano",
        int? capacity = 20,
        bool published = true) =>
        new(Guid.NewGuid(), title, description, date, new TimeOnly(7, 30), new TimeOnly(8, 30),
            location, capacity, published);

    // ───────────────── La semana empieza en lunes ─────────────────

    [Theory]
    [InlineData(23)] // lunes
    [InlineData(25)] // miércoles
    [InlineData(27)] // viernes
    [InlineData(29)] // domingo
    public void Week_starts_on_monday_for_every_day_of_that_week(int day)
    {
        var week = AgendaWeek.Of(new DateOnly(2026, 11, day));

        Assert.Equal(new DateOnly(2026, 11, 23), week.Monday);
        Assert.Equal(new DateOnly(2026, 11, 29), week.Sunday);
    }

    /// <summary>
    /// El domingo es el final de su semana, no el principio de la siguiente.
    /// </summary>
    /// <remarks>
    /// Es el caso que rompe si se usa <see cref="DayOfWeek"/> tal cual, que
    /// numera el domingo como 0.
    /// </remarks>
    [Fact]
    public void Sunday_closes_its_own_week()
    {
        var week = AgendaWeek.Of(new DateOnly(2026, 11, 29));

        Assert.Equal(new DateOnly(2026, 11, 23), week.Monday);
        Assert.True(week.Contains(new DateOnly(2026, 11, 29)));
        Assert.False(week.Contains(new DateOnly(2026, 11, 30)));
    }

    [Fact]
    public void Week_lists_seven_consecutive_days_from_monday()
    {
        var days = AgendaWeek.Of(Friday).Days.ToList();

        Assert.Equal(7, days.Count);
        Assert.Equal(new DateOnly(2026, 11, 23), days[0]);
        Assert.Equal(new DateOnly(2026, 11, 29), days[6]);
        Assert.Equal(DayOfWeek.Monday, days[0].DayOfWeek);
    }

    [Fact]
    public void Week_navigation_moves_whole_weeks()
    {
        var week = AgendaWeek.Of(Friday);

        Assert.Equal(new DateOnly(2026, 11, 16), week.Previous.Monday);
        Assert.Equal(new DateOnly(2026, 11, 30), week.Next.Monday);
    }

    [Fact]
    public void Range_label_repeats_the_month_only_when_the_week_straddles_two()
    {
        Assert.Equal("23 – 29 nov 2026", AgendaWeek.Of(Friday).RangeLabel());
        Assert.Equal("30 nov – 6 dic 2026", AgendaWeek.Of(new DateOnly(2026, 12, 1)).RangeLabel());
    }

    // ───────────────── El atajo de repetir ─────────────────

    [Fact]
    public void Without_repetition_only_its_own_date_is_created()
    {
        var draft = Draft(new DateOnly(2026, 11, 25), ActivityDraft.NoRepeat);

        Assert.Equal([new DateOnly(2026, 11, 25)], AgendaService.DatesFor(draft));
    }

    [Fact]
    public void Repetition_lands_on_the_marked_days_of_its_own_week()
    {
        // Miércoles 25, repitiendo viernes y sábado.
        var draft = Draft(new DateOnly(2026, 11, 25), [DayOfWeek.Friday, DayOfWeek.Saturday]);

        Assert.Equal(
            [new DateOnly(2026, 11, 25), new DateOnly(2026, 11, 27), new DateOnly(2026, 11, 28)],
            AgendaService.DatesFor(draft));
    }

    /// <summary>
    /// Marcar el día que ya tiene la actividad no la duplica.
    /// </summary>
    /// <remarks>
    /// Si no se deduplicara saldrían dos clases idénticas, a la misma hora y
    /// en el mismo sitio, sin nada en la pantalla que explicara por qué.
    /// </remarks>
    [Fact]
    public void Marking_its_own_weekday_does_not_create_a_second_copy()
    {
        var draft = Draft(new DateOnly(2026, 11, 25), [DayOfWeek.Wednesday]);

        Assert.Equal([new DateOnly(2026, 11, 25)], AgendaService.DatesFor(draft));
    }

    [Fact]
    public void Repetition_on_a_sunday_stays_inside_the_same_week()
    {
        // Lunes 23 repitiendo el domingo: el 29, no el 22.
        var draft = Draft(new DateOnly(2026, 11, 23), [DayOfWeek.Sunday]);

        Assert.Equal(
            [new DateOnly(2026, 11, 23), new DateOnly(2026, 11, 29)],
            AgendaService.DatesFor(draft));
    }

    private static ActivityDraft Draft(DateOnly date, IReadOnlyList<DayOfWeek> repeat) =>
        new(null, "Yoga frente al mar", null, date, new TimeOnly(7, 30), new TimeOnly(8, 30),
            "Terraza Océano", 20, true, repeat);

    // ───────────────── El filtro ─────────────────

    [Fact]
    public void Empty_filter_lets_everything_through()
    {
        var filter = new AgendaFilter();

        Assert.False(filter.HasAny);
        Assert.True(filter.Matches(Row(Friday.AddDays(-30)), Friday));
        Assert.True(filter.Matches(Row(Friday.AddDays(90)), Friday));
    }

    [Theory]
    [InlineData(AgendaPeriod.Today, 0, true)]
    [InlineData(AgendaPeriod.Today, 1, false)]
    [InlineData(AgendaPeriod.ThisWeek, 2, true)]   // domingo 29
    [InlineData(AgendaPeriod.ThisWeek, 3, false)]  // lunes 30, ya es otra semana
    [InlineData(AgendaPeriod.ThisWeek, -4, true)]  // lunes 23
    [InlineData(AgendaPeriod.Next30Days, 30, true)]
    [InlineData(AgendaPeriod.Next30Days, 31, false)]
    [InlineData(AgendaPeriod.Next30Days, -1, false)]
    [InlineData(AgendaPeriod.Past, -1, true)]
    [InlineData(AgendaPeriod.Past, 0, false)]      // hoy no es pasado
    public void Period_covers_the_days_it_names(AgendaPeriod period, int offset, bool expected)
    {
        var filter = new AgendaFilter { Period = period };

        Assert.Equal(expected, filter.Matches(Row(Friday.AddDays(offset)), Friday));
    }

    [Fact]
    public void Visibility_separates_published_from_drafts()
    {
        var published = Row(Friday, published: true);
        var draft = Row(Friday, published: false);

        var onlyPublished = new AgendaFilter { Visibility = AgendaVisibility.Published };
        var onlyDrafts = new AgendaFilter { Visibility = AgendaVisibility.Drafts };

        Assert.True(onlyPublished.Matches(published, Friday));
        Assert.False(onlyPublished.Matches(draft, Friday));
        Assert.False(onlyDrafts.Matches(published, Friday));
        Assert.True(onlyDrafts.Matches(draft, Friday));
    }

    [Fact]
    public void Search_also_looks_inside_the_description_and_the_location()
    {
        var row = Row(Friday,
            title: "Sunset DJ Sessions",
            description: "Música en vivo y coctelería de autor.",
            location: "Beach Club");

        Assert.True(new AgendaFilter { Search = "sunset" }.Matches(row, Friday));
        Assert.True(new AgendaFilter { Search = "coctelería" }.Matches(row, Friday));
        Assert.True(new AgendaFilter { Search = "beach" }.Matches(row, Friday));
        Assert.False(new AgendaFilter { Search = "yoga" }.Matches(row, Friday));
    }

    [Fact]
    public void Location_filter_is_exact_so_two_places_do_not_bleed_into_each_other()
    {
        var beach = Row(Friday, location: "Beach Club");
        var terrace = Row(Friday, location: "Terraza Océano");

        var filter = new AgendaFilter { Location = "Beach Club" };

        Assert.True(filter.Matches(beach, Friday));
        Assert.False(filter.Matches(terrace, Friday));
    }

    // ───────────────── Los indicadores ─────────────────

    [Fact]
    public void Kpis_count_the_whole_catalogue()
    {
        IReadOnlyList<ActivityRow> all =
        [
            Row(Friday),                                   // hoy
            Row(Friday, published: false),                 // hoy, borrador
            Row(Friday.AddDays(6)),                        // último día del horizonte
            Row(Friday.AddDays(7)),                        // ya fuera
            Row(Friday.AddDays(-1), capacity: null)        // pasada y sin cupo
        ];

        var kpis = AgendaKpis.From(all, Friday);

        Assert.Equal(2, kpis.Today);
        Assert.Equal(3, kpis.NextSevenDays);
        Assert.Equal(4, kpis.Published);
        Assert.Equal(5, kpis.Total);
        Assert.Equal("4 / 5", kpis.PublishedLabel);
        Assert.Equal(4, kpis.WithCapacity);
    }

    // ───────────────── Lo que se pinta en cada fila ─────────────────

    [Fact]
    public void A_row_without_an_end_time_shows_only_when_it_starts()
    {
        var open = new ActivityRow(Guid.NewGuid(), "Cine bajo las estrellas", null,
            Friday, new TimeOnly(20, 30), null, "Playa Privada", null, true);

        Assert.Equal("20:30", open.TimeLabel);
        Assert.Equal("Acceso libre", open.CapacityLabel);
        Assert.False(open.HasCapacity);
    }

    [Fact]
    public void When_places_a_row_against_today()
    {
        Assert.Equal(ActivityWhen.Today, Row(Friday).When(Friday));
        Assert.Equal(ActivityWhen.Upcoming, Row(Friday.AddDays(1)).When(Friday));
        Assert.Equal(ActivityWhen.Past, Row(Friday.AddDays(-1)).When(Friday));
    }
}
