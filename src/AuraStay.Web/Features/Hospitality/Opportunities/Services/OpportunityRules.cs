using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Automation;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.Opportunities.Services;

/// <summary>Lo que hace falta para proponer precios.</summary>
public sealed record OpportunityInput(DateOnly Today, IReadOnlyList<UnitLimits> Units, IReadOnlyList<RateRule> Rules,
    ILookup<Guid, (DateOnly From, DateOnly To)> Busy, IReadOnlyList<StrongDate> Dates, decimal? MarketPrice, IReadOnlyList<DecidedIdea> Decided);

/// <summary>De dónde sale cada idea de precio. Solo propone noches libres y dentro de los límites del dueño.</summary>
public static class OpportunityRules
{
    /// <summary>Hasta dónde se miran las ferias y los festivos.</summary>
    public const int HorizonDays = 120;

    /// <summary>Hasta dónde se compara con la zona.</summary>
    public const int MarketDays = 30;

    /// <summary>Hasta dónde se rebajan noches vacías.</summary>
    public const int GapDays = 8;

    /// <summary>Con menos días que estos ya no se sube el precio.</summary>
    private const int LastMinuteDays = 2;

    public static IReadOnlyList<PriceIdea> Build(OpportunityInput input)
    {
        var ideas = new List<PriceIdea>();

        foreach (var unit in input.Units)
        {
            var taken = input.Busy[unit.Id].ToList();
            Raise(input, unit, taken, ideas);
            Market(input, unit, taken, ideas);
            FillGaps(input, unit, taken, ideas);
        }

        return [.. ideas.OrderBy(i => i.Key.From).ThenBy(i => i.UnitName, StringComparer.CurrentCulture)];
    }

    /// <summary>El paso con que se mueve un precio, según su tamaño.</summary>
    public static decimal StepFor(decimal price) => price >= 1000m ? 50m : price >= 200m ? 10m : 1m;

    /// <summary>El precio de en medio; hacen falta al menos <see cref="MarketView.Needed"/>.</summary>
    public static decimal? Typical(IReadOnlyCollection<decimal> prices)
    {
        if (prices.Count < MarketView.Needed)
            return null;

        var sorted = prices.Order().ToArray();
        var middle = sorted.Length / 2;
        return sorted.Length % 2 == 1 ? sorted[middle] : (sorted[middle - 1] + sorted[middle]) / 2m;
    }

    /// <summary>Qué parte de las unidades está ocupada en un tramo, de 0 a 100.</summary>
    public static int Occupancy(OpportunityInput input, DateOnly from, DateOnly to) => input.Units.Count == 0
        ? 0
        : 100 * input.Units.Count(u => input.Busy[u.Id].Any(b => b.From < to && b.To > from)) / input.Units.Count;

    /// <summary>El viernes del próximo fin de semana que todavía se puede vender con calma.</summary>
    public static DateOnly NextWeekend(DateOnly today)
    {
        var day = today.AddDays(LastMinuteDays + 1);
        return day.AddDays(((int)DayOfWeek.Friday - (int)day.DayOfWeek + 7) % 7);
    }

    private static void Raise(OpportunityInput input, UnitLimits unit, List<(DateOnly From, DateOnly To)> taken, List<PriceIdea> ideas)
    {
        if (unit.MaxPrice is not { } max)
            return;

        foreach (var date in Strong(input).OrderByDescending(d => d.Demand).ThenBy(d => d.From))
        {
            var target = Math.Min(Rounded(unit.BasePrice * (date.Demand == DemandLevel.High ? 1.25m : 1.10m)), max);

            foreach (var (from, to) in AutomationReader.Gaps(date.From, date.To, taken).ToList())
                Add(input, unit, taken, ideas, PriceIdeaKind.Fair, from, to, target, date.Name, $"{date.Name}, {date.DemandLabel}.");
        }
    }

    private static void Market(OpportunityInput input, UnitLimits unit, List<(DateOnly From, DateOnly To)> taken, List<PriceIdea> ideas)
    {
        if (unit.MaxPrice is not { } max || input.MarketPrice is not { } typical)
            return;

        var target = Math.Min(Rounded(typical), max);

        for (var friday = NextWeekend(input.Today); friday < input.Today.AddDays(MarketDays); friday = friday.AddDays(7))
        {
            var sunday = friday.AddDays(2);

            if (Occupancy(input, friday, sunday) < 50)
                continue;

            foreach (var (from, to) in AutomationReader.Gaps(friday, sunday, taken).ToList())
            {
                var current = Current(input, unit, from, to) / (to.DayNumber - from.DayNumber);

                if (target >= current * 1.05m)
                    Add(input, unit, taken, ideas, PriceIdeaKind.Market, from, to, target, "Precio del mercado",
                        $"Las de la zona cobran {Money.Format(typical)} y tú {Money.Format(current)}.");
            }
        }
    }

    private static void FillGaps(OpportunityInput input, UnitLimits unit, List<(DateOnly From, DateOnly To)> taken, List<PriceIdea> ideas)
    {
        if (unit.MinPrice is not { } min)
            return;

        var closed = taken.Concat(Strong(input).Select(d => (d.From, d.To)));

        foreach (var (from, to) in AutomationReader.Gaps(input.Today, input.Today.AddDays(GapDays), closed).ToList())
        {
            var nights = to.DayNumber - from.DayNumber;
            var days = from.DayNumber - input.Today.DayNumber;
            var cut = days <= LastMinuteDays && nights <= 3 ? 0.80m : 0.90m;

            Add(input, unit, taken, ideas, PriceIdeaKind.Gap, from, to, Math.Max(Rounded(unit.BasePrice * cut), min), "Oferta de noche vacía",
                days switch
                {
                    0 => "Empieza hoy y sigue libre.",
                    1 => "Es mañana y sigue libre.",
                    2 => "Es pasado mañana y sigue libre.",
                    _ => $"{(nights == 1 ? "1 noche" : $"{nights} noches")} sin vender y faltan {days} días."
                });
        }
    }

    /// <summary>Añade la idea si mejora el precio de hoy y el dueño no decidió ya sobre esas noches.</summary>
    private static void Add(OpportunityInput input, UnitLimits unit, List<(DateOnly From, DateOnly To)> taken, List<PriceIdea> ideas,
        PriceIdeaKind kind, DateOnly from, DateOnly to, decimal target, string title, string why)
    {
        if (input.Decided.Any(d => d.Key.UnitId == unit.Id && d.Key.From < to && d.Key.To > from && (d.IsApproved || (d.Key.Kind == PriceIdeaKind.Gap) == (kind == PriceIdeaKind.Gap))))
            return;

        var current = Current(input, unit, from, to);
        var perNight = current / (to.DayNumber - from.DayNumber);
        var lowers = kind == PriceIdeaKind.Gap;

        if (target <= 0m || (lowers ? target >= perNight : target <= perNight))
            return;

        var floor = lowers ? unit.MinPrice!.Value : Math.Min(unit.MinPrice ?? perNight, target);
        var ceiling = lowers ? perNight : unit.MaxPrice!.Value;

        ideas.Add(new PriceIdea(new IdeaKey(unit.Id, kind, from, to), unit.Name, title, why, current, target, floor, ceiling, StepFor(unit.BasePrice)));
        taken.Add((from, to));
    }

    private static IEnumerable<StrongDate> Strong(OpportunityInput input) =>
        input.Dates.Where(d => d.From > input.Today.AddDays(LastMinuteDays) && d.From <= input.Today.AddDays(HorizonDays));

    private static decimal Current(OpportunityInput input, UnitLimits unit, DateOnly from, DateOnly to) =>
        BookingQuoteEngine.NightsFor(input.Rules, unit.Name, unit.BasePrice, from, to).Sum(n => n.Rate);

    private static decimal Rounded(decimal price)
    {
        var step = StepFor(price);
        return Math.Round(price / step, MidpointRounding.AwayFromZero) * step;
    }
}
