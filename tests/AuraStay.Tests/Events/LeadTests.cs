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
/// <remarks>
/// La regla de una boda confirmada por día no se prueba aquí porque no vive
/// en este código: la impone un índice único filtrado de SQL Server
/// (<c>UX_PrivateEventInquiries_OneWeddingPerDay</c>), y probarla de verdad
/// pide una base, no un objeto en memoria.
/// </remarks>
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

    // ───────────────── El filtro de estado ─────────────────

    /// <summary>
    /// «Abiertas» es Nuevas más En revisión, y nada más.
    /// </summary>
    /// <remarks>
    /// Es el valor con el que arranca la pantalla, así que si se colara una
    /// confirmada o una descartada la bandeja mentiría nada más abrirla.
    /// </remarks>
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

    // ───────────────── El resto del filtro ─────────────────

    [Theory]
    [InlineData(LeadHorizon.Next30Days, 30, true)]
    [InlineData(LeadHorizon.Next30Days, 31, false)]
    [InlineData(LeadHorizon.Next30Days, -1, false)]  // lo pasado no es «próximo»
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

        // 28 nov 2026 menos 60 días sigue cayendo en 2026.
        Assert.True(filter.Matches(Row(-60), Today));

        // El año siguiente, no.
        Assert.False(filter.Matches(Row(400), Today));
    }

    [Fact]
    public void Search_looks_at_title_client_email_and_phone()
    {
        var row = Row();
        var filter = (string needle) =>
            new LeadFilter { Status = StatusFilter.All, Search = needle }.Matches(row, Today);

        Assert.True(filter("sofía"));          // título
        Assert.True(filter("Rivera"));         // cliente
        Assert.True(filter("ejemplo.com"));    // correo
        Assert.True(filter("114 2208"));       // teléfono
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

    // ───────────────── Los indicadores ─────────────────

    /// <summary>
    /// Las fechas bloqueadas se cuentan sin repetir.
    /// </summary>
    /// <remarks>
    /// El indicador dice «fechas», no «bodas». Como la base no deja dos bodas
    /// confirmadas el mismo día, contar filas daría el mismo número casi
    /// siempre, y escondería el error el día que no lo diera.
    /// </remarks>
    [Fact]
    public void Blocked_dates_count_days_and_not_rows()
    {
        IReadOnlyList<InquiryRow> all =
        [
            Row(10, status: InquiryStatus.Confirmed, blocks: true),
            Row(10, status: InquiryStatus.InReview, blocks: true),   // no confirmada
            Row(20, status: InquiryStatus.Confirmed, blocks: true),
            Row(30, status: InquiryStatus.Confirmed, blocks: false)  // no reserva el día
        ];

        Assert.Equal(2, LeadKpis.From(all, Today).WeddingDatesBlocked);
    }

    [Fact]
    public void Upcoming_confirmed_ignores_what_already_passed()
    {
        IReadOnlyList<InquiryRow> all =
        [
            Row(5, status: InquiryStatus.Confirmed, guests: 60),
            Row(-5, status: InquiryStatus.Confirmed, guests: 999),  // ya pasó
            Row(0, status: InquiryStatus.Confirmed, guests: 12),    // hoy sí cuenta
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

    // ───────────────── Lo que se pinta en cada fila ─────────────────

    [Theory]
    [InlineData(20, false)]  // justo en el umbral todavía no es grupo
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
    [InlineData("Ana María Ruiz", "AR")]  // primera y última, no la de en medio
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

    // ───────────────── El enlace de WhatsApp ─────────────────

    /// <summary>
    /// Un número internacional conserva su propia lada.
    /// </summary>
    /// <remarks>
    /// <b>Esta es la prueba del fallo que destapó la pasada de navegador.</b>
    /// El teléfono de una solicitud se guarda como texto y sin columna de
    /// país, así que pasarlo por el sanitizador a secas le aplicaba México:
    /// el «+39 348 221 7745» de una clienta italiana salía como
    /// <c>wa.me/523934822177</c> —recortado a diez dígitos y con un «52»
    /// delante—, un número mexicano verosímil y de otra persona.
    ///
    /// Ni el compilador ni las pruebas lo veían porque el cálculo estaba
    /// escrito dentro del <c>.razor</c>, donde no llegaba ninguna. Por eso
    /// vive ahora en el modelo.
    /// </remarks>
    [Theory]
    [InlineData("+39 348 221 7745", "393482217745")]   // Italia
    [InlineData("+1 305 555 0123", "13055550123")]     // Estados Unidos
    [InlineData("+52 55 2240 7781", "525522407781")]   // México, ya internacional
    public void Un_telefono_con_mas_conserva_su_propia_lada(string phone, string expected)
    {
        Assert.Equal(expected, Row(phone: phone).WhatsAppDigits);
    }

    /// <summary>Sin «+» es un número nacional, y ahí sí manda el país por defecto.</summary>
    [Fact]
    public void Un_telefono_nacional_recibe_la_lada_de_mexico()
    {
        Assert.Equal("525522407781", Row(phone: "55 2240 7781").WhatsAppDigits);
    }

    /// <summary>
    /// Lo que no da un enlace. Más vale un botón apagado que uno que marca a
    /// un desconocido.
    /// </summary>
    [Theory]
    [InlineData(null)]           // no dejó teléfono
    [InlineData("")]
    [InlineData("+39 348")]      // a medio teclear
    [InlineData("12345")]        // demasiado corto para nada
    public void Un_telefono_que_no_sirve_no_produce_enlace(string? phone)
    {
        var row = Row(phone: phone);

        Assert.Equal("", row.WhatsAppDigits);
        Assert.False(row.HasReachablePhone);
    }

    /// <summary>
    /// Las dos iniciales son de personas distintas, y eso es el punto.
    /// </summary>
    /// <remarks>
    /// Esta prueba existe por un fallo concreto: el avatar del contacto en el
    /// modal de detalle usaba <c>Initials</c> —que era la del coordinador— y
    /// «Fernanda Caballero» salía con la «R» de Recepción. Compilaba y las
    /// pruebas seguían verdes, porque la que había probaba exactamente lo que
    /// la propiedad hacía; lo que faltaba era una que las separase.
    /// </remarks>
    [Fact]
    public void Las_iniciales_del_cliente_y_las_del_coordinador_no_se_confunden()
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

    // ───────────────── El choque de bodas ─────────────────

    [Fact]
    public void The_clash_message_names_the_wedding_that_took_the_date()
    {
        var clash = new WeddingClash(Guid.NewGuid(), "Boda Sofía & Marc", new DateOnly(2026, 12, 15));

        Assert.Equal(
            "Ya existe una boda confirmada para el 15 dic 2026 (Boda Sofía & Marc). "
            + "Solo se permite una boda confirmada por día.",
            clash.Message);
    }

    // ───────────────── El resumen que se copia ─────────────────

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
