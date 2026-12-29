using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;

namespace AuraStay.Web.Features.Restaurant.TableService.Models;

/// <summary>Una mesa del día, con lo que cuenta para el cupo.</summary>
public sealed record SeatedParty(TimeOnly Time, int People, TableStatus Status);

/// <summary>Los lugares de un restaurante en este momento, para sentar a quien llega sin reserva.</summary>
public sealed record SeatingRoom(string Venue, TimeOnly? Seating, int Max, int Seated, int Expected, TimeOnly? Opens = null)
{
    public int Free => Math.Max(0, Max - Seated - Expected);

    /// <summary>Hay un horario en curso y por tanto un cupo que respetar.</summary>
    public bool IsOpen => Seating is not null;

    /// <summary>Por qué no cabe el grupo; <c>null</c> si se puede sentar.</summary>
    public string? Refuse(int people) =>
        !IsOpen || people <= Free ? null
        : Free == 0 ? $"No hay lugares en el horario de las {Seating:HH\\:mm}."
        : $"{(Free == 1 ? "Queda 1 lugar" : $"Quedan {Free} lugares")} y son {people}.";

    /// <summary>Cuenta las mesas del horario en curso con la misma regla que las reservas de mesa.</summary>
    public static SeatingRoom At(Venue venue, DateTime now, IEnumerable<SeatedParty> day)
    {
        var time = TimeOnly.FromDateTime(now);
        var slots = SlotPlan.For(venue, DateOnly.FromDateTime(now)).Select(s => s.Slot).ToList();

        if (SlotPlan.SlotOf(slots, time) is not { } seating)
            return new(venue.Name, null, venue.MaxCapacityPerSlot, 0, 0, slots.Where(s => s > time).Cast<TimeOnly?>().FirstOrDefault());

        var current = day.Where(p => SlotPlan.SlotOf(slots, p.Time) == seating).ToList();

        return new(venue.Name, seating, venue.MaxCapacityPerSlot,
            current.Where(p => p.Status is TableStatus.Seated).Sum(p => p.People),
            current.Where(p => p.Status is TableStatus.Pending or TableStatus.Confirmed).Sum(p => p.People));
    }
}
