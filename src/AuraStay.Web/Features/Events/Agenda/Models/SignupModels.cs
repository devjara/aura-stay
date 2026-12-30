using System.Globalization;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Events.Agenda.Models;

/// <summary>Una reserva que podría ir a una actividad, con lo que hace falta para saber si puede.</summary>
public sealed record SignupStay(
    Guid BookingId,
    string BookingCode,
    string Guest,
    string Unit,
    DateOnly CheckIn,
    DateOnly CheckOut,
    TimeOnly ArrivalTime,
    TimeOnly DepartureTime,
    int People,
    BookingStatus Status,
    bool HasDeposit)
{
    public string Label => $"{Unit} · {Guest} · {BookingCode}";
}

/// <summary>Cuándo es una actividad.</summary>
public sealed record ActivitySlot(DateOnly Date, TimeOnly Start, TimeOnly? End);

/// <summary>Una reserva apuntada. <paramref name="Problem"/> dice por qué ya no cumple, si dejó de hacerlo.</summary>
public sealed record SignupRow(SignupStay Stay, int People, int Busy, string? Problem)
{
    /// <summary>Las personas de la reserva que están libres a esa hora.</summary>
    public int MaxPeople => Math.Max(0, Stay.People - Busy);
}

/// <summary>Una reserva que se puede apuntar, o el motivo por el que no.</summary>
public sealed record SignupCandidate(SignupStay Stay, int Free, string? Problem);

/// <summary>Los participantes de una actividad y quién más podría ir.</summary>
public sealed record ActivityRoster(IReadOnlyList<SignupRow> Rows, IReadOnlyList<SignupCandidate> Candidates, int? Capacity, bool Started)
{
    public int Taken => Rows.Where(r => r.Stay.Status != BookingStatus.Cancelled).Sum(r => r.People);

    /// <summary>Los lugares que quedan, o <c>null</c> si es de acceso libre.</summary>
    public int? Left => Capacity is { } cap ? Math.Max(0, cap - Taken) : null;

    public IEnumerable<SignupCandidate> Ready => Candidates.Where(c => c.Problem is null);
}

/// <summary>
/// Quién puede apuntarse a una actividad: quien está hospedado o ya dio un anticipo, y solo mientras dura su estancia.
/// </summary>
public static class SignupRules
{
    /// <summary>Por qué una reserva no puede ir, o <c>null</c> si puede.</summary>
    public static string? Problem(SignupStay stay, ActivitySlot slot)
    {
        if (stay.Status == BookingStatus.Cancelled)
            return "La reserva está cancelada.";

        if (stay.Status == BookingStatus.CheckedOut)
            return "Ya hizo su salida.";

        if (stay.Status != BookingStatus.CheckedIn && !stay.HasDeposit)
            return "Falta su anticipo.";

        if (slot.Date < stay.CheckIn || slot.Date > stay.CheckOut)
            return $"Su estancia va del {stay.CheckIn:dd/MM} al {stay.CheckOut:dd/MM}.";

        if (slot.Date == stay.CheckIn && stay.Status != BookingStatus.CheckedIn && slot.Start < stay.ArrivalTime)
            return $"Ese día llega a las {stay.ArrivalTime.ToString("HH:mm", CultureInfo.InvariantCulture)}.";

        if (slot.Date == stay.CheckOut && (slot.End ?? slot.Start) > stay.DepartureTime)
            return $"Ese día sale a las {stay.DepartureTime.ToString("HH:mm", CultureInfo.InvariantCulture)}.";

        return null;
    }

    /// <summary>Si dos actividades del mismo día se cruzan. Sin hora de fin, solo cuenta la de inicio.</summary>
    public static bool Overlap(TimeOnly start, TimeOnly? end, TimeOnly otherStart, TimeOnly? otherEnd) =>
        start == otherStart || (start < otherStart ? end > otherStart : otherEnd > start);

    /// <summary>Por qué no caben esas personas, o <c>null</c>.</summary>
    public static string? PeopleProblem(int people, SignupStay stay, int busy, int? left)
    {
        if (people < 1)
            return "Apunta al menos a una persona.";

        if (people > stay.People)
            return $"La reserva es de {Count(stay.People)}.";

        if (people > stay.People - busy)
            return busy >= stay.People
                ? "Todas las personas de la reserva ya están en otra actividad a esa hora."
                : $"A esa hora solo {(stay.People - busy == 1 ? "queda" : "quedan")} {Count(stay.People - busy)} de la reserva sin otra actividad.";

        if (left is { } free && people > free)
            return free == 0 ? "Ya no quedan lugares." : $"Solo {(free == 1 ? "queda 1 lugar" : $"quedan {free} lugares")}.";

        return null;
    }

    public static string Count(int people) => people == 1 ? "1 persona" : $"{people} personas";
}

/// <summary>Lo que se puede comprobar de una actividad sin mirar la base.</summary>
public static class AgendaRules
{
    public const int MinTitle = 3;
    public const int MaxTitle = 150;
    public const int MaxCapacity = 9999;

    public static string? TitleProblem(string? title) => (title ?? "").Trim() switch
    {
        "" => "Escribe el nombre de la actividad.",
        { Length: < MinTitle } => $"El nombre necesita al menos {MinTitle} letras.",
        { Length: > MaxTitle } => $"El nombre admite {MaxTitle} caracteres como máximo.",
        var text when !text.Any(char.IsLetter) => "El nombre tiene que llevar letras.",
        _ => null
    };

    public static string? EndProblem(TimeOnly start, TimeOnly? end) =>
        end is { } value && value <= start ? "La hora de fin tiene que ser posterior a la de inicio." : null;

    public static string? CapacityProblem(int? capacity) =>
        capacity is < 1 or > MaxCapacity ? $"El cupo va de 1 a {MaxCapacity:N0} personas." : null;

    /// <summary>El primer motivo por el que no se puede guardar, o <c>null</c>.</summary>
    public static string? Problem(ActivityDraft draft, DateOnly today) =>
        TitleProblem(draft.Title)
        ?? (draft.Id is null && draft.Date < today ? "Una actividad nueva no puede ser de un día que ya pasó." : null)
        ?? EndProblem(draft.StartTime, draft.EndTime)
        ?? CapacityProblem(draft.Capacity);
}
