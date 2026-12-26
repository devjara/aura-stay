using System.Net;
using System.Reflection;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Dashboard;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Dashboard.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Notifications.Center.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;
using BookingStatus = AuraStay.Web.Common.Domain.BookingStatus;
using BookingSource = AuraStay.Web.Common.Domain.BookingSource;

namespace AuraStay.Tests.Dashboard;

/// <summary>
/// La pantalla del panel con contratos armados aquí: qué bloque sale, con qué
/// destino y con qué estado vacío. No toca la base.
/// </summary>
public sealed class DashboardRenderingTests
{
    private static readonly DateOnly Day = new(2026, 12, 9);

    /// <summary>Sin propiedad no hay enlaces a módulos, solo la explicación.</summary>
    [Fact]
    public async Task An_unassigned_session_shows_an_explanation_without_module_links()
    {
        var html = await RenderAsync(DashboardSnapshot.NoProperty(Day));
        Assert.Contains("No hay una propiedad en esta sesión", html);
        Assert.DoesNotContain("/hospitality/", html);
    }

    [Fact]
    public async Task A_profile_without_visible_modules_has_an_explicit_empty_state()
    {
        var html = await RenderAsync(Empty());
        Assert.Contains("Tu panel aún no tiene módulos disponibles", html);
        Assert.DoesNotContain("dashboard-cash-title", html);
    }

    /// <summary>Una instalación nueva enseña sus vacíos reales, no filas de ejemplo.</summary>
    [Fact]
    public async Task A_new_property_has_real_empty_states_instead_of_sample_records()
    {
        var html = await RenderAsync(Empty() with
        {
            FrontDesk = new(0, 0, 0, 0, [], []),
            Alerts = new(0, []),
            Supplies = new(0, 0, []),
            Cash = new(false, null, null, null, 0)
        });
        Assert.Contains("Aún no hay unidades", html);
        Assert.Contains("/hospitality/units", html);
        Assert.Contains("Hoy no hay llegadas ni salidas", html);
        Assert.Contains("Sin avisos.", html);
        Assert.Contains("No hay insumos en mínimo o agotados.", html);
        Assert.Contains("No hay un turno abierto", html);
        Assert.Contains("Todo en orden.", html);
        Assert.DoesNotContain("Vista de ejemplo", html);
    }

    /// <summary>
    /// Un cliente recién dado de alta, sin unidades: la tarjeta de atención pide
    /// darlas de alta en vez de decir «Todo en orden», el aviso no se repite
    /// arriba y nada presume de estar «hecho».
    /// </summary>
    [Fact]
    public async Task A_brand_new_property_starts_by_asking_for_its_units()
    {
        var html = await RenderAsync(NewProperty());

        Assert.Contains("Empieza por tus unidades", html);
        Assert.DoesNotContain("Aún no hay unidades", html);
        Assert.DoesNotContain("Todo en orden", html);
        Assert.Contains("Sin movimientos", html);
        Assert.DoesNotContain("Todo hecho", html);
        Assert.Contains("Ninguna reserva vigente tiene saldo pendiente.", html);
        Assert.Contains("Aún sin ingresos este mes", html);
        Assert.Contains("Sin cobros en los últimos 7 días", html);
        Assert.Contains("Sin ventas en los últimos 7 días", html);
        Assert.Contains("Sin solicitudes en 6 semanas", html);
    }

    /// <summary>
    /// Con unidades pero sin reservas no hay «noche más llena» que nombrar, y
    /// recepción ofrece registrar la primera reserva.
    /// </summary>
    [Fact]
    public async Task With_units_and_no_bookings_nothing_pretends_to_be_the_busiest_night()
    {
        var html = await RenderAsync(NewProperty(units: 5));

        Assert.Contains("Todo en orden", html);
        Assert.DoesNotContain("Empieza por tus unidades", html);
        Assert.Contains("aún sin noches vendidas", html);
        Assert.Contains("todas por vender", html);
        Assert.DoesNotContain("la más floja", html);
        Assert.Contains("/hospitality/bookings?nueva=1", html);
        Assert.DoesNotContain("nueva=1", await RenderAsync(NewProperty(units: 5), canBook: false));
    }

    /// <summary>Con un solo día con movimiento la gráfica ya dice algo: el rótulo de vacío se va.</summary>
    [Fact]
    public async Task A_single_movement_removes_the_flat_chart_label()
    {
        var trend = ZeroDays();
        trend[^1] = trend[^1] with { Value = 500 };
        var html = await RenderAsync(NewProperty(units: 5) with { Sales = new(1, 500, 0, [], 0, 0, trend) });

        Assert.DoesNotContain("Sin ventas en los últimos 7 días", html);
        Assert.Contains("Sin cobros en los últimos 7 días", html);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task The_cash_block_only_renders_when_the_service_returns_it(bool cashVisible)
    {
        var html = await RenderAsync(Empty() with
        {
            GuestCare = new(2, 3),
            Cash = cashVisible ? new(true, "CA-001", "Recepción", DateTimeOffset.UtcNow, 500) : null
        });
        Assert.Equal(cashVisible, html.Contains("dashboard-cash-title"));
        Assert.Equal(cashVisible, html.Contains("/operation/payments"));
        Assert.Contains("dashboard-care-title", html);
        Assert.DoesNotContain("dashboard-hero-title", html);
        Assert.DoesNotContain("dashboard-reception-title", html);
        Assert.DoesNotContain("dashboard-alerts-title", html);
    }

    [Theory]
    [InlineData("MXN")]
    [InlineData("USD")]
    [InlineData("EUR")]
    public async Task Amounts_in_each_block_use_the_property_currency(string currency)
    {
        var html = await RenderAsync(Empty() with
        {
            Currency = currency,
            FrontDesk = new(5, 1, 0, 2, [Stay() with { Balance = 1234m }], []),
            Revenue = new(2345, 3456, null, 20, 4567, 5678),
            Cash = new(true, "CA-001", "Recepción", null, 6789),
            Collections = new(7890, 0, [new(PaymentProvider.Cash, 7890, 2)], 8901, 0, 0),
            Sales = new(1, 9012, 0, [new(BookingSource.Manual, 1, 9012)], 0, 1357)
        });
        foreach (var amount in new decimal[] { 1234, 2345, 3456, 4567, 5678, 6789, 7890, 8901, 9012, 1357 })
            Assert.Contains(Money.Format(amount, currency), html);
        Assert.Contains("Sin base de comparación del mes anterior", html);
    }

    /// <summary>
    /// Con más filas de las que caben, los movimientos usan la tabla de la casa:
    /// buscador, paginador con rango y acciones de fila, y conservan saldo,
    /// notas y confirmación.
    /// </summary>
    [Fact]
    public async Task Movements_use_the_shared_table_with_search_pager_and_row_actions()
    {
        var arrivals = Enumerable.Range(0, 12)
            .Select(i => Stay() with { BookingId = Guid.NewGuid(), BookingCode = $"AUR-{i:000}", GuestName = $"Huésped {i}" })
            .ToList();
        arrivals[0] = arrivals[0] with { Notes = "<script>alert(1)</script>", Status = BookingStatus.Pending };
        arrivals[1] = arrivals[1] with { Done = true, Balance = 0, Status = BookingStatus.CheckedIn };

        var html = await RenderAsync(Empty() with { FrontDesk = new(10, 2, 0, 4, arrivals, []) }, decode: false);
        var text = WebUtility.HtmlDecode(html);

        Assert.Contains("Buscar en los movimientos de hoy", text);
        Assert.Contains("Páginas de los movimientos de hoy", text);
        Assert.Contains($"1–{DashboardMovements.PageSize} de 12", text);
        Assert.Contains("Ver la reserva", html);
        Assert.Contains("Sin confirmar", html);
        Assert.Contains("Check-in realizado", html);
        Assert.Contains("Liquidado", html);
        Assert.Contains("Saldo pendiente", html);
        Assert.DoesNotContain("<script>", html);
        Assert.Contains("&lt;script&gt;", html);
    }

    /// <summary>Aun con pocas filas el buscador y el paginador están, igual que en las demás tablas.</summary>
    [Fact]
    public async Task A_short_day_still_shows_search_and_pager()
    {
        var html = await RenderAsync(Empty() with { FrontDesk = new(10, 2, 0, 4, [Stay()], [Stay() with { BookingId = Guid.NewGuid() }]) });
        Assert.Contains("Huésped de prueba", html);
        Assert.Contains("Buscar en los movimientos de hoy", html);
        Assert.Contains("Páginas de los movimientos de hoy", html);
    }
    /// <summary>El buscador filtra sin volver a consultar y reinicia la página.</summary>
    [Fact]
    public async Task Searching_movements_filters_by_guest_unit_or_code()
    {
        var arrivals = Enumerable.Range(0, 8)
            .Select(i => Stay() with { BookingId = Guid.NewGuid(), BookingCode = $"AUR-{i:000}", GuestName = $"Huésped {i}", UnitName = $"Cabaña {i}" })
            .ToList();

        await using var services = Services();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<InteractiveMovements>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["FrontDesk"] = new DashboardFrontDesk(10, 0, 0, 0, arrivals, []),
                ["Currency"] = "MXN"
            }));
            await InteractiveMovements.Current.SearchAsync("cabaña 7");
            var html = WebUtility.HtmlDecode(root.ToHtmlString());
            Assert.Contains("AUR-007", html);
            Assert.DoesNotContain("AUR-001", html);
            Assert.Contains("1–1 de 1", html);
        });
    }

    [Fact]
    public async Task Every_available_block_renders_with_its_destination()
    {
        var html = await RenderAsync(Full());
        foreach (var block in new[] { "hero", "attention", "reception", "week", "money", "cash", "sales", "team", "people", "restaurant-area", "lost", "events", "alerts", "care", "luggage", "supplies" })
            Assert.Contains($"dashboard-{block}-title", html);
        foreach (var route in new[] { "/hospitality/bookings", "/hospitality/availability", "/operation/reporting", "/operation/payments", "/notifications",
                     "/services/guest-care", "/luggage/storage", "/luggage/lost-property", "/hospitality/supplies", "/restaurant/table-bookings", "/events/leads" })
            Assert.Contains(route, html);
        Assert.Contains("1 agotado", html);
        Assert.Contains("Yoga", html);
    }

    /// <summary>
    /// Cada área va en su contenedor con su salud y el detalle para decidir:
    /// qué insumo falta, dónde está y quién lo movió; de quién es cada folio y
    /// en qué rack; quién encontró cada objeto.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Each_area_shows_its_health_and_the_detail_behind_it(bool alertsVisible)
    {
        var html = await RenderAsync(Empty() with
        {
            GuestCare = new(2, 0),
            Supplies = new(1, 1, [new("Shampoo amenidad", 0, 12, true, "Limpieza y amenidades", "Cuarto de Limpieza", "pzas", "Gerencia")]),
            Alerts = alertsVisible ? new(1, []) : null,
            Cash = new(false, null, null, null, 0),
            Luggage = new(2, 3, 1,
                [new(Guid.NewGuid(), "EQ-0042", "Sofía Castro", "Bodega Principal · Rack A", 2, DateTimeOffset.UtcNow.AddDays(-3), true)]),
            LostProperty = new(1,
                [new(Guid.NewGuid(), "OP-0118", "Reloj deportivo", "Alberca", "Pedro Ruiz", DateTimeOffset.UtcNow.AddDays(-17), true)])
        });
        Assert.Contains("Estado de las áreas", html);
        Assert.Equal(alertsVisible, html.Contains("dashboard-alerts-title"));
        foreach (var text in new[] { "Shampoo amenidad", "Limpieza y amenidades", "Cuarto de Limpieza", "Último registro: Gerencia", "Agotado", "mínimo 12",
                     "Sofía Castro", "EQ-0042", "Bodega Principal · Rack A", "3 días", "2 piezas",
                     "Reloj deportivo", "Alberca", "Lo encontró Pedro Ruiz", "1 de alto valor", "1 agotado", "Alto valor", "Crítico", "No hay un turno abierto" })
            Assert.Contains(text, html);
        Assert.DoesNotContain("Metas del equipo", html);
    }

    /// <summary>Cada área enseña tres renglones y dice cuántos quedan en su módulo; el resumen cuenta las áreas por estado.</summary>
    [Fact]
    public async Task An_area_lists_three_rows_and_counts_the_rest()
    {
        var items = Enumerable.Range(1, 5).Select(i => new DashboardSupplyAlert($"Insumo {i}", 0, 10, true)).ToList();
        var html = await RenderAsync(Empty() with { Supplies = new(5, 5, items), GuestCare = new(0, 0) });
        Assert.Contains("Insumo 3", html);
        Assert.DoesNotContain("Insumo 4", html);
        Assert.Contains("Y 2 más en Inventario", html);
        Assert.Contains("1 crítica", html);
        Assert.Contains("1 saludable", html);
    }

    /// <summary>Un área sin pendientes conserva su ilustración y su mensaje.</summary>
    [Fact]
    public async Task An_area_with_nothing_pending_keeps_its_illustration()
    {
        var html = await RenderAsync(Empty() with { Supplies = new(0, 0, []) });
        Assert.Contains("Inventario en orden", html);
        Assert.Contains("Todo por encima del mínimo", html);
        Assert.Contains("empty-state__scene", html);
    }

    /// <summary>Las mini gráficas marcan el periodo en curso y no se caen con días en cero.</summary>
    [Fact]
    public async Task Business_cards_draw_a_mini_chart_beside_the_main_figure()
    {
        var days = Enumerable.Range(0, 7).Select(i => new DashboardPoint($"día {i}", i == 3 ? 500 : 0, i == 6)).ToList();
        var html = await RenderAsync(Empty() with
        {
            Collections = new(0, 0, [], 0, 0, 0, days),
            Sales = new(0, 0, 0, [], 0, 0, days),
            Events = new([], 1, 0, [], days)
        });
        Assert.Contains("Cobrado, últimos 7 días", html);
        Assert.Contains("Vendido, últimos 7 días", html);
        Assert.Contains("Recibidas, últimas 6 semanas", html);
        Assert.Contains("data-current=\"true\"", html);
        Assert.Contains("height: 100%", html);
        Assert.Contains("height: 6%", html);
    }

    /// <summary>Cada noche dice cuánto está vendido y hoy se distingue del resto.</summary>
    [Fact]
    public async Task The_week_shows_each_night_with_today_highlighted()
    {
        var html = await RenderAsync(Empty() with
        {
            Week = [new(Day, 2, 8, 1), new(Day.AddDays(1), 8, 8, 3)]
        });
        Assert.Contains("data-today=\"true\"", html);
        Assert.Contains(">Hoy<", html);
        Assert.Contains("25%", html);
        Assert.Contains("100%", html);
        Assert.Contains("Noches libres por vender", html);
        Assert.Contains("62.5%", html);
    }

    [Fact]
    public async Task An_unavailable_week_explains_the_absence_of_capacity_instead_of_showing_an_empty_chart()
    {
        var html = await RenderAsync(Empty() with
        {
            FrontDesk = new(0, 0, 0, 0, [], []),
            Week = Enumerable.Range(0, 7).Select(i => new DashboardNight(Day.AddDays(i), 0, 0, 0)).ToArray()
        });
        Assert.Contains("No hay capacidad disponible en este periodo", html);
        Assert.DoesNotContain("Ocupación de la semana", html);
    }

    /// <summary>
    /// «Requiere atención» junta lo que pide una decisión en cada área, y pone
    /// primero lo que cuesta dinero o rompe la operación.
    /// </summary>
    [Fact]
    public async Task Attention_lists_every_pending_area_with_the_urgent_first()
    {
        var html = await RenderAsync(Empty() with
        {
            FrontDesk = new(8, 1, 0, 2, [Stay() with { Status = BookingStatus.Pending, Balance = 250 }], []),
            GuestCare = new(2, 3),
            Luggage = new(2, 4, 1), LostProperty = new(2),
            Supplies = new(1, 1, [new("Toallas", 0, 5, true)]),
            Collections = new(0, 0, [], 0, 1, 2),
            Sales = new(0, 0, 0, [], 3, 0),
            Restaurant = new(1, 2, 0, 1, 0, 0, []),
            Events = new([], 4, 0, [])
        });
        Assert.Contains("Requiere atención", html);
        foreach (var text in new[] { "Cobros fallidos hoy", "Insumo por reponer", "Toallas", "Por cobrar hoy", Money.Format(250, "MXN"),
                     "Reservas sin confirmar", "Cobro por confirmar", "Folio de equipaje vencido", "Mesa por confirmar",
                     "Solicitudes de evento sin responder", "Conversaciones sin leer", "Pedidos en curso", "Objetos sin entregar" })
            Assert.Contains(text, html);
        Assert.True(html.IndexOf("Cobros fallidos hoy", StringComparison.Ordinal) < html.IndexOf("Por cobrar hoy", StringComparison.Ordinal));
        Assert.True(html.IndexOf("Por cobrar hoy", StringComparison.Ordinal) < html.IndexOf("Conversaciones sin leer", StringComparison.Ordinal));
    }

    /// <summary>
    /// Los asuntos se agrupan por gravedad y la cabecera los cuenta; un nivel
    /// sin asuntos no aparece ni como grupo ni en el resumen.
    /// </summary>
    [Fact]
    public async Task Attention_groups_items_by_severity_and_skips_empty_levels()
    {
        var snapshot = Empty() with
        {
            Collections = new(0, 0, [], 0, 1, 2),
            GuestCare = new(2, 0)
        };
        var groups = DashboardAttention.Group(DashboardAttention.Build(snapshot));

        Assert.Equal(["Urgente", "Para hoy", "Por revisar"], groups.Select(g => g.Level.Title));
        Assert.Single(groups[0].Items);

        var html = await RenderAsync(snapshot with { Collections = null });
        Assert.Contains("Por revisar", html);
        Assert.DoesNotContain("Urgente", html);
        Assert.DoesNotContain("Para hoy", html);
    }

    /// <summary>
    /// Un nivel no pasa de una fila: con más asuntos de los que caben, se ven
    /// los primeros y la última casilla resume el resto, plegada.
    /// </summary>
    [Fact]
    public async Task A_crowded_level_keeps_one_row_and_folds_the_rest()
    {
        var html = await RenderAsync(Empty() with
        {
            Events = new([], 4, 0, []),
            GuestCare = new(2, 3),
            Luggage = new(2, 4, 0), LostProperty = new(2),
            Alerts = new(1, [new AlertCard { Title = "Cambio de tarifa", Priority = AlertPriority.Informational, IsRead = false }])
        });
        var groups = DashboardAttention.Group(DashboardAttention.Build(Empty() with
        {
            Events = new([], 4, 0, []),
            GuestCare = new(2, 3),
            Luggage = new(2, 4, 0), LostProperty = new(2),
            Alerts = new(1, [new AlertCard { Title = "Cambio de tarifa", Priority = AlertPriority.Informational, IsRead = false }])
        }));

        Assert.Equal(5, groups.Single().Items.Count);
        Assert.Contains("Solicitudes de evento sin responder", html);
        Assert.Contains("Conversaciones sin leer", html);
        Assert.Contains("+3", html);
        Assert.Contains("asuntos más", html);
        Assert.Contains("aria-expanded=\"false\"", html);
        Assert.Equal(2, html.Split("class=\"dash-alert\"").Length - 1);
    }

    /// <summary>
    /// La cartera se reparte por el día de llegada: lo que ya pasó es vencido,
    /// y los cortes de 7 y 30 días caen en el tramo más cercano.
    /// </summary>
    [Theory]
    [InlineData(-3, DashboardAgingSpan.Overdue)]
    [InlineData(0, DashboardAgingSpan.Today)]
    [InlineData(1, DashboardAgingSpan.NextWeek)]
    [InlineData(7, DashboardAgingSpan.NextWeek)]
    [InlineData(8, DashboardAgingSpan.NextMonth)]
    [InlineData(30, DashboardAgingSpan.NextMonth)]
    [InlineData(31, DashboardAgingSpan.Later)]
    public void A_balance_falls_in_the_span_of_its_arrival(int days, DashboardAgingSpan expected) =>
        Assert.Equal(expected, DashboardService.Span(Day.AddDays(days), Day));

    /// <summary>
    /// Con saldo vencido, la tarjeta lo dice en cifra y reservas; sin saldo,
    /// enseña que no hay nada por cobrar en vez de barras en cero.
    /// </summary>
    [Fact]
    public async Task Receivables_card_shows_the_overdue_balance_or_an_empty_state()
    {
        IReadOnlyList<DashboardAgingBucket> aging =
        [
            new(DashboardAgingSpan.Overdue, 1200, 2),
            new(DashboardAgingSpan.Today, 0, 0),
            new(DashboardAgingSpan.NextWeek, 800, 1),
            new(DashboardAgingSpan.NextMonth, 0, 0),
            new(DashboardAgingSpan.Later, 0, 0)
        ];
        var html = await RenderAsync(Empty() with { Collections = new(0, 0, [], 2000, 0, 0, null, aging) });

        Assert.Contains("Cartera por cobrar", html);
        Assert.Contains(Money.Format(1200, "MXN"), html);
        Assert.Contains("ya debería estar cobrado", html);
        Assert.Contains("En 1 a 7 días", html);

        var paid = await RenderAsync(Empty() with { Collections = new(0, 0, [], 0, 0, 0, null, []) });
        Assert.Contains("Nada por cobrar", paid);
    }

    /// <summary>Un aviso crítico sin leer va primero y lleva a su destino.</summary>
    [Fact]
    public async Task A_critical_alert_leads_the_attention_list()
    {
        var items = DashboardAttention.Build(Empty() with
        {
            Supplies = new(1, 0, [new("Jabón", 1, 5, false)]),
            Alerts = new(1, [new AlertCard { Title = "No se pudo sincronizar Booking", Priority = AlertPriority.Critical, Destination = "/hospitality/ical", IsRead = false }])
        });
        Assert.Equal("Aviso prioritario", items[0].Title);
        Assert.Equal("/hospitality/ical", items[0].Href);
        Assert.Equal("danger", items[0].Tone);
        await Task.CompletedTask;
    }

    /// <summary>Metas del equipo pone primero a quien va más atrasado y pagina.</summary>
    [Fact]
    public async Task The_team_card_lists_members_from_the_lowest_progress_with_a_pager()
    {
        var members = Enumerable.Range(0, 12)
            .Select(i => new DashboardTeamMember(Guid.NewGuid(), $"Persona {i}", "Recepción", "Staff", 2, 1, 40 + i * 10))
            .ToList();
        var html = await RenderAsync(Empty() with { Team = new(12, 6, 3, 3, 65, members) });

        Assert.Contains("6 de 12 metas cumplidas", html);
        Assert.Contains("Persona 0", html);
        Assert.DoesNotContain("Persona 11", html);
        Assert.Contains("Páginas del equipo", html);
    }

    /// <summary>
    /// Cada meta dice de quién es, cuánto lleva contra lo pedido y cuándo vence,
    /// de la más atrasada a la más avanzada; un tope se nombra como tope.
    /// </summary>
    [Fact]
    public async Task The_goals_panel_lists_each_goal_with_owner_progress_and_due_date()
    {
        var ana = Guid.NewGuid();
        var team = new DashboardTeam(2, 1, 0, 1, 60, [new(ana, "Ana Pérez", "Recepción", "Staff", 2, 1, 60)],
        [
            new(Guid.NewGuid(), ana, "Ventas de extras", "Ana Pérez", "Recepción", "$", 12000, 6000, 50, true, false, Day.AddDays(22)),
            new(Guid.NewGuid(), ana, "Respuesta en chat", "Ana Pérez", "Recepción", "min", 10, 8, 100, false, true, Day)
        ]);
        var html = await RenderAsync(Empty() with { Team = team });

        Assert.Contains("1 de 2 metas cumplidas", html);
        Assert.Contains("Ventas de extras", html);
        Assert.Contains("Prioridad alta", html);
        Assert.Contains("Faltan 22 días", html);
        Assert.Contains("Vence hoy", html);
        Assert.Contains("Tope 10 min", html);
        Assert.Contains("Fuera de meta", html);
        Assert.Contains("Por persona", html);
        Assert.True(html.IndexOf("Ventas de extras", StringComparison.Ordinal) < html.IndexOf("Respuesta en chat", StringComparison.Ordinal));
    }

    /// <summary>Las pestañas filtran por estado sin volver a consultar.</summary>
    [Fact]
    public async Task Goal_tabs_filter_by_status()
    {
        var ana = Guid.NewGuid();
        var team = new DashboardTeam(2, 1, 0, 1, 60, [new(ana, "Ana Pérez", "Recepción", "Staff", 2, 1, 60)],
        [
            new(Guid.NewGuid(), ana, "Ventas de extras", "Ana Pérez", "Recepción", "$", 12000, 6000, 50, false, false, Day),
            new(Guid.NewGuid(), ana, "Respuesta en chat", "Ana Pérez", "Recepción", "min", 10, 8, 100, false, true, Day)
        ]);

        await using var services = Services();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<InteractiveGoals>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Team"] = team,
                ["Today"] = Day
            }));
            await InteractiveGoals.Current.FilterAsync(DashboardGoals.GoalFilter.Achieved);
            var html = WebUtility.HtmlDecode(root.ToHtmlString());
            Assert.Contains("Respuesta en chat", html);
            Assert.DoesNotContain("Ventas de extras", html);

            await InteractiveGoals.Current.FilterAsync(DashboardGoals.GoalFilter.AtRisk);
            Assert.Contains("Ninguna meta está en riesgo.", WebUtility.HtmlDecode(root.ToHtmlString()));
        });
    }

    /// <summary>El buscador de metas encuentra por meta, responsable o área y reinicia la página.</summary>
    [Fact]
    public async Task Searching_goals_filters_by_title_owner_or_area()
    {
        var ana = Guid.NewGuid();
        var luis = Guid.NewGuid();
        var team = new DashboardTeam(2, 0, 0, 2, 40,
            [new(ana, "Ana Pérez", "Recepción", "Staff", 1, 0, 50), new(luis, "Luis Méndez", "Operación y Bodega", "Staff", 1, 0, 30)],
            [
                new(Guid.NewGuid(), ana, "Ventas de extras", "Ana Pérez", "Recepción", "$", 12000, 6000, 50, false, false, Day),
                new(Guid.NewGuid(), luis, "Conteos físicos", "Luis Méndez", "Operación y Bodega", "#", 4, 1, 25, false, false, Day)
            ]);

        await using var services = Services();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<InteractiveGoals>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Team"] = team,
                ["Today"] = Day
            }));
            var before = WebUtility.HtmlDecode(root.ToHtmlString());
            Assert.Contains("Páginas de las metas", before);
            Assert.Contains("Buscar en las metas del equipo", before);

            await InteractiveGoals.Current.SearchAsync("bodega");
            var html = WebUtility.HtmlDecode(root.ToHtmlString());
            Assert.Contains("Conteos físicos", html);
            Assert.DoesNotContain("Ventas de extras", html);
            Assert.Contains("1–1 de 1", html);
        });
    }

    private sealed class InteractiveGoals : DashboardGoals
    {
        public static InteractiveGoals Current { get; private set; } = null!;
        protected override void OnInitialized() => Current = this;
        public Task FilterAsync(GoalFilter filter) => InvokeAsync(() =>
        {
            typeof(DashboardGoals).GetMethod("OnFilterChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, [filter]);
            StateHasChanged();
        });
        public Task SearchAsync(string term) => InvokeAsync(() =>
        {
            typeof(DashboardGoals).GetMethod("OnSearchChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, [term]);
            StateHasChanged();
        });
    }

    private sealed class InteractiveMovements : DashboardMovements
    {
        public static InteractiveMovements Current { get; private set; } = null!;
        protected override void OnInitialized() => Current = this;
        public Task SearchAsync(string term) => InvokeAsync(() =>
        {
            typeof(DashboardMovements).GetMethod("OnSearchChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, [term]);
            StateHasChanged();
        });
    }

    private static DashboardSnapshot Empty() => new(Day, "Propiedad de prueba", "MXN", null, null, null, null, null, null, null, null);

    private static DashboardSnapshot Full() => Empty() with
    {
        FrontDesk = new(5, 2, 0, 3, [Stay()], []),
        Week = Enumerable.Range(0, 7).Select(i => new DashboardNight(Day.AddDays(i), i % 3, 5, i)).ToArray(),
        Revenue = new(1200, 1000, 20, 40, 600, 240),
        Alerts = new(1, [new AlertCard { Title = "Saldo pendiente", Message = "Revisar reserva", Destination = "/hospitality/bookings", IsRead = false }]),
        GuestCare = new(1, 2),
        Luggage = new(3, 4, 1), LostProperty = new(2),
        Supplies = new(1, 1, [new("Toallas", 0, 5, true)]),
        Cash = new(true, "CA-001", "Recepción", DateTimeOffset.UtcNow, 500),
        Collections = new(1500, 1000, [new(PaymentProvider.Cash, 1500, 2)], 3000, 1, 0),
        Sales = new(2, 4000, 1, [new(BookingSource.WebDirect, 2, 4000)], 1, 9000),
        Restaurant = new(2, 6, 0, 1, 0, 0, [new(Guid.NewGuid(), "La Terraza", new(20, 0), "Mesa Pérez", 4, TableStatus.Pending, true, "Sin gluten")]),
        Events = new([new(Guid.NewGuid(), "Yoga frente al mar", new(8, 0), null, "Playa", 20, true)], 1, 1, []),
        Team = new(4, 2, 1, 1, 80, [new(Guid.NewGuid(), "Ana Pérez", "Recepción", "Staff", 2, 1, 70)])
    };

    /// <summary>Lo que devuelve el servicio a una propiedad recién dada de alta con todos los permisos: cada bloque, en cero.</summary>
    private static DashboardSnapshot NewProperty(int units = 0) => Empty() with
    {
        FrontDesk = new(units, 0, 0, 0, [], []),
        Week = [.. Enumerable.Range(0, 7).Select(i => new DashboardNight(Day.AddDays(i), 0, units, 0))],
        Revenue = new(0, 0, null, 0, 0, 0, 0, 0, 0, 0, 0, [.. Enumerable.Range(1, Day.Day).Select(d => new DashboardPoint($"{d} dic", 0, d == Day.Day))]),
        Alerts = new(0, []),
        GuestCare = new(0, 0),
        Luggage = new(0, 0, 0, []), LostProperty = new(0, []),
        Supplies = new(0, 0, []),
        Cash = new(false, null, null, null, 0),
        Collections = new(0, 0, [], 0, 0, 0, ZeroDays(), [.. Enum.GetValues<DashboardAgingSpan>().Select(s => new DashboardAgingBucket(s, 0, 0))]),
        Sales = new(0, 0, 0, [], 0, 0, ZeroDays()),
        Restaurant = new(0, 0, 0, 0, 0, 0, []),
        Events = new([], 0, 0, [], [.. Enumerable.Range(0, 6).Select(w => new DashboardPoint($"Semana {w + 1}", 0, w == 5))]),
        Team = new(0, 0, 0, 0, 0, [], [])
    };

    private static DashboardPoint[] ZeroDays() =>
        [.. Enumerable.Range(0, 7).Select(i => new DashboardPoint(Day.AddDays(i - 6).ToString("ddd d"), 0, i == 6))];

    private static DashboardStay Stay() => new(Guid.NewGuid(), "RES-001", "Huésped de prueba", "Unidad 1", BookingStatus.Confirmed, 2, 1, 100, new(15, 0), null, false);

    private static ServiceProvider Services(bool canBook = true) => new ServiceCollection()
        .AddLogging()
        .AddSingleton<IJSRuntime, NoBrowserJs>()
        .AddSingleton<NavigationManager, TestNavigation>()
        .AddCascadingValue("CanBook", _ => canBook)
        .BuildServiceProvider();

    private static async Task<string> RenderAsync(DashboardSnapshot snapshot, bool decode = true, bool canBook = true)
    {
        await using var services = Services(canBook);
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<DashboardContent>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Snapshot"] = snapshot }));
            var html = root.ToHtmlString();
            return decode ? WebUtility.HtmlDecode(html) : html;
        });
    }

    private sealed class TestNavigation : NavigationManager
    {
        public TestNavigation() => Initialize("http://localhost/", "http://localhost/");
        protected override void NavigateToCore(string uri, NavigationOptions options) { }
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromResult(default(TValue)!);
    }
}
