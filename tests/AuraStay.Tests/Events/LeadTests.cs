using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Events.Leads.Models;
using AuraStay.Web.Features.Events.Leads.Services;
using Xunit;

namespace AuraStay.Tests.Events;

/// <summary>
/// La lógica pura de la bandeja de solicitudes: qué deja pasar el filtro,
/// qué cuentan los indicadores y qué dice el resumen que se le copia al
/// cliente.
/// </summary>
public class LeadTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);

    /// <summary>Los impuestos se suman a la renta y al hospedaje; con cero, el total no cambia.</summary>
    [Fact]
    public void Taxes_are_added_only_when_a_rate_is_set()
    {
        var row = Row() with { VenueFee = 1000m, Lodging = 233.33m, Paid = 500m };
        Assert.Equal((1233.33m, 733.33m), (row.Total, row.Owed));

        var taxed = row with { TaxRatePercent = 16m };
        Assert.Equal((197.33m, 1430.66m, 930.66m), (taxed.Taxes, taxed.Total, taxed.Owed));
    }

    private static InquiryRow Row(
        int days = 10,
        PrivateEventType type = PrivateEventType.Wedding,
        InquiryStatus status = InquiryStatus.New,
        int guests = 60,
        string title = "Boda Sofía & Marc",
        string client = "Sofía Rivera",
        string email = "sofia.rivera@ejemplo.com",
        string? phone = "+52 998 114 2208",
        bool blocks = true,
        Guid? assignedTo = null,
        string? assignedName = null) =>
        new(Guid.NewGuid(), title, type, Today.AddDays(days), guests, client, email, phone,
            null, blocks, status, assignedTo, assignedName, DateTime.UtcNow);

    /// <summary>Lo descartado y lo que ya pasó y está pagado no estorban; lo que aún se debe, sí se ve.</summary>
    [Fact]
    public void Current_hides_only_what_is_closed()
    {
        var filter = new LeadFilter();

        Assert.True(filter.Matches(Row(-3, status: InquiryStatus.Confirmed) with { VenueFee = 1000m, Paid = 400m }, Today));
        Assert.False(filter.Matches(Row(-3, status: InquiryStatus.Confirmed) with { VenueFee = 1000m, Paid = 1000m }, Today));
        Assert.True(filter.Matches(Row(-3), Today));
        Assert.False(filter.Matches(Row(status: InquiryStatus.Discarded), Today));
    }

    /// <summary>
    /// «Abiertas» es Nuevas más En revisión, y nada más.
    /// </summary>
    [Theory]
    [InlineData(InquiryStatus.New, true)]
    [InlineData(InquiryStatus.InReview, true)]
    [InlineData(InquiryStatus.Confirmed, false)]
    [InlineData(InquiryStatus.Discarded, false)]
    public void Open_covers_new_and_in_review_only(InquiryStatus status, bool expected)
    {
        Assert.Equal(expected, StatusFilterText.Matches(StatusFilter.Open, status));
    }

    [Fact]
    public void All_lets_every_status_through()
    {
        Assert.All(
            StatusText.All,
            status => Assert.True(StatusFilterText.Matches(StatusFilter.All, status)));
    }

    [Fact]
    public void The_filter_starts_on_current_and_does_not_count_as_a_filter()
    {
        var filter = new LeadFilter();

        Assert.Equal(StatusFilter.Current, filter.Status);
        Assert.False(filter.HasAny);
    }

    [Theory]
    [InlineData(LeadHorizon.Next30Days, 30, true)]
    [InlineData(LeadHorizon.Next30Days, 31, false)]
    [InlineData(LeadHorizon.Next30Days, -1, false)]
    [InlineData(LeadHorizon.Next90Days, 90, true)]
    [InlineData(LeadHorizon.Next90Days, 91, false)]
    [InlineData(LeadHorizon.All, -400, true)]
    public void Horizon_covers_the_days_it_names(LeadHorizon horizon, int days, bool expected)
    {
        var filter = new LeadFilter { Status = StatusFilter.All, Horizon = horizon };

        Assert.Equal(expected, filter.Matches(Row(days), Today));
    }

    /// <summary>«Este año» es el año natural, también hacia atrás.</summary>
    [Fact]
    public void This_year_includes_what_already_happened_this_year()
    {
        var filter = new LeadFilter { Status = StatusFilter.All, Horizon = LeadHorizon.ThisYear };

        Assert.True(filter.Matches(Row(-60), Today));

        Assert.False(filter.Matches(Row(400), Today));
    }

    [Fact]
    public void Search_looks_at_title_client_email_and_phone()
    {
        var row = Row();
        var filter = (string needle) =>
            new LeadFilter { Status = StatusFilter.All, Search = needle }.Matches(row, Today);

        Assert.True(filter("sofía"));
        Assert.True(filter("Rivera"));
        Assert.True(filter("ejemplo.com"));
        Assert.True(filter("114 2208"));
        Assert.False(filter("corporativo"));
    }

    [Fact]
    public void Unassigned_is_its_own_option_and_not_a_coordinator()
    {
        var who = Guid.NewGuid();
        var mine = Row(assignedTo: who, assignedName: "Recepción");
        var orphan = Row();

        var unassigned = new LeadFilter { Status = StatusFilter.All, Coordinator = LeadFilter.Unassigned };
        var byPerson = new LeadFilter { Status = StatusFilter.All, Coordinator = who.ToString() };

        Assert.True(unassigned.Matches(orphan, Today));
        Assert.False(unassigned.Matches(mine, Today));
        Assert.True(byPerson.Matches(mine, Today));
        Assert.False(byPerson.Matches(orphan, Today));
    }

    [Fact]
    public void Type_filter_separates_the_four_kinds()
    {
        var wedding = Row(type: PrivateEventType.Wedding);
        var corporate = Row(type: PrivateEventType.Corporate);

        var filter = new LeadFilter { Status = StatusFilter.All, Type = PrivateEventType.Wedding };

        Assert.True(filter.Matches(wedding, Today));
        Assert.False(filter.Matches(corporate, Today));
    }

    /// <summary>
    /// Lo que se debe cuenta aunque el evento ya haya pasado, y quien pagó de más no resta.
    /// </summary>
    [Fact]
    public void Money_separates_what_is_in_play_from_what_is_owed()
    {
        IReadOnlyList<InquiryRow> all =
        [
            Row(status: InquiryStatus.New) with { VenueFee = 5000m },
            Row(status: InquiryStatus.InReview) with { VenueFee = 1000m, Lodging = 2000m },
            Row(status: InquiryStatus.Confirmed) with { VenueFee = 10000m, Paid = 4000m },
            Row(-2, status: InquiryStatus.Confirmed) with { VenueFee = 3000m, Paid = 1000m },
            Row(status: InquiryStatus.Confirmed) with { VenueFee = 100m, Paid = 900m },
            Row(status: InquiryStatus.Discarded) with { VenueFee = 99999m }
        ];

        var kpis = LeadKpis.From(all, Today, DateTime.UtcNow);

        Assert.Equal(8000m, kpis.InPlay);
        Assert.Equal(10100m, kpis.ConfirmedTotal);
        Assert.Equal(8000m, kpis.Owed);
        Assert.Equal(2, kpis.OwingCount);
    }

    /// <summary>A las 24 horas exactas ya es tarde, y solo para lo que nadie ha tomado.</summary>
    [Theory]
    [InlineData(23, InquiryStatus.New, false)]
    [InlineData(24, InquiryStatus.New, true)]
    [InlineData(72, InquiryStatus.InReview, false)]
    public void Late_starts_at_a_day_without_an_answer(int hours, InquiryStatus status, bool expected)
    {
        var row = Row(status: status);

        Assert.Equal(expected, row.IsLate(row.CreatedAtUtc.AddHours(hours)));
    }

    /// <summary>Todos los tipos tienen nombre e icono propios: ninguno cae en el de otro.</summary>
    [Fact]
    public void Every_type_has_its_own_name_and_icon()
    {
        Assert.Equal(EventTypeText.All.Count, EventTypeText.All.Select(EventTypeText.Label).Distinct().Count());
        Assert.Equal(EventTypeText.All.Count, EventTypeText.All.Select(EventTypeText.Icon).Distinct().Count());
    }

    [Theory]
    [InlineData(10, 8, "10 lugares: caben todos")]
    [InlineData(10, 11, "10 lugares: 1 se va a dormir a otro lado")]
    [InlineData(10, 15, "10 lugares: 5 se van a dormir a otro lado")]
    public void The_places_say_who_does_not_fit(int places, int guests, string expected)
    {
        var plan = new EventPlan(Guid.NewGuid(), [new(Guid.NewGuid(), "Cabaña 1", places, 1000m, true, false, null), new(Guid.NewGuid(), "Cabaña 2", 4, 1000m, false, false, null)],
            [], new EventRule(PrivateEventType.Birthday), []);

        Assert.Equal(expected, plan.PlacesLabel(guests));
    }

    [Fact]
    public void Upcoming_confirmed_ignores_what_already_passed()
    {
        IReadOnlyList<InquiryRow> all =
        [
            Row(5, status: InquiryStatus.Confirmed, guests: 60),
            Row(-5, status: InquiryStatus.Confirmed, guests: 999),
            Row(0, status: InquiryStatus.Confirmed, guests: 12),
            Row(8, status: InquiryStatus.New, guests: 500)
        ];

        var kpis = LeadKpis.From(all, Today, DateTime.UtcNow);

        Assert.Equal(2, kpis.UpcomingConfirmed);
        Assert.Equal(72, kpis.UpcomingGuests);
    }

    [Fact]
    public void Needs_attention_only_when_something_is_unanswered()
    {
        Assert.True(LeadKpis.From([Row(status: InquiryStatus.New)], Today, DateTime.UtcNow).NeedsAttention);
        Assert.False(LeadKpis.From([Row(status: InquiryStatus.Confirmed)], Today, DateTime.UtcNow).NeedsAttention);
    }

    [Theory]
    [InlineData(20, false)]
    [InlineData(21, true)]
    public void Group_starts_above_the_threshold(int guests, bool expected)
    {
        Assert.Equal(expected, Row(guests: guests).IsGroup);
        Assert.Equal(20, InquiryRow.GroupThreshold);
    }

    [Theory]
    [InlineData(-1, "Pasada")]
    [InlineData(0, "Es hoy")]
    [InlineData(1, "Mañana")]
    [InlineData(18, "En 18 días")]
    public void Countdown_reads_as_a_person_would_say_it(int days, string expected)
    {
        Assert.Equal(expected, Row(days).CountdownLabel(Today));
    }

    [Theory]
    [InlineData("Valeria Sosa", "VS")]
    [InlineData("Recepción", "R")]
    [InlineData("Ana María Ruiz", "AR")]
    public void Coordinator_initials_take_the_first_and_last_name(string name, string expected)
    {
        Assert.Equal(
            expected,
            Row(assignedTo: Guid.NewGuid(), assignedName: name).CoordinatorInitials);
    }

    [Theory]
    [InlineData("Fernanda Caballero", "FC")]
    [InlineData("Giulia", "G")]
    [InlineData("Ana María Ruiz", "AR")]
    public void Client_initials_come_from_the_client(string name, string expected)
    {
        Assert.Equal(expected, Row(client: name).ClientInitials);
    }

    /// <summary>
    /// Un número internacional conserva su propia lada.
    /// </summary>
    [Theory]
    [InlineData("+39 348 221 7745", "393482217745")]
    [InlineData("+1 305 555 0123", "13055550123")]
    [InlineData("+52 55 2240 7781", "525522407781")]
    public void A_phone_with_a_plus_keeps_its_own_dial_code(string phone, string expected)
    {
        Assert.Equal(expected, Row(phone: phone).WhatsAppDigits);
    }

    /// <summary>Sin «+» es un número nacional, y ahí sí manda el país por defecto.</summary>
    [Fact]
    public void A_national_phone_gets_the_Mexican_dial_code()
    {
        Assert.Equal("525522407781", Row(phone: "55 2240 7781").WhatsAppDigits);
    }

    /// <summary>
    /// Lo que no da un enlace. Más vale un botón apagado que uno que marca a
    /// un desconocido.
    /// </summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("+39 348")]
    [InlineData("12345")]
    public void An_unusable_phone_produces_no_link(string? phone)
    {
        var row = Row(phone: phone);

        Assert.Equal("", row.WhatsAppDigits);
        Assert.False(row.HasReachablePhone);
    }

    /// <summary>
    /// Las dos iniciales son de personas distintas, y eso es el punto.
    /// </summary>
    [Fact]
    public void Client_and_coordinator_initials_are_not_confused()
    {
        var row = Row(
            client: "Fernanda Caballero",
            assignedTo: Guid.NewGuid(),
            assignedName: "Recepción");

        Assert.Equal("FC", row.ClientInitials);
        Assert.Equal("R", row.CoordinatorInitials);
    }

    [Fact]
    public void An_unassigned_row_says_so_instead_of_showing_initials()
    {
        var row = Row();

        Assert.False(row.IsAssigned);
        Assert.Equal("Sin asignar", row.CoordinatorLabel);
    }

    [Fact]
    public void The_clash_message_names_the_wedding_that_took_the_date()
    {
        var clash = new WeddingClash(Guid.NewGuid(), "Boda Sofía & Marc", new DateOnly(2026, 12, 15));

        Assert.Equal(
            "Ya existe una boda confirmada para el 15 dic 2026 (Boda Sofía & Marc). "
            + "Solo se permite una boda confirmada por día.",
            clash.Message);
    }

    [Fact]
    public void The_summary_greets_by_first_name_and_states_the_booking()
    {
        var summary = LeadService.Summary(Row(18, status: InquiryStatus.InReview, guests: 90));

        Assert.StartsWith("Hola Sofía,", summary);
        Assert.Contains("90 personas", summary);
        Assert.Contains("Estamos revisando la disponibilidad", summary);
    }

    [Fact]
    public void The_summary_changes_with_the_status()
    {
        Assert.Contains(
            "ya está confirmada",
            LeadService.Summary(Row(status: InquiryStatus.Confirmed)));

        Assert.Contains(
            "no podemos atender esa fecha",
            LeadService.Summary(Row(status: InquiryStatus.Discarded)));
    }

    /// <summary>El resumen no promete importes: la solicitud no es una cotización.</summary>
    [Fact]
    public void The_summary_quotes_no_prices()
    {
        var summary = LeadService.Summary(Row(status: InquiryStatus.Confirmed, guests: 65));

        Assert.DoesNotContain("$", summary);
        Assert.DoesNotContain("precio", summary, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void The_summary_names_the_coordinator_only_when_there_is_one()
    {
        Assert.Contains(
            "Tu coordinador asignado es Recepción",
            LeadService.Summary(Row(assignedTo: Guid.NewGuid(), assignedName: "Recepción")));

        Assert.DoesNotContain("coordinador asignado", LeadService.Summary(Row()));
    }

    [Fact]
    public void One_guest_is_not_written_in_plural()
    {
        Assert.Contains("1 persona.", LeadService.Summary(Row(guests: 1)));
    }
}
