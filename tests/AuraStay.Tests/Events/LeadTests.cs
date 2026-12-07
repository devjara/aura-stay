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
    public void The_filter_starts_on_open_and_does_not_count_as_a_filter()
    {
        var filter = new LeadFilter();

        Assert.Equal(StatusFilter.Open, filter.Status);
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
    /// Las fechas bloqueadas se cuentan sin repetir.
    /// </summary>
    [Fact]
    public void Blocked_dates_count_days_and_not_rows()
    {
        IReadOnlyList<InquiryRow> all =
        [
            Row(10, status: InquiryStatus.Confirmed, blocks: true),
            Row(10, status: InquiryStatus.InReview, blocks: true),
            Row(20, status: InquiryStatus.Confirmed, blocks: true),
            Row(30, status: InquiryStatus.Confirmed, blocks: false)
        ];

        Assert.Equal(2, LeadKpis.From(all, Today).WeddingDatesBlocked);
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

        var kpis = LeadKpis.From(all, Today);

        Assert.Equal(2, kpis.UpcomingConfirmed);
        Assert.Equal(72, kpis.UpcomingGuests);
    }

    [Fact]
    public void Needs_attention_only_when_something_is_unanswered()
    {
        Assert.True(LeadKpis.From([Row(status: InquiryStatus.New)], Today).NeedsAttention);
        Assert.False(LeadKpis.From([Row(status: InquiryStatus.Confirmed)], Today).NeedsAttention);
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
