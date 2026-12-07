namespace AuraStay.Web.Features.Hospitality.RateRules.Models;

/// <summary>
/// Qué subconjunto de reglas pide la barra de estado.
/// </summary>
public enum RuleListScope
{
    /// <summary>Encendidas, vigentes o no.</summary>
    Active = 0,

    /// <summary>Encendidas y cobrando esta noche: vigencia y día de la semana.</summary>
    CurrentToday = 1,

    /// <summary>Encendidas cuya vigencia todavía no empieza.</summary>
    Upcoming = 2,

    /// <summary>Apagadas, con independencia de sus fechas.</summary>
    Inactive = 3,

    /// <summary>Con la vigencia ya pasada.</summary>
    Expired = 4
}

/// <summary>
/// Filtro por días de la semana.
/// </summary>
public enum RuleDaysFilter
{
    Any = 0,
    WholeWeek = 1,
    FridayToSunday = 2,
    MondayToThursday = 3
}

/// <summary>
/// Filtros de la lista de reglas de tarifa.
/// </summary>
public sealed record RateRuleFilter
{
    /// <summary>Texto libre sobre el nombre de la regla.</summary>
    public string? Search { get; init; }

    public RuleListScope Scope { get; init; } = RuleListScope.Active;

    public RuleDaysFilter Days { get; init; } = RuleDaysFilter.Any;

    public string? UnitName { get; init; }

    public bool HasAnyFilter =>
        !string.IsNullOrWhiteSpace(Search)
        || Scope != RuleListScope.Active
        || Days != RuleDaysFilter.Any
        || UnitName is not null;

    public bool Matches(RateRule rule, DateOnly today)
    {
        var phase = rule.Phase(today);

        var scopeOk = Scope switch
        {
            RuleListScope.Active => rule.IsActive,
            RuleListScope.CurrentToday => rule.AppliesOn(today),
            RuleListScope.Upcoming => rule.IsActive && phase is RulePhase.Upcoming,
            RuleListScope.Inactive => !rule.IsActive,
            RuleListScope.Expired => phase is RulePhase.Expired,
            _ => true
        };

        if (!scopeOk)
            return false;

        var daysOk = Days switch
        {
            RuleDaysFilter.WholeWeek => rule.Days == RuleDays.All,

            RuleDaysFilter.FridayToSunday =>
                rule.Days != RuleDays.None
                && (rule.Days & ~RuleDays.FridayToSunday) == RuleDays.None,

            RuleDaysFilter.MondayToThursday =>
                rule.Days != RuleDays.None
                && (rule.Days & ~RuleDays.MondayToThursday) == RuleDays.None,

            _ => true
        };

        if (!daysOk)
            return false;

        if (UnitName is { } unit && !string.Equals(rule.UnitName, unit, StringComparison.Ordinal))
            return false;

        if (string.IsNullOrWhiteSpace(Search))
            return true;

        var needle = Search.Trim();

        return rule.Name.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || rule.UnitName.Contains(needle, StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>Etiquetas de los desplegables.</summary>
public static class RateRuleFilterDisplay
{
    public static string Label(this RuleListScope scope) => scope switch
    {
        RuleListScope.Active => "Activas",
        RuleListScope.CurrentToday => "Vigentes hoy",
        RuleListScope.Upcoming => "Próximas",
        RuleListScope.Inactive => "Inactivas",
        RuleListScope.Expired => "Expiradas",
        _ => scope.ToString()
    };

    public static string Label(this RuleDaysFilter days) => days switch
    {
        RuleDaysFilter.Any => "Todos los días",
        RuleDaysFilter.WholeWeek => "Toda la semana",
        RuleDaysFilter.FridayToSunday => "Fines de semana (Vie–Dom)",
        RuleDaysFilter.MondayToThursday => "Entre semana (Lun–Jue)",
        _ => days.ToString()
    };
}
