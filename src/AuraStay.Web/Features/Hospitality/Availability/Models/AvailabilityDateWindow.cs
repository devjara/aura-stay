namespace AuraStay.Web.Features.Hospitality.Availability.Models;

/// <summary>Ventana operativa: doce meses atrás y adelante, incluyendo meses completos.</summary>
public readonly record struct AvailabilityDateWindow(DateOnly Min, DateOnly Max)
{
    public static AvailabilityDateWindow Around(DateOnly today)
    {
        var month = new DateOnly(today.Year, today.Month, 1);
        return new(month.AddMonths(-12), month.AddMonths(13).AddDays(-1));
    }

    public bool Contains(DateOnly day) => day >= Min && day <= Max;

    public bool Contains(AvailabilityFilter filter) =>
        filter.Days is > 0 and <= 31 && Contains(filter.Anchor)
        && filter.Days - 1 <= Max.DayNumber - filter.Anchor.DayNumber;
}
