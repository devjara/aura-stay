using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Zone.Models;

namespace AuraStay.Web.Features.Hospitality.Zone.Services;

/// <summary>Qué conviene hacer esta semana, con lo que ya sabe el sistema.</summary>
public static class WeekRules
{
    /// <summary>Con menos diferencia que esta, el precio va parejo con la zona.</summary>
    private const decimal SameShare = 0.05m;

    /// <summary>Desde qué ocupación un fin de semana se está vendiendo bien.</summary>
    private const int SellingWell = 50;

    /// <summary>Hasta tres, una de cada tipo. Lo que no tiene datos no sale.</summary>
    public static IReadOnlyList<WeekTip> Tips(PlanBoard plan, MarketView market) =>
        [.. new[] { SeasonTip(plan), PriceTip(market), OpeningTip(plan) }.OfType<WeekTip>()];

    private static WeekTip? SeasonTip(PlanBoard plan)
    {
        if (plan.Seasons.Where(s => s.FreeUnits > 0 && s.Next is not null).MinBy(s => (s.Next!.On, s.From)) is not { Next: { } next } season)
            return null;

        var days = season.From.DayNumber - plan.Today.DayNumber;
        return new(WeekTipKind.Season, "Viene algo fuerte", $"{season.Name}: {(days == 1 ? "empieza mañana" : $"faltan {days} días")}",
            $"Del {OpportunityText.Span(season.From, season.To)}. {(season.FreeUnits == 1 ? "Te queda 1 unidad libre" : $"Te quedan {season.FreeUnits} unidades libres")} de {plan.Units}.",
            next.On == plan.Today ? $"Publica hoy: {next.Title.ToLower(ZoneText.Culture)}." : $"Tu próxima publicación es el {next.On.ToString("d 'de' MMMM", ZoneText.Culture)}.",
            "Ver el plan y el texto", $"/hospitality/opportunities/upcoming?from={season.From:yyyy-MM-dd}");
    }

    private static WeekTip? PriceTip(MarketView market)
    {
        if (market is not { Own: { } own and > 0m, Typical: { } typical and > 0m })
            return null;

        var gap = own - typical;
        var selling = market.Occupancy >= SellingWell;
        var (title, advice) = Math.Abs(gap) < typical * SameShare
            ? ("Cobras parecido a tu zona", selling ? "Vas bien. Mantén el precio." : "Destaca lo que incluyes para que te elijan.")
            : gap > 0m
                ? ($"Cobras {Money.Format(gap)} más que lo típico de tu zona", selling ? "Se está vendiendo. Puedes mantenerlo." : "Baja un poco esas noches o explica qué incluyes.")
                : ($"Cobras {Money.Format(-gap)} menos que lo típico de tu zona", selling ? "Se está vendiendo. Tienes margen para subir." : "Ya eres de los más baratos. Publica que hay lugar.");

        return new(WeekTipKind.Price, "Tu precio", title,
            $"Tú {Money.Format(own)}, la zona {Money.Format(typical)}, del {OpportunityText.Span(market.From, market.To)}. Llevas {market.Occupancy} % ocupado.",
            advice, "Revisar el precio", "/hospitality/opportunities");
    }

    private static WeekTip? OpeningTip(PlanBoard plan)
    {
        var quiet = plan.Openings.Where(o => o.FreeUnits * 2 >= plan.Units && o.FreeUnits > 0 && !plan.Seasons.Any(s => s.From < o.To && s.To > o.From))
            .OrderByDescending(o => o.FreeUnits).ThenBy(o => o.From).FirstOrDefault();

        return quiet is null ? null : new(WeekTipKind.OpenNights, "Noches flojas",
            $"Del {OpportunityText.Span(quiet.From, quiet.To)} tienes {quiet.FreeUnits} de {plan.Units} {(plan.Units == 1 ? "unidad libre" : "unidades libres")}",
            "Son las dos noches con más lugar de las próximas dos semanas.",
            "Ofrece un detalle por venir esos días: un desayuno o un cupón.", "Crear un cupón", "/hospitality/promo-codes");
    }
}
