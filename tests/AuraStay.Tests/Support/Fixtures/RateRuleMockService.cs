using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

using AuraStay.Web.Features.Hospitality.RateRules.Services;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>
/// Generador de la semilla de reglas de tarifa, y su almacén en memoria.
/// </summary>
public sealed class RateRuleMockService
{
    private readonly BookingMockService _bookings;
    private readonly List<RateRule> _rules;

    public RateRuleMockService(BookingMockService bookings)
    {
        _bookings = bookings;
        _rules = BuildRules(bookings.Units, bookings.Today);
    }

    public DateOnly Today => _bookings.Today;

    public IReadOnlyList<Unit> Units => _bookings.Units;

    public IReadOnlyList<RateRule> Rules => _rules;


    /// <summary>Qué regla fija el precio de una noche. <c>null</c> = tarifa base.</summary>
    public RateRule? Resolve(string unitName, DateOnly night) =>
        RateRuleResolution.Resolve(_rules, unitName, night);

    /// <summary>Tarifa que se cobraría esa noche: la de la regla que gana, o la base.</summary>
    public decimal RateFor(string unitName, DateOnly night) =>
        RateRuleResolution.RateFor(_rules, Units, unitName, night);

    /// <summary>Reglas activas que comparten noches con el borrador, con el veredicto.</summary>
    public Task<IReadOnlyList<RuleOverlap>> FindOverlapsAsync(
        string unitName,
        DateOnly from,
        DateOnly through,
        RuleDays days,
        int priority,
        Guid? excludeId = null,
        DateOnly? createdOn = null,
        CancellationToken ct = default) =>
        Task.FromResult(RateRuleResolution.FindOverlaps(
            _rules, unitName, from, through, days, priority, createdOn ?? Today, excludeId));

    /// <summary>Reglas que pasan el filtro, ordenadas como se leen.</summary>
    public Task<IReadOnlyList<RateRule>> QueryAsync(
        RateRuleFilter filter,
        CancellationToken ct = default) =>
        Task.FromResult(RateRuleResolution.Filter(_rules, filter, Today));

    public RateRule? FindRule(Guid id) => _rules.FirstOrDefault(r => r.Id == id);

    public RateRuleKpis CalculateKpis() => RateRuleResolution.Kpis(_rules, Units, Today);

    /// <summary>
    /// Crea la misma regla en una o varias unidades.
    /// </summary>
    public Task<IReadOnlyList<RateRule>> CreateManyAsync(
        IReadOnlyList<string> unitNames,
        string name,
        DateOnly from,
        DateOnly through,
        RuleDays days,
        decimal ratePerNight,
        int minNights,
        int priority,
        bool isActive,
        string createdBy,
        CancellationToken ct = default)
    {
        if (unitNames.Count == 0 || through < from || days == RuleDays.None || ratePerNight <= 0m || priority is < 1 or > 10)
            return Task.FromResult<IReadOnlyList<RateRule>>([]);

        var created = unitNames
            .Select(unitName => new RateRule
            {
                Id = Guid.NewGuid(),
                Name = name,
                UnitName = unitName,
                From = from,
                Through = through,
                Days = days,
                RatePerNight = ratePerNight,
                MinNights = Math.Max(1, minNights),
                Priority = priority,
                IsActive = isActive,
                CreatedOn = Today,
                CreatedBy = createdBy
            })
            .ToList();

        _rules.AddRange(created);

        return Task.FromResult<IReadOnlyList<RateRule>>(created);
    }

    /// <summary>
    /// Guarda cambios en una regla. La unidad no se cambia.
    /// </summary>
    public Task<RateRule?> UpdateAsync(
        Guid id,
        string name,
        DateOnly from,
        DateOnly through,
        RuleDays days,
        decimal ratePerNight,
        int minNights,
        int priority,
        bool isActive,
        CancellationToken ct = default)
    {
        if (through < from || days == RuleDays.None || ratePerNight <= 0m || priority is < 1 or > 10)
            return Task.FromResult<RateRule?>(null);

        var index = _rules.FindIndex(r => r.Id == id);
        if (index < 0)
            return Task.FromResult<RateRule?>(null);

        var updated = _rules[index] with
        {
            Name = name,
            From = from,
            Through = through,
            Days = days,
            RatePerNight = ratePerNight,
            MinNights = Math.Max(1, minNights),
            Priority = priority,
            IsActive = isActive
        };

        _rules[index] = updated;

        return Task.FromResult<RateRule?>(updated);
    }

    /// <summary>Prende o apaga una regla desde la propia fila.</summary>
    public Task<RateRule?> SetActiveAsync(Guid id, bool isActive, CancellationToken ct = default)
    {
        var index = _rules.FindIndex(r => r.Id == id);
        if (index < 0)
            return Task.FromResult<RateRule?>(null);

        var updated = _rules[index] with { IsActive = isActive };
        _rules[index] = updated;

        return Task.FromResult<RateRule?>(updated);
    }

    public Task<bool> DeleteAsync(Guid id, CancellationToken ct = default)
    {
        var index = _rules.FindIndex(r => r.Id == id);
        if (index < 0)
            return Task.FromResult(false);

        _rules.RemoveAt(index);
        return Task.FromResult(true);
    }

    /// <summary>
    /// Reglas de prueba: una jerarquía completa para que la pantalla tenga algo
    /// que explicar.
    /// </summary>
    private static List<RateRule> BuildRules(IReadOnlyList<Unit> units, DateOnly today)
    {
        if (units.Count == 0)
            return [];

        var rules = new List<RateRule>();

        void Add(
            string name,
            Unit unit,
            DateOnly from,
            DateOnly through,
            RuleDays days,
            decimal multiplier,
            int minNights,
            int priority,
            bool isActive,
            int daysCreatedAgo,
            string createdBy)
        {
            rules.Add(new RateRule
            {
                Id = Guid.NewGuid(),
                Name = name,
                UnitName = unit.Name,
                From = from,
                Through = through,
                Days = days,

                RatePerNight = Math.Round(unit.BaseRate * multiplier / 10m) * 10m,

                MinNights = minNights,
                Priority = priority,
                IsActive = isActive,
                CreatedOn = today.AddDays(-daysCreatedAgo),
                CreatedBy = createdBy
            });
        }

        var christmasFrom = new DateOnly(today.Year, 12, 18);
        var christmasThrough = new DateOnly(today.Year + 1, 1, 5);

        if (christmasThrough < today)
        {
            christmasFrom = christmasFrom.AddYears(1);
            christmasThrough = christmasThrough.AddYears(1);
        }

        foreach (var unit in units.Take(4))
        {
            Add("Temporada Alta Invierno", unit,
                christmasFrom, christmasThrough, RuleDays.All,
                multiplier: 1.45m, minNights: 3, priority: 10,
                isActive: true, daysCreatedAgo: 40, createdBy: "Daniel Ortega");
        }

        foreach (var unit in units.Take(5))
        {
            Add("Fin de Semana", unit,
                new DateOnly(today.Year, 1, 1), new DateOnly(today.Year + 1, 12, 31),
                RuleDays.FridayToSunday,
                multiplier: 1.20m, minNights: 2, priority: 5,
                isActive: true, daysCreatedAgo: 120, createdBy: "Daniel Ortega");
        }

        foreach (var unit in units.Skip(2).Take(3))
        {
            Add("Entre Semana Baja", unit,
                today.AddDays(-10), today.AddDays(120), RuleDays.MondayToThursday,
                multiplier: 0.90m, minNights: 1, priority: 1,
                isActive: true, daysCreatedAgo: 15, createdBy: "Lucía Herrera");
        }

        Add("Puente de Noviembre", units[0],
            today.AddDays(9), today.AddDays(12), RuleDays.All,
            multiplier: 1.30m, minNights: 2, priority: 10,
            isActive: true, daysCreatedAgo: 5, createdBy: "Daniel Ortega");

        var easterFrom = new DateOnly(today.Year, 3, 28);
        var easterThrough = new DateOnly(today.Year, 4, 6);

        if (easterThrough >= today)
        {
            easterFrom = easterFrom.AddYears(-1);
            easterThrough = easterThrough.AddYears(-1);
        }

        Add("Semana Santa", units[1],
            easterFrom, easterThrough, RuleDays.All,
            multiplier: 1.50m, minNights: 4, priority: 10,
            isActive: true, daysCreatedAgo: 240, createdBy: "Daniel Ortega");

        Add("Congreso Médico (borrador)", units[3],
            today.AddDays(45), today.AddDays(49), RuleDays.All,
            multiplier: 1.35m, minNights: 1, priority: 5,
            isActive: false, daysCreatedAgo: 2, createdBy: "Lucía Herrera");


        return rules;
    }
}
