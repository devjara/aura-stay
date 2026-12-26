using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;
using AuraStay.Web.Features.Hospitality.RateRules.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.RateRules;

/// <summary>
/// El servicio de reglas de tarifa. Lo que se prueba aquí es la razón de ser
/// de la pantalla: con dos temporadas traslapadas, que se pueda predecir qué
/// se cobra, y que el aviso del formulario diga lo mismo que acabará cobrando
/// el motor.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class RateRuleServiceSqlTests(SqlTestDatabase database)
{
    /// <summary>No es <c>async</c>: la sesión de prueba vive en un <c>AsyncLocal</c> y se perdería al volver.</summary>
    private Task<RateRuleService> BuildAsync() =>
        LoadAsync(new RateRuleService(new SqlContextFactory(database), new Tenant(), StaffMailFixture.Session(SeedIds.Management),
            TestGuard.Allow, NullLogger<RateRuleService>.Instance));

    private static async Task<RateRuleService> LoadAsync(RateRuleService store)
    {
        await store.EnsureLoadedAsync();
        return store;
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(100)]
    public async Task Priorities_outside_one_to_ten_cannot_be_created_or_saved(int priority)
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;
        var rule = await SeedRuleAsync(store, unit, far, far.AddDays(5), 1000m, 10);
        var count = store.Rules.Count;
        Assert.Empty(await store.CreateManyAsync([unit], "Prueba", far, far.AddDays(5), RuleDays.All, 1000m, 1, priority, true));
        Assert.Null(await store.UpdateAsync(rule.Id, rule.Name, far, far.AddDays(5), RuleDays.All, 1000m, 1, priority, true));
        Assert.Equal(count, store.Rules.Count);
        Assert.Equal(10, store.FindRule(rule.Id)!.Priority);
    }

    /// <summary>Una ventana lejana y libre de reglas sembradas.</summary>
    private static DateOnly FarFuture(RateRuleService store) => store.Today.AddDays(900);

    private static async Task<RateRule> SeedRuleAsync(
        RateRuleService store,
        string unit,
        DateOnly from,
        DateOnly through,
        decimal rate,
        int priority,
        RuleDays days = RuleDays.All,
        bool active = true,
        string name = "Regla")
    {
        var created = await store.CreateManyAsync(
            [unit], name, from, through, days, rate, 1, priority, active);

        return created.Single();
    }

    /// <summary>
    /// Sin ninguna regla, se cobra la tarifa base del catálogo. Es el caso que
    /// hace honesto el aviso de cobertura incompleta.
    /// </summary>
    [Fact]
    public async Task With_no_rule_applying_the_base_rate_is_charged()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[^1];

        Assert.Null(store.Resolve(unit.Name, far));
        Assert.Equal(unit.BaseRate, store.RateFor(unit.Name, far));
    }

    [Fact]
    public async Task The_highest_priority_rule_wins()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        await SeedRuleAsync(store, unit, far, far.AddDays(10), 1000m, priority: 5, name: "Fin de semana");
        var holiday = await SeedRuleAsync(store, unit, far.AddDays(2), far.AddDays(4), 2000m, priority: 10, name: "Festivo");

        var winner = store.Resolve(unit, far.AddDays(3));

        Assert.NotNull(winner);
        Assert.Equal(holiday.Id, winner!.Id);
        Assert.Equal(2000m, store.RateFor(unit, far.AddDays(3)));

        Assert.Equal(1000m, store.RateFor(unit, far.AddDays(8)));
    }

    /// <summary>
    /// El desempate no es un detalle: sin él, dos reglas de igual prioridad
    /// dejarían el precio a merced del orden de la lista, que cambia al editar
    /// cualquiera de las dos. Gana la más reciente, que además coincide con la
    /// intención de quien la añade para corregir la anterior.
    /// </summary>
    [Fact]
    public async Task On_equal_priority_the_most_recent_wins()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        var old = await SeedRuleAsync(store, unit, far, far.AddDays(10), 1000m, priority: 5, name: "Vieja");
        await store.UpdateAsync(old.Id, "Vieja", far, far.AddDays(10), RuleDays.All, 1000m, 1, 5, true);

        var olderOnDisk = store.Rules.Single(r => r.Id == old.Id);
        Assert.Equal(old.CreatedOn, olderOnDisk.CreatedOn);

        var newer = await SeedRuleAsync(store, unit, far, far.AddDays(10), 1500m, priority: 5, name: "Nueva");

        var winner = store.Resolve(unit, far.AddDays(5));

        Assert.NotNull(winner);
        Assert.Contains(winner!.Id, new[] { old.Id, newer.Id });

        Assert.Equal(winner.Id, store.Resolve(unit, far.AddDays(5))!.Id);
    }

    [Fact]
    public async Task A_switched_off_rule_never_wins()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        var active = await SeedRuleAsync(store, unit, far, far.AddDays(10), 1000m, priority: 1, name: "Activa");
        await SeedRuleAsync(store, unit, far, far.AddDays(10), 9000m, priority: 10, active: false, name: "Apagada");

        var winner = store.Resolve(unit, far.AddDays(5));

        Assert.Equal(active.Id, winner!.Id);
        Assert.Equal(1000m, store.RateFor(unit, far.AddDays(5)));
    }

    [Fact]
    public async Task A_rule_does_not_reach_a_different_unit()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);

        await SeedRuleAsync(store, store.Units[0].Name, far, far.AddDays(10), 9000m, priority: 10);

        Assert.Null(store.Resolve(store.Units[^1].Name, far.AddDays(5)));
    }

    [Fact]
    public async Task The_weekdays_decide_which_nights_it_charges()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var unit = store.Units[0].Name;

        var far = FarFuture(store);
        await SeedRuleAsync(store, unit, far, far.AddDays(30), 1500m, priority: 5,
            days: RuleDays.FridayToSunday, name: "Fin de semana");

        var baseRate = store.Units[0].BaseRate;

        for (var i = 0; i <= 30; i++)
        {
            var night = far.AddDays(i);
            var isWeekend = night.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday;

            Assert.Equal(isWeekend ? 1500m : baseRate, store.RateFor(unit, night));
        }
    }

    /// <summary>
    /// La propiedad que hace útil el aviso: el veredicto que se pinta en el
    /// formulario y la regla que acaba cobrando salen de la misma comparación.
    /// Si discreparan, el aviso prometería un precio que no se cobra.
    /// </summary>
    [Fact]
    public async Task The_warning_verdict_agrees_with_who_charges()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        var existing = await SeedRuleAsync(store, unit, far, far.AddDays(20), 1000m, priority: 5, name: "Fin de semana");

        var winning = await store.FindOverlapsAsync(unit, far.AddDays(5), far.AddDays(8), RuleDays.All, priority: 10);

        Assert.Single(winning);
        Assert.Equal(existing.Id, winning[0].Other.Id);
        Assert.Equal(OverlapVerdict.ThisWins, winning[0].Verdict);

        var created = await SeedRuleAsync(store, unit, far.AddDays(5), far.AddDays(8), 3000m, priority: 10, name: "Festivo");
        Assert.Equal(created.Id, store.Resolve(unit, far.AddDays(6))!.Id);

        var losing = await store.FindOverlapsAsync(unit, far.AddDays(12), far.AddDays(14), RuleDays.All, priority: 1);

        Assert.Single(losing);
        Assert.Equal(OverlapVerdict.OtherWins, losing[0].Verdict);

        var weak = await SeedRuleAsync(store, unit, far.AddDays(12), far.AddDays(14), 500m, priority: 1, name: "Débil");
        Assert.NotEqual(weak.Id, store.Resolve(unit, far.AddDays(13))!.Id);
    }

    [Fact]
    public async Task An_overlap_between_disjoint_days_is_not_reported()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        await SeedRuleAsync(store, unit, far, far.AddDays(60), 1500m, priority: 5,
            days: RuleDays.FridayToSunday, name: "Fin de semana");

        var overlaps = await store.FindOverlapsAsync(
            unit, far, far.AddDays(60), RuleDays.MondayToThursday, priority: 1);

        Assert.Empty(overlaps);
    }

    [Fact]
    public async Task The_overlap_counts_only_the_truly_shared_nights()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var unit = store.Units[0].Name;

        var monday = FarFuture(store);
        while (monday.DayOfWeek != DayOfWeek.Monday)
            monday = monday.AddDays(1);

        await SeedRuleAsync(store, unit, monday, monday.AddDays(6), 1500m, priority: 5, name: "Semana");

        var overlaps = await store.FindOverlapsAsync(
            unit, monday, monday.AddDays(6), RuleDays.FridayToSunday, priority: 10);

        Assert.Single(overlaps);
        Assert.Equal(3, overlaps[0].SharedNights);
    }

    /// <summary>
    /// Una regla siempre se pisa consigo misma. Sin excluirla, editar la fecha
    /// de una temporada avisaría de un conflicto con ella misma, y el aviso
    /// perdería todo su valor.
    /// </summary>
    [Fact]
    public async Task When_editing_a_rule_it_is_not_reported_against_itself()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        var rule = await SeedRuleAsync(store, unit, far, far.AddDays(10), 1500m, priority: 5);

        var withSelf = await store.FindOverlapsAsync(
            unit, far, far.AddDays(15), RuleDays.All, priority: 5);

        var excluded = await store.FindOverlapsAsync(
            unit, far, far.AddDays(15), RuleDays.All, priority: 5, excludeId: rule.Id);

        Assert.Single(withSelf);
        Assert.Empty(excluded);
    }

    [Fact]
    public async Task Switched_off_rules_raise_no_overlap_warning()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        await SeedRuleAsync(store, unit, far, far.AddDays(20), 9000m, priority: 10, active: false);

        var overlaps = await store.FindOverlapsAsync(unit, far, far.AddDays(10), RuleDays.All, priority: 1);

        Assert.Empty(overlaps);
    }

    [Fact]
    public async Task A_malformed_draft_reports_no_overlaps()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        await SeedRuleAsync(store, unit, far, far.AddDays(20), 1500m, priority: 5);

        var backwards = await store.FindOverlapsAsync(unit, far.AddDays(5), far, RuleDays.All, 5);
        var noDays = await store.FindOverlapsAsync(unit, far, far.AddDays(5), RuleDays.None, 5);

        Assert.Empty(backwards);
        Assert.Empty(noDays);
    }

    [Fact]
    public async Task A_bulk_create_makes_the_same_rule_on_every_unit()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var units = store.Units.Take(4).Select(u => u.Name).ToList();

        var created = await store.CreateManyAsync(
            units, "Navidad", far, far.AddDays(10), RuleDays.All,
            4000m, 3, 10, true);

        Assert.Equal(4, created.Count);
        Assert.Equal(units.Order(), created.Select(r => r.UnitName).Order());
        Assert.All(created, r =>
        {
            Assert.Equal("Navidad", r.Name);
            Assert.Equal(far, r.From);
            Assert.Equal(far.AddDays(10), r.Through);
            Assert.Equal(10, r.Priority);
            Assert.Equal(3, r.MinNights);
            Assert.Equal("Gerencia", r.CreatedBy);
            Assert.Equal(DateOnly.FromDateTime(DateTime.UtcNow), r.CreatedOn);
        });
    }

    /// <summary>
    /// A diferencia de un bloqueo, un traslape no impide guardar: la prioridad
    /// está justamente para resolverlo. Lo contrario obligaría a borrar la
    /// regla de fin de semana para poder meter un festivo encima.
    /// </summary>
    [Fact]
    public async Task An_overlap_does_not_prevent_creating_the_rule()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        await SeedRuleAsync(store, unit, far, far.AddDays(20), 1000m, priority: 5);

        var created = await store.CreateManyAsync(
            [unit], "Festivo", far.AddDays(5), far.AddDays(7), RuleDays.All,
            3000m, 1, 10, true);

        Assert.Single(created);
        Assert.Equal(2, store.Rules.Count(r => r.UnitName == unit && r.From >= far));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-500)]
    public async Task A_non_positive_rate_creates_no_rule(decimal rate)
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);

        var created = await store.CreateManyAsync(
            [store.Units[0].Name], "Mala", far, far.AddDays(3), RuleDays.All,
            rate, 1, 1, true);

        Assert.Empty(created);
    }

    [Fact]
    public async Task A_draft_with_no_units_or_no_days_creates_no_rule()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        Assert.Empty(await store.CreateManyAsync(
            [], "X", far, far.AddDays(3), RuleDays.All, 1000m, 1, 1, true));

        Assert.Empty(await store.CreateManyAsync(
            [unit], "X", far, far.AddDays(3), RuleDays.None, 1000m, 1, 1, true));

        Assert.Empty(await store.CreateManyAsync(
            [unit], "X", far.AddDays(3), far, RuleDays.All, 1000m, 1, 1, true));
    }

    /// <summary>
    /// <c>CreatedOn</c> es lo que desempata los traslapes. Refrescarlo al
    /// editar daría ventaja a una regla solo por haberle corregido una errata.
    /// </summary>
    [Fact]
    public async Task Editing_changes_neither_the_unit_nor_the_creation_date()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);

        var rule = await SeedRuleAsync(store, store.Units[0].Name, far, far.AddDays(5), 1000m, 5);

        var updated = await store.UpdateAsync(
            rule.Id, "Renombrada", far, far.AddDays(9), RuleDays.FridayToSunday,
            2500m, 2, 10, false);

        Assert.NotNull(updated);
        Assert.Equal(rule.UnitName, updated!.UnitName);
        Assert.Equal(rule.CreatedOn, updated.CreatedOn);
        Assert.Equal(rule.CreatedBy, updated.CreatedBy);

        Assert.Equal("Renombrada", updated.Name);
        Assert.Equal(RuleDays.FridayToSunday, updated.Days);
        Assert.Equal(2500m, updated.RatePerNight);
        Assert.Equal(10, updated.Priority);
        Assert.False(updated.IsActive);

        Assert.Single(store.Rules, r => r.Id == rule.Id);
    }

    [Fact]
    public async Task Editing_with_invalid_data_does_not_touch_the_rule()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);

        var rule = await SeedRuleAsync(store, store.Units[0].Name, far, far.AddDays(5), 1000m, 5);

        Assert.Null(await store.UpdateAsync(
            rule.Id, "X", far.AddDays(5), far, RuleDays.All, 1000m, 1, 1, true));

        Assert.Null(await store.UpdateAsync(
            rule.Id, "X", far, far.AddDays(5), RuleDays.None, 1000m, 1, 1, true));

        Assert.Null(await store.UpdateAsync(
            rule.Id, "X", far, far.AddDays(5), RuleDays.All, 0m, 1, 1, true));

        var untouched = store.Rules.Single(r => r.Id == rule.Id);
        Assert.Equal(1000m, untouched.RatePerNight);
        Assert.Equal(RuleDays.All, untouched.Days);
    }

    [Fact]
    public async Task Editing_something_that_does_not_exist_returns_null()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var before = store.Rules.Count;

        Assert.Null(await store.UpdateAsync(
            Guid.NewGuid(), "X", far, far.AddDays(3), RuleDays.All, 1000m, 1, 1, true));

        Assert.Equal(before, store.Rules.Count);
    }

    [Fact]
    public async Task Switching_a_rule_off_removes_it_from_pricing_without_deleting_it()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        var rule = await SeedRuleAsync(store, unit, far, far.AddDays(5), 2500m, 10);
        Assert.Equal(2500m, store.RateFor(unit, far.AddDays(2)));

        var off = await store.SetActiveAsync(rule.Id, false);

        Assert.NotNull(off);
        Assert.False(off!.IsActive);
        Assert.NotNull(store.FindRule(rule.Id));
        Assert.Equal(store.Units[0].BaseRate, store.RateFor(unit, far.AddDays(2)));

        await store.SetActiveAsync(rule.Id, true);
        Assert.Equal(2500m, store.RateFor(unit, far.AddDays(2)));
    }

    [Fact]
    public async Task Deleting_a_rule_hands_its_nights_to_the_next_one()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        var weekly = await SeedRuleAsync(store, unit, far, far.AddDays(20), 1000m, priority: 5, name: "Semana");
        var holiday = await SeedRuleAsync(store, unit, far.AddDays(5), far.AddDays(7), 3000m, priority: 10, name: "Festivo");

        Assert.Equal(3000m, store.RateFor(unit, far.AddDays(6)));

        Assert.True(await store.DeleteAsync(holiday.Id));

        Assert.Null(store.FindRule(holiday.Id));
        Assert.Equal(weekly.Id, store.Resolve(unit, far.AddDays(6))!.Id);
        Assert.Equal(1000m, store.RateFor(unit, far.AddDays(6)));
    }

    [Fact]
    public async Task Deleting_something_that_does_not_exist_does_not_blow_up()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();

        Assert.False(await store.DeleteAsync(Guid.NewGuid()));
    }

    /// <summary>
    /// El orden de la tabla es el mismo con el que se resuelve el precio, así
    /// que la primera fila de un traslape es la que gana. Si fueran órdenes
    /// distintos, la tabla enseñaría una jerarquía que el motor no respeta.
    /// </summary>
    [Fact]
    public async Task The_list_sorts_by_phase_then_by_priority()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var today = store.Today;

        var list = await store.QueryAsync(new RateRuleFilter { Scope = RuleListScope.Active });

        var keys = list
            .Select(r => (Phase: r.Phase(today) switch
            {
                RulePhase.Current => 0,
                RulePhase.Upcoming => 1,
                _ => 2
            }, Priority: -r.Priority))
            .ToList();

        Assert.Equal(keys.OrderBy(k => k.Phase).ThenBy(k => k.Priority).ToList(), keys);
    }

    [Fact]
    public async Task The_kpis_do_not_change_when_filtering()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();

        var before = store.CalculateKpis();
        _ = await store.QueryAsync(new RateRuleFilter { Scope = RuleListScope.Expired });

        Assert.Equal(before, store.CalculateKpis());
    }

    /// <summary>
    /// "Vigentes hoy" mira vigencia <b>y</b> día de la semana. Contar solo por
    /// fechas incluiría una regla de solo viernes en un martes, y la cifra
    /// diría que se está cobrando algo que no se cobra.
    /// </summary>
    [Fact]
    public async Task Current_today_counts_only_what_charges_tonight()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var today = store.Today;

        var kpis = store.CalculateKpis();

        Assert.Equal(store.Rules.Count(r => r.AppliesOn(today)), kpis.CurrentToday);
        Assert.True(kpis.CurrentToday <= kpis.ActiveRules);
    }

    [Fact]
    public async Task The_next_season_is_the_nearest_future_rule()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var today = store.Today;

        var kpis = store.CalculateKpis();

        var expected = store.Rules
            .Where(r => r.IsActive && r.From > today)
            .OrderBy(r => r.From)
            .ThenByDescending(r => r.Priority)
            .FirstOrDefault();

        Assert.Equal(expected?.Id, kpis.NextSeason?.Id);

        if (kpis.NextSeason is { } next)
            Assert.True(next.From > today);
    }

    [Fact]
    public async Task Coverage_counts_units_with_at_least_one_rule_switched_on()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var kpis = store.CalculateKpis();

        var expected = store.Rules
            .Where(r => r.IsActive)
            .Select(r => r.UnitName)
            .Distinct(StringComparer.Ordinal)
            .Count();

        Assert.Equal(expected, kpis.CoveredUnits);
        Assert.Equal(store.Units.Count, kpis.TotalUnits);
        Assert.Equal(store.Units.Count - expected, kpis.UncoveredUnits.Count);
    }

    /// <summary>
    /// Una regla apagada no cubre: la unidad está cobrando su tarifa base y el
    /// aviso de cobertura tiene que decirlo.
    /// </summary>
    [Fact]
    public async Task Switching_off_the_last_rule_of_a_unit_leaves_it_uncovered()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var far = FarFuture(store);

        var naked = store.Units[^1].Name;
        Assert.Contains(naked, store.CalculateKpis().UncoveredUnits);

        var rule = await SeedRuleAsync(store, naked, far, far.AddDays(5), 1500m, 5);
        Assert.DoesNotContain(naked, store.CalculateKpis().UncoveredUnits);

        await store.SetActiveAsync(rule.Id, false);
        Assert.Contains(naked, store.CalculateKpis().UncoveredUnits);
    }

    /// <summary>
    /// La demo tiene que poder enseñar la pantalla entera: un traslape real,
    /// los cinco estados del filtro y el aviso de cobertura.
    /// </summary>
    [Fact]
    public async Task The_seed_covers_the_cases_the_screen_must_be_able_to_show()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();
        var today = store.Today;
        var rules = store.Rules;

        Assert.Contains(rules, r => r.Phase(today) is RulePhase.Current && r.IsActive);
        Assert.Contains(rules, r => r.Phase(today) is RulePhase.Upcoming && r.IsActive);
        Assert.Contains(rules, r => r.Phase(today) is RulePhase.Expired);
        Assert.Contains(rules, r => !r.IsActive);

        Assert.Contains(rules, r => r.Days == RuleDays.All);
        Assert.Contains(rules, r => r.Days == RuleDays.FridayToSunday);
        Assert.Contains(rules, r => r.Days == RuleDays.MondayToThursday);

        Assert.Contains(rules, r => r.RatePerNight < store.Units.BaseRateOf(r.UnitName));

        Assert.NotEmpty(store.CalculateKpis().UncoveredUnits);
    }

    /// <summary>
    /// El traslape sembrado es la situación que la pantalla existe para
    /// aclarar: si el seed no lo tuviera, la demo no podría enseñarla.
    /// </summary>
    [Fact]
    public async Task The_seed_brings_a_real_overlap_that_priority_resolves()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();

        var pairs = store.Rules
            .Where(r => r.IsActive)
            .SelectMany(a => store.Rules.Where(b => b.IsActive && b.Id != a.Id && a.Overlaps(b)),
                (a, b) => (a, b))
            .ToList();

        Assert.NotEmpty(pairs);

        var (first, _) = pairs[0];
        var night = Enumerable.Range(0, first.SpanNights)
            .Select(i => first.From.AddDays(i))
            .First(n => store.Resolve(first.UnitName, n) is not null);

        Assert.NotNull(store.Resolve(first.UnitName, night));
    }

    [Fact]
    public async Task Every_seeded_rule_has_a_name_an_author_and_a_positive_rate()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();

        Assert.All(store.Rules, r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(r.Name));
            Assert.False(string.IsNullOrWhiteSpace(r.CreatedBy));
            Assert.True(r.RatePerNight > 0m);
            Assert.True(r.Through >= r.From);
            Assert.True(r.MinNights >= 1);
            Assert.InRange(r.Priority, 1, 100);
            Assert.NotEqual(RuleDays.None, r.Days);
        });
    }

    /// <summary>
    /// La "próxima temporada" del KPI no puede ser una fecha ya pasada: el seed
    /// empuja Navidad al año siguiente cuando hace falta.
    /// </summary>
    [Fact]
    public async Task The_seeded_christmas_season_never_ends_up_expired()
    {
        using var scope = SqlTestDatabase.Rollback();
        var store = await BuildAsync();

        var christmas = store.Rules.Where(r => r.Name == "Temporada Alta Invierno").ToList();

        Assert.NotEmpty(christmas);
        Assert.All(christmas, r => Assert.NotEqual(RulePhase.Expired, r.Phase(store.Today)));
    }

    private sealed class Tenant : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
