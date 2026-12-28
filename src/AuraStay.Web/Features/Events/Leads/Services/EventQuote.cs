using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;
using AuraStay.Web.Features.Hospitality.RateRules.Services;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Events.Leads.Services;

/// <summary>El hospedaje de un grupo, con las mismas tarifas por noche que una reserva.</summary>
public static class EventQuote
{
    /// <summary>Lo que cuestan todas las noches en una unidad.</summary>
    public static decimal Stay(IReadOnlyList<RateRule> rules, string unitName, decimal basePrice, DateOnly from, int nights) =>
        BookingQuoteEngine.NightsFor(rules, unitName, basePrice, from, from.AddDays(nights)).Sum(n => n.Rate);

    /// <summary>Las reglas de tarifa que tocan esas noches.</summary>
    public static async Task<IReadOnlyList<RateRule>> RulesAsync(AppDbContext db, Guid propertyId, DateOnly from, int nights,
        CancellationToken ct)
    {
        var until = from.AddDays(nights);
        var rows = await (
            from r in db.RateRules.IgnoreQueryFilters().AsNoTracking()
            join u in db.Units.AsNoTracking() on r.UnitId equals u.Id
            where r.PropertyId == propertyId && !u.IsDeleted && r.IsActive && r.StartDate < until && r.ThroughDate >= @from
            select new { Rule = r, u.Name }).ToListAsync(ct);

        return [.. rows.Select(x => RateRuleService.ToModel(x.Rule, x.Name, null))];
    }
}
