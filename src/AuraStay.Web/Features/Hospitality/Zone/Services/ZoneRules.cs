using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Zone.Models;

namespace AuraStay.Web.Features.Hospitality.Zone.Services;

/// <summary>Las cuentas de la pantalla, sin base de datos.</summary>
public static class ZoneRules
{
    /// <summary>El periodo equivalente, del mismo largo. <c>null</c> si no se compara.</summary>
    public static ZoneRange? Compared(ZoneRange range, ZoneComparison comparison) => comparison switch
    {
        ZoneComparison.Previous => new(range.From.AddDays(-range.Days), range.From),
        ZoneComparison.LastYear => new(range.From.AddYears(-1), range.From.AddYears(-1).AddDays(range.Days)),
        _ => null
    };

    /// <summary>Unidades ocupadas cada noche. Dos estancias encimadas en una unidad cuentan una vez.</summary>
    public static int[] SoldByNight(ZoneRange range, IEnumerable<ZoneStay> stays)
    {
        var taken = new HashSet<(Guid, int)>();
        var sold = new int[range.Days];

        foreach (var stay in stays)
            for (var night = Math.Max(0, stay.From.DayNumber - range.From.DayNumber); night < Math.Min(range.Days, stay.To.DayNumber - range.From.DayNumber); night++)
                if (taken.Add((stay.UnitId, night)))
                    sold[night]++;

        return sold;
    }

    /// <summary>Cada noche del periodo junto a la equivalente.</summary>
    public static IReadOnlyList<ZoneNight> Nights(ZoneRange range, int units, int[] sold, int[]? before) =>
        [.. sold.Select((count, i) => new ZoneNight(range.From.AddDays(i), Percent(count, units), before is null ? null : Percent(before[i], units)))];

    /// <summary>Las fechas fuertes que caen en el periodo, de la más reciente a la más antigua.</summary>
    public static IReadOnlyList<ZonePeak> Peaks(ZoneRange range, IEnumerable<StrongDate> dates, int[] sold, int units)
    {
        var usual = new ZoneOccupancy(sold.Sum(), units * range.Days).Percent;
        var peaks = new List<ZonePeak>();

        foreach (var date in dates.OrderByDescending(d => d.From))
        {
            var from = date.From > range.From ? date.From : range.From;
            var to = date.To < range.To ? date.To : range.To;

            if (from >= to)
                continue;

            var nights = to.DayNumber - from.DayNumber;
            var percent = new ZoneOccupancy(sold.AsSpan(from.DayNumber - range.From.DayNumber, nights).ToArray().Sum(), units * nights).Percent;
            peaks.Add(new ZonePeak(date.Name, from, to, percent, percent - usual));
        }

        return peaks;
    }

    private static int Percent(int sold, int units) => new ZoneOccupancy(sold, units).Percent;
}
