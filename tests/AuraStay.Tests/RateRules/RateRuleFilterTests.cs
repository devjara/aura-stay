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
    public void The_default_scope_brings_what_is_switched_on_current_or_not()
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
    public void A_switched_on_expired_rule_still_counts_as_active()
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
    public void Current_today_requires_the_weekday_to_match()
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
    public void Upcoming_brings_only_what_is_on_and_has_not_started()
    {
        var filter = new RateRuleFilter { Scope = RuleListScope.Upcoming };

        Assert.True(filter.Matches(Upcoming, Today));
        Assert.False(filter.Matches(CurrentAllDays, Today));
        Assert.False(filter.Matches(Expired, Today));

        // Apagada y futura: no es "próxima", porque no va a cobrar.
        Assert.False(filter.Matches(Upcoming with { IsActive = false }, Today));
    }

    [Fact]
    public void Inactive_brings_what_is_off_without_looking_at_dates()
    {
        var filter = new RateRuleFilter { Scope = RuleListScope.Inactive };

        Assert.True(filter.Matches(Off, Today));
        Assert.True(filter.Matches(Upcoming with { IsActive = false }, Today));
        Assert.False(filter.Matches(CurrentAllDays, Today));
    }

    [Fact]
    public void Expired_brings_the_past_on_or_off()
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
    public void The_day_filter_requires_the_mask_to_be_contained_in_the_group()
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
    public void Whole_week_requires_exactly_seven_days()
    {
        var filter = new RateRuleFilter { Days = RuleDaysFilter.WholeWeek };

        Assert.True(filter.Matches(Rule(-3, 10, RuleDays.All), Today));
        Assert.False(filter.Matches(Rule(-3, 10, RuleDays.All.Toggle(RuleDays.Sunday)), Today));
    }

    [Fact]
    public void Weekdays_does_not_admit_weekend_days()
    {
        var filter = new RateRuleFilter { Days = RuleDaysFilter.MondayToThursday };

        Assert.True(filter.Matches(Rule(-3, 10, RuleDays.MondayToThursday), Today));
        Assert.True(filter.Matches(Rule(-3, 10, RuleDays.Tuesday), Today));
        Assert.False(filter.Matches(Rule(-3, 10, RuleDays.FridayToSunday), Today));
    }

    [Fact]
    public void The_unit_filters_by_exact_name()
    {
        var filter = new RateRuleFilter { UnitName = "Villa Arena" };

        Assert.True(filter.Matches(Rule(-3, 10, unit: "Villa Arena"), Today));
        Assert.False(filter.Matches(CurrentAllDays, Today));
    }

    [Theory]
    [InlineData("navidad")]
    [InlineData("NAVIDAD")]
    [InlineData("vidad")]
    public void Search_ignores_case_and_matches_inside(string needle)
    {
        var filter = new RateRuleFilter { Search = needle };

        Assert.True(filter.Matches(Upcoming, Today));
    }

    [Fact]
    public void Search_also_looks_at_the_unit()
    {
        var filter = new RateRuleFilter { Search = "aura" };

        Assert.True(filter.Matches(CurrentAllDays, Today));
        Assert.False(filter.Matches(Rule(-3, 10, unit: "Loft Salina"), Today));
    }

    [Fact]
    public void Filters_combine_and_all_must_hold()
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
    public void The_resting_state_does_not_count_as_an_active_filter()
    {
        Assert.False(new RateRuleFilter().HasAnyFilter);
        Assert.True(new RateRuleFilter { Search = "x" }.HasAnyFilter);
        Assert.True(new RateRuleFilter { Scope = RuleListScope.Expired }.HasAnyFilter);
        Assert.True(new RateRuleFilter { Days = RuleDaysFilter.WholeWeek }.HasAnyFilter);
        Assert.True(new RateRuleFilter { UnitName = "Suite Aura" }.HasAnyFilter);
    }
}
