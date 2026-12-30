using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;

namespace AuraStay.Web.Features.Restaurant.TableService.Models;

/// <summary>Una mesa del día, con lo que cuenta para el cupo.</summary>
public sealed record SeatedParty(TimeOnly Time, int People, TableStatus Status);

/// <summary>Un grupo en la lista de espera, con la hora a la que llegó.</summary>
public sealed record WaitingParty(Guid Id, string Name, int People, DateTime SinceUtc);

/// <summary>
/// Los lugares de un restaurante en este momento y quién espera, para sentar a
/// quien llega. <c>Closed</c> dice por qué no se atiende ahora; <c>null</c> si está abierto.
/// </summary>
public sealed record SeatingRoom(string Venue, TimeOnly? Seating, int Max, int Seated, int Expected, TimeOnly? Opens = null, string? Closed = null)
{
    /// <summary>Quién espera mesa, por orden de llegada.</summary>
    public IReadOnlyList<WaitingParty> Queue { get; init; } = [];

    public int Free => Math.Max(0, Max - Seated - Expected);

    /// <summary>Hay un horario en curso y por tanto un cupo que respetar.</summary>
    public bool IsOpen => Seating is not null;

    /// <summary>Por qué no se puede sentar a quien llega ahora; <c>null</c> si se puede.</summary>
    public string? Refuse(int people) => RefuseWaiting(people)
        ?? (Queue.Count == 0 ? null : $"{(Queue.Count == 1 ? "Hay 1 grupo" : $"Hay {Queue.Count} grupos")} esperando antes.");

    /// <summary>Por qué no se puede sentar a un grupo que ya esperaba; <c>null</c> si se puede.</summary>
    public string? RefuseWaiting(int people) =>
        !IsOpen ? Closed ?? $"{Venue} ya no recibe mesas ahora."
        : people <= Free ? null
        : Free == 0 ? $"No hay lugares en el horario de las {Seating:HH\\:mm}."
        : $"{(Free == 1 ? "Queda 1 lugar" : $"Quedan {Free} lugares")} y son {people}.";

    /// <summary>Tiene sentido esperar: hoy todavía se reciben mesas y el grupo cabe en el restaurante.</summary>
    public bool CanWait(int people) => (IsOpen || Opens is not null) && people <= Max;

    /// <summary>Cuenta las mesas del horario en curso con la misma regla que las reservas de mesa.</summary>
    public static SeatingRoom At(Venue venue, DateTime now, IEnumerable<SeatedParty> day)
    {
        var time = TimeOnly.FromDateTime(now);
        var slots = SlotPlan.For(venue, DateOnly.FromDateTime(now)).Select(s => s.Slot).ToList();
        var closed = ClosedReason(venue, now);

        if (closed is not null || SlotPlan.SlotOf(slots, time) is not { } seating)
            return new(venue.Name, null, venue.MaxCapacityPerSlot, 0, 0, slots.Where(s => s > time).Cast<TimeOnly?>().FirstOrDefault(), closed);

        var current = day.Where(p => SlotPlan.SlotOf(slots, p.Time) == seating).ToList();

        return new(venue.Name, seating, venue.MaxCapacityPerSlot,
            current.Where(p => p.Status is TableStatus.Seated).Sum(p => p.People),
            current.Where(p => p.Status is TableStatus.Pending or TableStatus.Confirmed).Sum(p => p.People));
    }

    /// <summary>Por qué el restaurante no atiende en ese momento; <c>null</c> si está dentro de su horario.</summary>
    public static string? ClosedReason(Venue venue, DateTime now)
    {
        var time = TimeOnly.FromDateTime(now);
        var today = venue.Schedules.Where(s => s.IsValid && s.OpensOn(now.DayOfWeek)).OrderBy(s => s.OpenTime).ToList();

        return today.Count == 0 ? $"{venue.Name} no tiene horario hoy."
            : today.Any(s => s.OpenTime <= time && time < s.CloseTime) ? null
            : today.Find(s => s.OpenTime > time) is { } next ? $"{venue.Name} abre a las {next.OpenTime:HH\\:mm}."
            : $"{venue.Name} ya cerró por hoy.";
    }
}
