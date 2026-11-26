using AuraStay.Web.Features.Hospitality.RateRules.Models;
using Xunit;

namespace AuraStay.Tests.RateRules;

/// <summary>
/// El filtro de la lista de reglas. Los cinco estados no son excluyentes por
/// construcción —una regla puede estar encendida y expirada— y es ahí donde
/// un filtro mal resuelto esconde lo que se está buscando.
/// </summary>
public class RateRuleFilterTests
{
    private static readonly DateOnly Today = new(2026, 11, 25); // miércoles

    private static RateRule Rule(
        int fromOffset,
        int throughOffset,
        RuleDays days = RuleDays.All,
        bool active = true,
        string name = "Temporada Alta",
        string unit = "Suite Aura") => new()
    {
        Id = Guid.NewGuid(),
        Name = name,
        UnitName = unit,
        From = Today.AddDays(fromOffset),
        Through = Today.AddDays(throughOffset),
        Days = days,
        RatePerNight = 2000m,
        Priority = 5,
        IsActive = active,
        CreatedOn = Today.AddDays(-10)
    };

    private static readonly RateRule CurrentAllDays = Rule(-3, 10);
    private static readonly RateRule CurrentFridaysOnly = Rule(-3, 10, RuleDays.Friday, name: "Solo Viernes");
    private static readonly RateRule Upcoming = Rule(20, 30, name: "Navidad");
    private static readonly RateRule Expired = Rule(-40, -10, name: "Semana Santa");
    private static readonly RateRule Off = Rule(-3, 10, active: false, name: "Congreso");

    [Fact]
    public void El_estado_por_defecto_trae_lo_encendido_vigente_o_no()
    {
        var filter = new RateRuleFilter();

        Assert.Equal(RuleListScope.Active, filter.Scope);
        Assert.True(filter.Matches(CurrentAllDays, Today));
        Assert.True(filter.Matches(Upcoming, Today));
        Assert.False(filter.Matches(Off, Today));
    }

    /// <summary>
    /// Una regla encendida pero ya expirada sigue estando "activa": el switch
    /// está en sí. Esconderla de "Activas" haría que apareciera y desapareciera
    /// sola al pasar su última noche, sin que nadie la haya tocado.
    /// </summary>
    [Fact]
    public void Una_regla_encendida_y_expirada_sigue_contando_como_activa()
    {
        var filter = new RateRuleFilter { Scope = RuleListScope.Active };

        Assert.True(Expired.IsActive);
        Assert.True(filter.Matches(Expired, Today));
    }

    /// <summary>
    /// "Vigentes hoy" es más estrecho que "Activas": pide vigencia y también
    /// día de la semana. Una regla de solo viernes no entra un miércoles.
    /// </summary>
    [Fact]
    public void Vigentes_hoy_exige_que_el_dia_de_la_semana_cuadre()
    {
        var filter = new RateRuleFilter { Scope = RuleListScope.CurrentToday };

        Assert.True(filter.Matches(CurrentAllDays, Today));
        Assert.False(filter.Matches(CurrentFridaysOnly, Today));
        Assert.False(filter.Matches(Upcoming, Today));
        Assert.False(filter.Matches(Off, Today));

        // El mismo filtro, un viernes: ahora sí entra.
        var friday = new DateOnly(2026, 11, 27);
        Assert.True(filter.Matches(CurrentFridaysOnly with { Through = friday }, friday));
    }

    [Fact]
    public void Proximas_trae_solo_lo_encendido_que_aun_no_empieza()
    {
        var filter = new RateRuleFilter { Scope = RuleListScope.Upcoming };

        Assert.True(filter.Matches(Upcoming, Today));
        Assert.False(filter.Matches(CurrentAllDays, Today));
        Assert.False(filter.Matches(Expired, Today));

        // Apagada y futura: no es "próxima", porque no va a cobrar.
        Assert.False(filter.Matches(Upcoming with { IsActive = false }, Today));
    }

    [Fact]
    public void Inactivas_trae_lo_apagado_sin_mirar_fechas()
    {
        var filter = new RateRuleFilter { Scope = RuleListScope.Inactive };

        Assert.True(filter.Matches(Off, Today));
        Assert.True(filter.Matches(Upcoming with { IsActive = false }, Today));
        Assert.False(filter.Matches(CurrentAllDays, Today));
    }

    [Fact]
    public void Expiradas_trae_lo_pasado_encendido_o_no()
    {
        var filter = new RateRuleFilter { Scope = RuleListScope.Expired };

        Assert.True(filter.Matches(Expired, Today));
        Assert.True(filter.Matches(Expired with { IsActive = false }, Today));
        Assert.False(filter.Matches(CurrentAllDays, Today));
    }

    /// <summary>
    /// El filtro de días pregunta por la forma de la regla, no por un día
    /// concreto: se busca "mis reglas de fin de semana", no "las que incluyen
    /// el viernes". Por eso pide que la máscara esté contenida en el grupo.
    /// </summary>
    [Fact]
    public void El_filtro_de_dias_pide_que_la_mascara_este_contenida_en_el_grupo()
    {
        var weekendFilter = new RateRuleFilter
        {
            Scope = RuleListScope.Active,
            Days = RuleDaysFilter.FridayToSunday
        };

        Assert.True(weekendFilter.Matches(Rule(-3, 10, RuleDays.FridayToSunday), Today));
        Assert.True(weekendFilter.Matches(Rule(-3, 10, RuleDays.Saturday), Today));

        // Toda la semana incluye el fin de semana, pero no es una regla de fin
        // de semana: incluirla haría inútil el filtro.
        Assert.False(weekendFilter.Matches(Rule(-3, 10, RuleDays.All), Today));

        // Y una mezcla a caballo entre los dos grupos no es de ninguno.
        Assert.False(weekendFilter.Matches(
            Rule(-3, 10, RuleDays.Monday | RuleDays.Friday), Today));
    }

    [Fact]
    public void Toda_la_semana_pide_los_siete_dias_exactos()
    {
        var filter = new RateRuleFilter { Days = RuleDaysFilter.WholeWeek };

        Assert.True(filter.Matches(Rule(-3, 10, RuleDays.All), Today));
        Assert.False(filter.Matches(Rule(-3, 10, RuleDays.All.Toggle(RuleDays.Sunday)), Today));
    }

    [Fact]
    public void Entre_semana_no_admite_dias_de_fin_de_semana()
    {
        var filter = new RateRuleFilter { Days = RuleDaysFilter.MondayToThursday };

        Assert.True(filter.Matches(Rule(-3, 10, RuleDays.MondayToThursday), Today));
        Assert.True(filter.Matches(Rule(-3, 10, RuleDays.Tuesday), Today));
        Assert.False(filter.Matches(Rule(-3, 10, RuleDays.FridayToSunday), Today));
    }

    [Fact]
    public void La_unidad_filtra_por_nombre_exacto()
    {
        var filter = new RateRuleFilter { UnitName = "Villa Arena" };

        Assert.True(filter.Matches(Rule(-3, 10, unit: "Villa Arena"), Today));
        Assert.False(filter.Matches(CurrentAllDays, Today));
    }

    [Theory]
    [InlineData("navidad")]
    [InlineData("NAVIDAD")]
    [InlineData("vidad")]
    public void El_buscador_ignora_mayusculas_y_busca_dentro(string needle)
    {
        var filter = new RateRuleFilter { Search = needle };

        Assert.True(filter.Matches(Upcoming, Today));
    }

    [Fact]
    public void El_buscador_tambien_mira_la_unidad()
    {
        var filter = new RateRuleFilter { Search = "aura" };

        Assert.True(filter.Matches(CurrentAllDays, Today));
        Assert.False(filter.Matches(Rule(-3, 10, unit: "Loft Salina"), Today));
    }

    [Fact]
    public void Los_filtros_se_combinan_y_todos_tienen_que_cumplirse()
    {
        var filter = new RateRuleFilter
        {
            Scope = RuleListScope.Active,
            Days = RuleDaysFilter.FridayToSunday,
            UnitName = "Suite Aura",
            Search = "fin de"
        };

        var match = Rule(-3, 10, RuleDays.FridayToSunday, name: "Fin de Semana", unit: "Suite Aura");
        Assert.True(filter.Matches(match, Today));

        // Cada condición por separado basta para dejarla fuera.
        Assert.False(filter.Matches(match with { IsActive = false }, Today));
        Assert.False(filter.Matches(match with { Days = RuleDays.All }, Today));
        Assert.False(filter.Matches(match with { UnitName = "Loft Salina" }, Today));
        Assert.False(filter.Matches(match with { Name = "Navidad" }, Today));
    }

    [Fact]
    public void El_estado_de_reposo_no_cuenta_como_filtro_activo()
    {
        Assert.False(new RateRuleFilter().HasAnyFilter);
        Assert.True(new RateRuleFilter { Search = "x" }.HasAnyFilter);
        Assert.True(new RateRuleFilter { Scope = RuleListScope.Expired }.HasAnyFilter);
        Assert.True(new RateRuleFilter { Days = RuleDaysFilter.WholeWeek }.HasAnyFilter);
        Assert.True(new RateRuleFilter { UnitName = "Suite Aura" }.HasAnyFilter);
    }
}
