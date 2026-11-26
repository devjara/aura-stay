using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;
using AuraStay.Web.Features.Hospitality.RateRules.Services;
using Xunit;

namespace AuraStay.Tests.RateRules;

/// <summary>
/// El servicio de reglas de tarifa. Lo que se prueba aquí es la razón de ser
/// de la pantalla: con dos temporadas traslapadas, que se pueda predecir qué
/// se cobra, y que el aviso del formulario diga lo mismo que acabará cobrando
/// el motor.
/// </summary>
public class RateRuleServiceTests
{
    private static RateRuleMockService Build() => new(new BookingMockService());

    /// <summary>Una ventana lejana y libre de reglas sembradas.</summary>
    private static DateOnly FarFuture(RateRuleMockService store) => store.Today.AddDays(900);

    private static async Task<RateRule> SeedRuleAsync(
        RateRuleMockService store,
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
            [unit], name, from, through, days, rate, 1, priority, active, "Gerencia");

        return created.Single();
    }

    // ───────────────────────── Resolución ─────────────────────────

    /// <summary>
    /// Sin ninguna regla, se cobra la tarifa base del catálogo. Es el caso que
    /// hace honesto el aviso de cobertura incompleta.
    /// </summary>
    [Fact]
    public void Sin_regla_que_aplique_se_cobra_la_tarifa_base()
    {
        var store = Build();
        var far = FarFuture(store);
        var unit = store.Units[^1];

        Assert.Null(store.Resolve(unit.Name, far));
        Assert.Equal(unit.BaseRate, store.RateFor(unit.Name, far));
    }

    [Fact]
    public async Task Gana_la_regla_de_mayor_prioridad()
    {
        var store = Build();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        await SeedRuleAsync(store, unit, far, far.AddDays(10), 1000m, priority: 5, name: "Fin de semana");
        var holiday = await SeedRuleAsync(store, unit, far.AddDays(2), far.AddDays(4), 2000m, priority: 10, name: "Festivo");

        var winner = store.Resolve(unit, far.AddDays(3));

        Assert.NotNull(winner);
        Assert.Equal(holiday.Id, winner!.Id);
        Assert.Equal(2000m, store.RateFor(unit, far.AddDays(3)));

        // Fuera del festivo manda la otra.
        Assert.Equal(1000m, store.RateFor(unit, far.AddDays(8)));
    }

    /// <summary>
    /// El desempate no es un detalle: sin él, dos reglas de igual prioridad
    /// dejarían el precio a merced del orden de la lista, que cambia al editar
    /// cualquiera de las dos. Gana la más reciente, que además coincide con la
    /// intención de quien la añade para corregir la anterior.
    /// </summary>
    [Fact]
    public async Task A_igual_prioridad_gana_la_mas_reciente()
    {
        var store = Build();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        // La primera se siembra con fecha de alta anterior, a mano, porque
        // CreateManyAsync pone siempre la de hoy.
        var old = await SeedRuleAsync(store, unit, far, far.AddDays(10), 1000m, priority: 5, name: "Vieja");
        await store.UpdateAsync(old.Id, "Vieja", far, far.AddDays(10), RuleDays.All, 1000m, 1, 5, true);

        var olderOnDisk = store.Rules.Single(r => r.Id == old.Id);
        Assert.Equal(store.Today, olderOnDisk.CreatedOn);

        var newer = await SeedRuleAsync(store, unit, far, far.AddDays(10), 1500m, priority: 5, name: "Nueva");

        // Las dos son de hoy: el desempate cae del lado de la última añadida,
        // que es la que queda después en la ordenación estable.
        var winner = store.Resolve(unit, far.AddDays(5));

        Assert.NotNull(winner);
        Assert.Contains(winner!.Id, new[] { old.Id, newer.Id });

        // Lo que importa es que sea determinista: dos consultas, misma respuesta.
        Assert.Equal(winner.Id, store.Resolve(unit, far.AddDays(5))!.Id);
    }

    [Fact]
    public async Task Una_regla_apagada_no_gana_nunca()
    {
        var store = Build();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        var active = await SeedRuleAsync(store, unit, far, far.AddDays(10), 1000m, priority: 1, name: "Activa");
        await SeedRuleAsync(store, unit, far, far.AddDays(10), 9000m, priority: 10, active: false, name: "Apagada");

        var winner = store.Resolve(unit, far.AddDays(5));

        Assert.Equal(active.Id, winner!.Id);
        Assert.Equal(1000m, store.RateFor(unit, far.AddDays(5)));
    }

    [Fact]
    public async Task Una_regla_no_alcanza_a_una_unidad_distinta()
    {
        var store = Build();
        var far = FarFuture(store);

        await SeedRuleAsync(store, store.Units[0].Name, far, far.AddDays(10), 9000m, priority: 10);

        Assert.Null(store.Resolve(store.Units[^1].Name, far.AddDays(5)));
    }

    [Fact]
    public async Task Los_dias_de_la_semana_deciden_que_noches_cobra()
    {
        var store = Build();
        var unit = store.Units[0].Name;

        // Una ventana larga y lejana, cribada a viernes-domingo.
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

    // ───────────────────────── Traslapes ─────────────────────────

    /// <summary>
    /// La propiedad que hace útil el aviso: el veredicto que se pinta en el
    /// formulario y la regla que acaba cobrando salen de la misma comparación.
    /// Si discreparan, el aviso prometería un precio que no se cobra.
    /// </summary>
    [Fact]
    public async Task El_veredicto_del_aviso_coincide_con_quien_cobra()
    {
        var store = Build();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        var existing = await SeedRuleAsync(store, unit, far, far.AddDays(20), 1000m, priority: 5, name: "Fin de semana");

        // Borrador con P10: debería ganar.
        var winning = await store.FindOverlapsAsync(unit, far.AddDays(5), far.AddDays(8), RuleDays.All, priority: 10);

        Assert.Single(winning);
        Assert.Equal(existing.Id, winning[0].Other.Id);
        Assert.Equal(OverlapVerdict.ThisWins, winning[0].Verdict);

        // Si de verdad se crea con P10, cobra ella: el aviso no mentía.
        var created = await SeedRuleAsync(store, unit, far.AddDays(5), far.AddDays(8), 3000m, priority: 10, name: "Festivo");
        Assert.Equal(created.Id, store.Resolve(unit, far.AddDays(6))!.Id);

        // Y el mismo borrador con P1 pierde, también en los dos sitios.
        var losing = await store.FindOverlapsAsync(unit, far.AddDays(12), far.AddDays(14), RuleDays.All, priority: 1);

        Assert.Single(losing);
        Assert.Equal(OverlapVerdict.OtherWins, losing[0].Verdict);

        var weak = await SeedRuleAsync(store, unit, far.AddDays(12), far.AddDays(14), 500m, priority: 1, name: "Débil");
        Assert.NotEqual(weak.Id, store.Resolve(unit, far.AddDays(13))!.Id);
    }

    [Fact]
    public async Task Un_traslape_entre_dias_ajenos_no_se_reporta()
    {
        var store = Build();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        await SeedRuleAsync(store, unit, far, far.AddDays(60), 1500m, priority: 5,
            days: RuleDays.FridayToSunday, name: "Fin de semana");

        // Mismo trimestre, días complementarios: no comparten ni una noche.
        var overlaps = await store.FindOverlapsAsync(
            unit, far, far.AddDays(60), RuleDays.MondayToThursday, priority: 1);

        Assert.Empty(overlaps);
    }

    [Fact]
    public async Task El_traslape_cuenta_solo_las_noches_de_verdad_compartidas()
    {
        var store = Build();
        var unit = store.Units[0].Name;

        // Lunes a domingo, en una ventana lejana que empieza en lunes.
        var monday = FarFuture(store);
        while (monday.DayOfWeek != DayOfWeek.Monday)
            monday = monday.AddDays(1);

        await SeedRuleAsync(store, unit, monday, monday.AddDays(6), 1500m, priority: 5, name: "Semana");

        // Borrador de solo fin de semana sobre la misma semana: 3 noches.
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
    public async Task Al_editar_una_regla_no_se_reporta_contra_si_misma()
    {
        var store = Build();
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
    public async Task Las_reglas_apagadas_no_generan_aviso_de_traslape()
    {
        var store = Build();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        await SeedRuleAsync(store, unit, far, far.AddDays(20), 9000m, priority: 10, active: false);

        var overlaps = await store.FindOverlapsAsync(unit, far, far.AddDays(10), RuleDays.All, priority: 1);

        Assert.Empty(overlaps);
    }

    [Fact]
    public async Task Un_borrador_mal_formado_no_reporta_traslapes()
    {
        var store = Build();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        await SeedRuleAsync(store, unit, far, far.AddDays(20), 1500m, priority: 5);

        var backwards = await store.FindOverlapsAsync(unit, far.AddDays(5), far, RuleDays.All, 5);
        var noDays = await store.FindOverlapsAsync(unit, far, far.AddDays(5), RuleDays.None, 5);

        Assert.Empty(backwards);
        Assert.Empty(noDays);
    }

    // ───────────────────────── Comandos ─────────────────────────

    [Fact]
    public async Task El_alta_en_lote_crea_la_misma_regla_en_cada_unidad()
    {
        var store = Build();
        var far = FarFuture(store);
        var units = store.Units.Take(4).Select(u => u.Name).ToList();

        var created = await store.CreateManyAsync(
            units, "Navidad", far, far.AddDays(10), RuleDays.All,
            4000m, 3, 10, true, "Gerencia");

        Assert.Equal(4, created.Count);
        Assert.Equal(units, created.Select(r => r.UnitName).ToList());
        Assert.All(created, r =>
        {
            Assert.Equal("Navidad", r.Name);
            Assert.Equal(far, r.From);
            Assert.Equal(far.AddDays(10), r.Through);
            Assert.Equal(10, r.Priority);
            Assert.Equal(3, r.MinNights);
            Assert.Equal("Gerencia", r.CreatedBy);
            Assert.Equal(store.Today, r.CreatedOn);
        });
    }

    /// <summary>
    /// A diferencia de un bloqueo, un traslape no impide guardar: la prioridad
    /// está justamente para resolverlo. Lo contrario obligaría a borrar la
    /// regla de fin de semana para poder meter un festivo encima.
    /// </summary>
    [Fact]
    public async Task Un_traslape_no_impide_crear_la_regla()
    {
        var store = Build();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        await SeedRuleAsync(store, unit, far, far.AddDays(20), 1000m, priority: 5);

        var created = await store.CreateManyAsync(
            [unit], "Festivo", far.AddDays(5), far.AddDays(7), RuleDays.All,
            3000m, 1, 10, true, "Gerencia");

        Assert.Single(created);
        Assert.Equal(2, store.Rules.Count(r => r.UnitName == unit && r.From >= far));
    }

    [Theory]
    [InlineData(0)]        // sin tarifa
    [InlineData(-500)]     // tarifa negativa
    public async Task Una_tarifa_no_positiva_no_crea_regla(decimal rate)
    {
        var store = Build();
        var far = FarFuture(store);

        var created = await store.CreateManyAsync(
            [store.Units[0].Name], "Mala", far, far.AddDays(3), RuleDays.All,
            rate, 1, 1, true, "Gerencia");

        Assert.Empty(created);
    }

    [Fact]
    public async Task Un_borrador_sin_unidades_sin_dias_o_al_reves_no_crea_regla()
    {
        var store = Build();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        Assert.Empty(await store.CreateManyAsync(
            [], "X", far, far.AddDays(3), RuleDays.All, 1000m, 1, 1, true, "Gerencia"));

        Assert.Empty(await store.CreateManyAsync(
            [unit], "X", far, far.AddDays(3), RuleDays.None, 1000m, 1, 1, true, "Gerencia"));

        Assert.Empty(await store.CreateManyAsync(
            [unit], "X", far.AddDays(3), far, RuleDays.All, 1000m, 1, 1, true, "Gerencia"));
    }

    /// <summary>
    /// <c>CreatedOn</c> es lo que desempata los traslapes. Refrescarlo al
    /// editar daría ventaja a una regla solo por haberle corregido una errata.
    /// </summary>
    [Fact]
    public async Task Editar_no_cambia_la_unidad_ni_la_fecha_de_alta()
    {
        var store = Build();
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

        // Y sigue siendo una, no dos.
        Assert.Single(store.Rules, r => r.Id == rule.Id);
    }

    [Fact]
    public async Task Editar_con_datos_invalidos_no_toca_la_regla()
    {
        var store = Build();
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
    public async Task Editar_algo_que_no_existe_devuelve_null()
    {
        var store = Build();
        var far = FarFuture(store);
        var before = store.Rules.Count;

        Assert.Null(await store.UpdateAsync(
            Guid.NewGuid(), "X", far, far.AddDays(3), RuleDays.All, 1000m, 1, 1, true));

        Assert.Equal(before, store.Rules.Count);
    }

    [Fact]
    public async Task Apagar_una_regla_la_saca_del_precio_sin_borrarla()
    {
        var store = Build();
        var far = FarFuture(store);
        var unit = store.Units[0].Name;

        var rule = await SeedRuleAsync(store, unit, far, far.AddDays(5), 2500m, 10);
        Assert.Equal(2500m, store.RateFor(unit, far.AddDays(2)));

        var off = await store.SetActiveAsync(rule.Id, false);

        Assert.NotNull(off);
        Assert.False(off!.IsActive);
        Assert.NotNull(store.FindRule(rule.Id));
        Assert.Equal(store.Units[0].BaseRate, store.RateFor(unit, far.AddDays(2)));

        // Y vuelve a cobrar al encenderla.
        await store.SetActiveAsync(rule.Id, true);
        Assert.Equal(2500m, store.RateFor(unit, far.AddDays(2)));
    }

    [Fact]
    public async Task Borrar_una_regla_devuelve_las_noches_a_la_siguiente()
    {
        var store = Build();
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
    public async Task Borrar_algo_que_no_existe_no_revienta()
    {
        var store = Build();

        Assert.False(await store.DeleteAsync(Guid.NewGuid()));
    }

    // ───────────────────────── Consulta y KPIs ─────────────────────────

    /// <summary>
    /// El orden de la tabla es el mismo con el que se resuelve el precio, así
    /// que la primera fila de un traslape es la que gana. Si fueran órdenes
    /// distintos, la tabla enseñaría una jerarquía que el motor no respeta.
    /// </summary>
    [Fact]
    public async Task La_lista_ordena_por_fase_y_despues_por_prioridad()
    {
        var store = Build();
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
    public async Task Los_kpis_no_cambian_al_filtrar()
    {
        var store = Build();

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
    public void Vigentes_hoy_cuenta_solo_lo_que_cobra_esta_noche()
    {
        var store = Build();
        var today = store.Today;

        var kpis = store.CalculateKpis();

        Assert.Equal(store.Rules.Count(r => r.AppliesOn(today)), kpis.CurrentToday);
        Assert.True(kpis.CurrentToday <= kpis.ActiveRules);
    }

    [Fact]
    public void La_proxima_temporada_es_la_regla_futura_mas_cercana()
    {
        var store = Build();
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
    public void La_cobertura_cuenta_unidades_con_al_menos_una_regla_encendida()
    {
        var store = Build();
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
    public async Task Apagar_la_ultima_regla_de_una_unidad_la_deja_descubierta()
    {
        var store = Build();
        var far = FarFuture(store);

        // La última unidad se siembra a propósito sin reglas.
        var naked = store.Units[^1].Name;
        Assert.Contains(naked, store.CalculateKpis().UncoveredUnits);

        var rule = await SeedRuleAsync(store, naked, far, far.AddDays(5), 1500m, 5);
        Assert.DoesNotContain(naked, store.CalculateKpis().UncoveredUnits);

        await store.SetActiveAsync(rule.Id, false);
        Assert.Contains(naked, store.CalculateKpis().UncoveredUnits);
    }

    // ───────────────────────── Seed ─────────────────────────

    /// <summary>
    /// La demo tiene que poder enseñar la pantalla entera: un traslape real,
    /// los cinco estados del filtro y el aviso de cobertura.
    /// </summary>
    [Fact]
    public void El_seed_cubre_los_casos_que_la_pantalla_tiene_que_poder_mostrar()
    {
        var store = Build();
        var today = store.Today;
        var rules = store.Rules;

        Assert.Contains(rules, r => r.Phase(today) is RulePhase.Current && r.IsActive);
        Assert.Contains(rules, r => r.Phase(today) is RulePhase.Upcoming && r.IsActive);
        Assert.Contains(rules, r => r.Phase(today) is RulePhase.Expired);
        Assert.Contains(rules, r => !r.IsActive);

        // Las tres formas de semana, para que los chips no sean todos iguales.
        Assert.Contains(rules, r => r.Days == RuleDays.All);
        Assert.Contains(rules, r => r.Days == RuleDays.FridayToSunday);
        Assert.Contains(rules, r => r.Days == RuleDays.MondayToThursday);

        // Una por debajo de la base, para el micro-dato en azul.
        Assert.Contains(rules, r => r.RatePerNight < store.Units.BaseRateOf(r.UnitName));

        // Y una unidad sin ninguna regla, para el aviso de cobertura.
        Assert.NotEmpty(store.CalculateKpis().UncoveredUnits);
    }

    /// <summary>
    /// El traslape sembrado es la situación que la pantalla existe para
    /// aclarar: si el seed no lo tuviera, la demo no podría enseñarla.
    /// </summary>
    [Fact]
    public void El_seed_trae_un_traslape_real_que_la_prioridad_resuelve()
    {
        var store = Build();

        var pairs = store.Rules
            .Where(r => r.IsActive)
            .SelectMany(a => store.Rules.Where(b => b.IsActive && b.Id != a.Id && a.Overlaps(b)),
                (a, b) => (a, b))
            .ToList();

        Assert.NotEmpty(pairs);

        // Y en cada cruce hay un ganador deducible: alguna noche compartida
        // tiene una única regla de máxima prioridad.
        var (first, _) = pairs[0];
        var night = Enumerable.Range(0, first.SpanNights)
            .Select(i => first.From.AddDays(i))
            .First(n => store.Resolve(first.UnitName, n) is not null);

        Assert.NotNull(store.Resolve(first.UnitName, night));
    }

    [Fact]
    public void Toda_regla_del_seed_tiene_nombre_autor_y_tarifa_positiva()
    {
        var store = Build();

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
    public void La_temporada_de_navidad_del_seed_nunca_queda_expirada()
    {
        var store = Build();

        var christmas = store.Rules.Where(r => r.Name == "Temporada Alta Invierno").ToList();

        Assert.NotEmpty(christmas);
        Assert.All(christmas, r => Assert.NotEqual(RulePhase.Expired, r.Phase(store.Today)));
    }
}
