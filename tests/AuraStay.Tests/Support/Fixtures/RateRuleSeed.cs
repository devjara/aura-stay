using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>Las reglas de tarifa que se siembran en la base de pruebas: una jerarquía completa, con traslapes.</summary>
public static class RateRuleSeed
{
    public static IReadOnlyList<RateRule> Rules(IReadOnlyList<Unit> units, DateOnly today)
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
