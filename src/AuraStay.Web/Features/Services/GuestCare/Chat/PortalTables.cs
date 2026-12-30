using System.Globalization;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>Una mesa de la estancia, como la ve el huésped.</summary>
public sealed record PortalTable(Guid Id, Guid VenueId, string VenueName, DateOnly Date, TimeOnly Time, int People, string? Notes, TableStatus Status)
{
    public string PeopleLabel => PortalTableRules.People(People);

    public string StatusLabel => Status switch
    {
        TableStatus.Pending => "Por confirmar",
        TableStatus.Seated => "En curso",
        _ => "Confirmada"
    };

    /// <summary>«Hoy a las 19:30» o «Viernes 1 de enero a las 14:00».</summary>
    public string When(DateOnly today) => PortalTableRules.When(Date, Time, today);

    /// <summary>Todavía no llega su hora y nadie se ha sentado.</summary>
    public bool IsOpen(DateTime now) => Status is TableStatus.Pending or TableStatus.Confirmed && Date.ToDateTime(Time) > now;
}

/// <summary>Un día de la estancia para elegir.</summary>
public sealed record PortalDay(DateOnly Date, string Name, string Caption);

/// <summary>Una hora con lugar para el grupo.</summary>
public sealed record PortalTime(TimeOnly Time, int Remaining)
{
    public bool IsScarce => Remaining <= PortalTableRules.FewLeft;

    public string Note => !IsScarce ? "Libre" : Remaining == 1 ? "Queda 1" : $"Quedan {Remaining}";
}

/// <summary>Un servicio del día con las horas que tienen lugar.</summary>
public sealed record PortalMeal(string Name, IReadOnlyList<PortalTime> Times);

/// <summary>Lo que el huésped pide. El id lo pone el portal, para que repetir el envío no reserve dos veces.</summary>
public sealed record PortalTableRequest(Guid Id, Guid VenueId, DateOnly Date, TimeOnly Time, int People, string? Notes);

/// <summary>Las reglas de reservar mesa desde el portal, sin base.</summary>
public static class PortalTableRules
{
    public const int MaxPeople = 8;
    public const int FewLeft = 5;
    public const int MaxNotes = 300;

    private static readonly TimeSpan Step = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan BetweenTables = TimeSpan.FromHours(2);
    private static readonly CultureInfo Spanish = CultureInfo.GetCultureInfo("es-MX");

    public static string People(int people) => people == 1 ? "1 persona" : $"{people} personas";

    public static string When(DateOnly date, TimeOnly time, DateOnly today) => $"{DayName(date, today, isLong: true)} a las {time:HH\\:mm}";

    /// <summary>El restaurante tiene horarios en los que sentar gente.</summary>
    public static bool TakesTables(Venue venue) => venue.MaxCapacityPerSlot > 0 && venue.Schedules.Any(s => s.Days.Count > 0 && SlotPlan.Of(s).Any());

    /// <summary>Los días que le quedan de estancia, con el de salida.</summary>
    public static IReadOnlyList<PortalDay> Days(DateOnly arrival, DateOnly departure, DateOnly today)
    {
        var first = arrival > today ? arrival : today;
        return
        [
            .. Enumerable.Range(0, Math.Max(0, departure.DayNumber - first.DayNumber + 1))
                .Select(first.AddDays)
                .Select(d => new PortalDay(d, DayName(d, today, isLong: false), d.ToString("d MMM", Spanish).Replace(".", "")))
        ];
    }

    /// <summary>Las horas con lugar para el grupo. Lo lleno, lo pasado y los servicios sin ninguna no salen.</summary>
    public static IReadOnlyList<PortalMeal> Meals(Venue venue, DateOnly date, IReadOnlyList<SlotCapacity> slots, int people, DateTime now, TimeOnly? current = null)
    {
        var hours = slots.Select(s => s.Slot).ToList();

        return
        [
            .. SlotPlan.WindowsFor(venue, date)
                .Select(w => new PortalMeal(w.Service.Name,
                [
                    .. Arrivals(w).Concat(current is { } mine && w.Contains(mine) ? [mine] : [])
                        .Distinct()
                        .Order()
                        .Where(t => date.ToDateTime(t) > now)
                        .Select(t => new PortalTime(t, SlotPlan.SlotOf(hours, t) is { } seating ? slots.First(s => s.Slot == seating).Remaining : 0))
                        .Where(t => t.Remaining >= people)
                ]))
                .Where(m => m.Times.Count > 0)
        ];
    }

    /// <summary>Dos mesas tan seguidas que serían para la misma comida.</summary>
    public static bool Clash(TimeOnly one, TimeOnly other) => (one.ToTimeSpan() - other.ToTimeSpan()).Duration() < BetweenTables;

    private static IEnumerable<TimeOnly> Arrivals(ArrivalWindow window)
    {
        for (var at = window.First.ToTimeSpan(); at <= window.Last.ToTimeSpan(); at += Step)
            yield return TimeOnly.FromTimeSpan(at);
    }

    private static string DayName(DateOnly date, DateOnly today, bool isLong) => (date.DayNumber - today.DayNumber) switch
    {
        0 => "Hoy",
        1 => "Mañana",
        _ => date.ToString(isLong ? "dddd d 'de' MMMM" : "dddd", Spanish) is var name ? char.ToUpper(name[0], Spanish) + name[1..] : ""
    };
}
