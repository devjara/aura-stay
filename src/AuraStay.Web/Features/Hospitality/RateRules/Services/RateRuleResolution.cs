using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.RateRules.Services;

/// <summary>
/// Las reglas del negocio de las reglas de tarifa: resolver quién cobra,
/// decidir traslapes, ordenar la lista y medir los KPIs.
/// </summary>
public static class RateRuleResolution
{
    /// <summary>
    /// Qué regla fija el precio de una noche en una unidad. <c>null</c> =
    /// tarifa base.
    /// </summary>
    public static RateRule? Resolve(
        IEnumerable<RateRule> rules,
        string unitName,
        DateOnly night) => rules
        .Where(r => r.UnitName == unitName && r.AppliesOn(night))
        .OrderByDescending(r => r.Priority)
        .ThenByDescending(r => r.CreatedOn)
        .FirstOrDefault();

    /// <summary>
    /// Tarifa que se cobraría esa noche: la de la regla que gana, o la base.
    /// </summary>
    public static decimal RateFor(
        IEnumerable<RateRule> rules,
        IReadOnlyList<Unit> units,
        string unitName,
        DateOnly night) =>
        Resolve(rules, unitName, night)?.RatePerNight ?? units.BaseRateOf(unitName);

    /// <summary>
    /// Reglas activas que comparten noches con el borrador, con el veredicto.
    /// </summary>
    public static IReadOnlyList<RuleOverlap> FindOverlaps(
        IEnumerable<RateRule> rules,
        string unitName,
        DateOnly from,
        DateOnly through,
        RuleDays days,
        int priority,
        DateOnly createdOn,
        Guid? excludeId = null)
    {
        if (through < from || days == RuleDays.None)
            return [];

        var draft = new RateRule
        {
            Id = excludeId ?? Guid.Empty,
            Name = "",
            UnitName = unitName,
            From = from,
            Through = through,
            Days = days,
            RatePerNight = 0m,
            Priority = priority,
            CreatedOn = createdOn
        };

        return
        [
            .. rules
                .Where(r => r.IsActive && r.Id != excludeId && draft.Overlaps(r))
                .Select(r => new RuleOverlap(r, Verdict(draft, r), SharedNights(draft, r)))
                .OrderByDescending(o => o.Other.Priority)
        ];
    }

    /// <summary>
    /// Mismo criterio que <see cref="Resolve"/>, por escrito una sola vez.
    /// </summary>
    public static OverlapVerdict Verdict(RateRule draft, RateRule other)
    {
        if (draft.Priority != other.Priority)
            return draft.Priority > other.Priority ? OverlapVerdict.ThisWins : OverlapVerdict.OtherWins;

        return draft.CreatedOn >= other.CreatedOn
            ? OverlapVerdict.ThisWins
            : OverlapVerdict.OtherWins;
    }

    /// <summary>Noches que las dos reglas se disputan de verdad.</summary>
    public static int SharedNights(RateRule a, RateRule b)
    {
        var start = a.From > b.From ? a.From : b.From;
        var end = a.Through < b.Through ? a.Through : b.Through;

        var shared = a.Days & b.Days;
        var nights = 0;

        for (var day = start; day <= end; day = day.AddDays(1))
        {
            if (shared.Includes(day.DayOfWeek))
                nights++;
        }

        return nights;
    }

    /// <summary>
    /// Reglas que pasan el filtro, ordenadas como se leen.
    /// </summary>
    public static IReadOnlyList<RateRule> Filter(
        IEnumerable<RateRule> rules,
        RateRuleFilter filter,
        DateOnly today) =>
    [
        .. rules
            .Where(r => filter.Matches(r, today))
            .OrderBy(r => PhaseRank(r.Phase(today)))
            .ThenByDescending(r => r.Priority)
            .ThenBy(r => r.From)
            .ThenBy(r => r.UnitName, StringComparer.Ordinal)
    ];

    private static int PhaseRank(RulePhase phase) => phase switch
    {
        RulePhase.Current => 0,
        RulePhase.Upcoming => 1,
        _ => 2
    };

    /// <summary>
    /// Las cuatro cifras de la cabecera, siempre sobre el total.
    /// </summary>
    public static RateRuleKpis Kpis(
        IEnumerable<RateRule> rules,
        IReadOnlyList<Unit> units,
        DateOnly today)
    {
        var active = rules.Where(r => r.IsActive).ToList();

        var coveredUnits = active
            .Select(r => r.UnitName)
            .Distinct(StringComparer.Ordinal)
            .ToHashSet(StringComparer.Ordinal);

        return new RateRuleKpis(
            ActiveRules: active.Count,

            CurrentToday: active.Count(r => r.AppliesOn(today)),

            NextSeason: active
                .Where(r => r.From > today)
                .OrderBy(r => r.From)
                .ThenByDescending(r => r.Priority)
                .FirstOrDefault(),

            CoveredUnits: coveredUnits.Count,
            TotalUnits: units.Count,

            UncoveredUnits: units
                .Where(u => !coveredUnits.Contains(u.Name))
                .Select(u => u.Name)
                .ToList());
    }
}
