using Microsoft.JSInterop;
using System.Net;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles;
using AuraStay.Web.Features.Admin.Roles.Models;
using AuraStay.Web.Features.Admin.Roles.Services;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Admin;

/// <summary>
/// «Mi actividad» sin base de datos: qué enseña a cada quien según lo que hace.
/// </summary>
public sealed class MyActivityTests
{
    private static readonly DateOnly Today = new(2026, 12, 25);

    [Fact]
    public void Reception_sees_charges_box_bookings_and_goals()
    {
        var data = Data(Card(ModuleAccess.Payments, ModuleAccess.Bookings), goals: [Goal(10, 10), Goal(2, 10)]);

        var kpis = MyActivityRules.Kpis(data);

        Assert.Equal(["charges", "box", "bookings", "goals"], kpis.Select(k => k.Key));
        Assert.Equal(("1", "de 2"), (kpis[^1].Value, kpis[^1].Suffix));
    }

    /// <summary>Housekeeping no cobra: no le salen cobros ni caja en cero.</summary>
    [Fact]
    public void Someone_without_a_cash_box_never_sees_money_indicators()
    {
        var card = Card(ModuleAccess.Supplies, ModuleAccess.Units);

        Assert.Equal(["supplies", "counts"], MyActivityRules.Kpis(Data(card)).Select(k => k.Key));
        Assert.False(MyActivityRules.ShowsBox(card));
    }

    [Fact]
    public void Management_sees_approvals_and_reviews_instead_of_a_box_and_bookings()
    {
        var manager = Card(ModuleAccess.Payments, ModuleAccess.Bookings);
        manager = manager with { Modules = [.. manager.Modules.Select(m => m with { ProfileCritical = true })] };

        foreach (var card in new[] { manager, Card() with { AllAccess = true } })
        {
            var open = card with { Money = card.Money with { BoxOpen = true } };

            Assert.Equal(["approvals", "reviews", "records", "goals"], MyActivityRules.Kpis(Data(open, goals: [Goal(1, 1)])).Select(k => k.Key));
            Assert.False(MyActivityRules.ShowsBox(open));
        }
    }

    /// <summary>Cubrir un turno con un permiso crítico prestado no convierte a nadie en gerencia.</summary>
    [Fact]
    public void A_borrowed_critical_permission_does_not_make_a_manager()
    {
        AccessExceptionRow exception = new(ModuleAccess.Payments, true, true, true, "Cubre", "Gerencia", DateTime.UtcNow, null);
        var modules = StaffCardRules.Modules(
            new Dictionary<string, (bool, bool, bool)> { [ModuleAccess.Payments] = (true, true, false) }, [exception], DateTime.UtcNow);

        Assert.False(MyActivityRules.IsManagement(Card() with { Modules = modules }));
    }

    [Fact]
    public void A_profile_that_only_reads_still_gets_one_indicator()
    {
        Assert.Equal("records", Assert.Single(MyActivityRules.Kpis(Data(Card()))).Key);
    }

    /// <summary>Un reembolso, una propina o un pago de ayer no son cobros de hoy.</summary>
    [Fact]
    public void Only_todays_real_charges_are_counted()
    {
        MyActivityEvent[] events =
        [
            Event(0, MyActivityKind.Payments) with { IsCharge = true },
            Event(0, MyActivityKind.Payments),
            Event(1, MyActivityKind.Payments) with { IsCharge = true }
        ];

        Assert.Equal("1", MyActivityRules.Kpis(Data(Card(ModuleAccess.Payments), events))[0].Value);
    }

    [Theory]
    [InlineData(GoalRule.Minimum, "#", "14 de 20")]
    [InlineData(GoalRule.Maximum, "min", "14 min · máximo 20 min")]
    public void A_goal_reads_as_a_target_or_as_a_cap(GoalRule rule, string unit, string expected)
    {
        Assert.Equal(expected, MyActivityRules.GoalText(new StaffGoal { Rule = rule, Unit = unit, Actual = 14, Target = 20 }));
    }

    [Fact]
    public void An_exception_that_edits_counts_as_editing()
    {
        AccessExceptionRow exception = new(ModuleAccess.Reports, true, true, false, "Cubre", "Gerencia", DateTime.UtcNow, null);
        var modules = StaffCardRules.Modules(
            new Dictionary<string, (bool, bool, bool)> { [ModuleAccess.Units] = (true, false, false) }, [exception], DateTime.UtcNow);

        Assert.True(modules.Single(m => m.Key == ModuleAccess.Reports).EffectiveEdit);
        Assert.False(modules.Single(m => m.Key == ModuleAccess.Units).EffectiveEdit);
    }

    /// <summary>
    /// El total en efectivo del día más el fondo delataría lo esperado y rompería el conteo a ciegas.
    /// </summary>
    [Fact]
    public async Task The_page_never_shows_the_cash_total_of_the_day()
    {
        var card = Card(ModuleAccess.Payments) with { Money = new(true, DateTimeOffset.Now) };

        var html = await RenderAsync<MyActivityView>(new() { ["Data"] = Data(card) });

        Assert.DoesNotContain("1,850", html);
        Assert.DoesNotContain("6,050", html);
        Assert.Contains("Tu caja", html);
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public async Task Only_someone_who_can_edit_payments_explains_a_cut(bool edits, bool offered)
    {
        var card = edits ? Card(ModuleAccess.Payments) : Card();
        var data = Data(card) with { PendingCuts = [new(Guid.NewGuid(), "Z-0041", -120)] };

        var html = await RenderAsync<MyActivityView>(new()
        {
            ["Data"] = data, ["OnExplain"] = EventCallback.Factory.Create<CutExplanation>(this, _ => { })
        });

        Assert.Contains("Tu corte Z-0041 cerró con −$120", html);
        Assert.Equal(offered, html.Contains(">Explicar</button>"));
    }

    /// <summary>El PIN solo autoriza operaciones de caja: a quien no cobra no se le reclama.</summary>
    [Theory]
    [InlineData(ModuleAccess.Payments, true)]
    [InlineData(ModuleAccess.Supplies, false)]
    public async Task A_missing_pin_only_warns_who_handles_cash(string module, bool warned)
    {
        var card = Card(module);
        card = card with { Person = card.Person with { HasPin = false } };

        Assert.Equal(warned, (await RenderAsync<MyActivityView>(new() { ["Data"] = Data(card) })).Contains("Todavía no tienes PIN"));
    }

    /// <summary>Gerencia no se asigna el PIN: se lo da el Administrador, que sí puede darse el suyo.</summary>
    [Fact]
    public void The_pin_warning_says_who_provides_it()
    {
        var clerk = Card(ModuleAccess.Payments);
        clerk = clerk with { Person = clerk.Person with { HasPin = false } };
        var manager = clerk with { Modules = [.. clerk.Modules.Select(m => m with { ProfileCritical = true })] };

        Assert.Contains("quien administra Usuarios", MyActivityRules.PinWarning(clerk)!.Value.Text);
        Assert.Contains("el Administrador", MyActivityRules.PinWarning(manager)!.Value.Text);
        Assert.Contains("Asígnate uno", MyActivityRules.PinWarning(clerk with { AllAccess = true })!.Value.Text);
        Assert.Null(MyActivityRules.PinWarning(Card(ModuleAccess.Payments)));
    }

    [Fact]
    public async Task The_timeline_starts_with_today()
    {
        var html = await RenderAsync<MyActivityTimeline>(new()
        {
            ["Today"] = Today,
            ["Events"] = new[] { Event(0, MyActivityKind.Supplies, "Lo de hoy"), Event(1, MyActivityKind.Counts, "Lo de ayer") }
        });

        Assert.Contains("Lo de hoy", html);
        Assert.DoesNotContain("Lo de ayer", html);
        Assert.Contains(">Conteos <span", html);
    }

    private static MyActivityEvent Event(int daysAgo, MyActivityKind kind, string what = "Algo") =>
        new(new DateTimeOffset(Today.AddDays(-daysAgo).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero), kind, "ti ti-box", what, "REF");

    private static StaffGoal Goal(decimal actual, decimal target) => new() { Title = "Meta", Unit = "#", Actual = actual, Target = target };

    /// <summary>La ficha cuenta lo mismo que «Mi actividad», pero de otra persona.</summary>
    [Theory]
    [InlineData("Cobraste en efectivo", "Cobró en efectivo")]
    [InlineData("Cerraste tu caja", "Cerró su caja")]
    [InlineData("Abriste tu caja", "Abrió su caja")]
    [InlineData("Recibiste una pulsera", "Recibió una pulsera")]
    [InlineData("Hiciste un corte parcial", "Hizo un corte parcial")]
    [InlineData("Pusiste una pulsera", "Puso una pulsera")]
    [InlineData("Editó a Marta", "Editó a Marta")]
    public void Records_can_be_told_about_someone_else(string own, string other) =>
        Assert.Equal(other, MyActivityRules.InThirdPerson(own));

    /// <summary>La ficha no supone nada: cada registro con su módulo, y el PIN solo si hay que desbloquearlo.</summary>
    [Fact]
    public async Task The_staff_card_shows_only_what_was_recorded()
    {
        var card = Card(ModuleAccess.Payments, ModuleAccess.Bookings);
        var html = await RenderAsync<StaffCardView>(new()
        {
            ["Data"] = Sheet(card, Event(0, MyActivityKind.Bookings, "Creó una reserva"), Event(0, MyActivityKind.Changes, "Editó a Marta") with { Reference = "Usuarios" })
        });

        Assert.Contains("Creó una reserva", html);
        Assert.Contains(">Reservas</span>", html);
        Assert.Contains(">Usuarios</span>", html);
        Assert.Contains("id=\"staff-day\"", html);
        Assert.DoesNotContain("PIN", html);
        Assert.DoesNotContain("Fondo", html);
        Assert.DoesNotContain("Caja", html);
    }

    /// <summary>El calendario empieza con la cuenta: ni antes, ni en una fecha vacía.</summary>
    [Fact]
    public void The_calendar_starts_when_the_account_did()
    {
        Assert.Equal(Today.AddDays(-40), MyActivityRules.Since(new(Today.AddDays(-40).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), Today));
        Assert.Equal(Today, MyActivityRules.Since(DateTimeOffset.MinValue, Today));
        Assert.Equal(Today, MyActivityRules.Since(new(Today.AddDays(2).ToDateTime(TimeOnly.MinValue), TimeSpan.Zero), Today));
    }

    [Fact]
    public async Task A_day_without_records_says_so_and_offers_the_way_back()
    {
        var html = await RenderAsync<StaffCardView>(new() { ["Data"] = new StaffSheet(Card(ModuleAccess.Supplies), Today.AddDays(-3), Today.AddDays(-30), Today, []) });

        Assert.Contains("Sin registros este día", html);
        Assert.Contains("Volver a hoy", html);
    }

    /// <summary>Lo que cambia y lo que solo consulta van aparte; una excepción se nota en su módulo.</summary>
    [Fact]
    public async Task Access_badges_separate_what_is_changed_from_what_is_only_seen()
    {
        var card = Card(ModuleAccess.Bookings) with
        {
            Modules =
            [
                new(ModuleAccess.Bookings, "Reservas", "Grupo", "", "", true, false) { EffectiveEdit = true, EffectiveCritical = true },
                new(ModuleAccess.Reports, "Reportes", "Grupo", "", "", true, true),
                new(ModuleAccess.Users, "Usuarios", "Grupo", "", "", false, false)
            ]
        };
        var html = await RenderAsync<StaffCardView>(new() { ["Data"] = Sheet(card) });

        Assert.True(html.IndexOf("Registra y cambia") < html.IndexOf("Solo consulta"));
        Assert.Contains(">Crítico</span>", html);
        Assert.Contains(">Excepción</span>", html);
        Assert.True(html.IndexOf("Solo consulta") < html.IndexOf("Sin acceso"));
        Assert.Contains("staff-can--off", html);
    }

    private static StaffSheet Sheet(StaffCard card, params MyActivityEvent[] events) => new(card, Today, Today.AddDays(-30), Today, events);

    private static MyActivityData Data(StaffCard card, IReadOnlyList<MyActivityEvent>? events = null, IReadOnlyList<StaffGoal>? goals = null) =>
        new(card, Today, events ?? [], [], goals ?? [], new(0, []), 0);

    private static StaffCard Card(params string[] edits) => new(
        new StaffCardPerson(Guid.NewGuid(), "Marta Salas", "marta@example.test", Guid.NewGuid(), true, false, true, null),
        true, false, false, false, "Recepción", "primary",
        [.. edits.Select(key => new StaffCardModule(key, key, "Grupo", "Ver y editar", "Ver y editar", true, false) { EffectiveEdit = true })],
        [], new(false, null), new(null, 1500, []));

    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());

        return await renderer.Dispatcher.InvokeAsync(async () =>
            WebUtility.HtmlDecode((await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromResult(default(TValue)!);
    }
}
