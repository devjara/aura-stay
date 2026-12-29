using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;

namespace AuraStay.Web.Features.Restaurant.TableBookings.Models;

/// <summary>
/// Una reserva de mesa, tal y como la pinta la pantalla.
/// </summary>
public sealed record TableBooking(
    Guid Id,
    Guid VenueId,
    DateOnly Date,
    TimeOnly Slot,
    int PartySize,
    string GuestName,
    string? GuestEmail,
    string? GuestPhone,
    string? DietaryNotes,
    TableStatus Status,
    DateTime CreatedAtUtc,
    Guid? BookingId = null,
    string? StayCode = null,
    string? StayUnitName = null)
{
    /// <summary>Es un huésped alojado en la propiedad.</summary>
    public bool IsInHouse => BookingId is not null;

    /// <summary>Tiene notas de dieta o alergia.</summary>
    public bool HasDietaryNotes => !string.IsNullOrWhiteSpace(DietaryNotes);

    /// <summary>
    /// Ocupa cupo y cuenta en los indicadores del día.
    /// </summary>
    public bool IsActive =>
        Status is TableStatus.Pending or TableStatus.Confirmed or TableStatus.Seated;

    /// <summary>«En casa · Suite Aura (AUR-2026-0087)».</summary>
    public string StayLabel => StayUnitName is { Length: > 0 } unit && StayCode is { Length: > 0 } code
        ? $"En casa · {unit} ({code})"
        : "En casa";

    /// <summary>«19:30».</summary>
    public string SlotLabel => Slot.ToString("HH\\:mm");

    /// <summary>«4 personas», o «1 persona».</summary>
    public string PartyLabel => PartySize == 1 ? "1 persona" : $"{PartySize} personas";

    /// <summary>
    /// A qué estado lleva el botón de un clic, o <c>null</c> si no hay ninguno.
    /// </summary>
    public TableStatus? QuickTarget => Status switch
    {
        TableStatus.Pending => TableStatus.Confirmed,
        TableStatus.Confirmed => TableStatus.Seated,
        _ => null
    };

    /// <summary>«Confirmar» o «Sentar».</summary>
    public string? QuickLabel => QuickTarget switch
    {
        TableStatus.Confirmed => "Confirmar",
        TableStatus.Seated => "Sentar",
        _ => null
    };

    public string? QuickIcon => QuickTarget switch
    {
        TableStatus.Confirmed => "ti ti-check",
        TableStatus.Seated => "ti ti-armchair",
        _ => null
    };

    /// <summary>Todavía se puede marcar como no-show o cancelar.</summary>
    public bool IsOpen => IsActive;
}

/// <summary>
/// El cupo de un horario concreto en un restaurante.
/// </summary>
public sealed record SlotCapacity(TimeOnly Slot, CategoryTag Service, int Booked, int Max)
{
    /// <summary>Lugares que quedan. Nunca negativo.</summary>
    public int Remaining => Math.Max(0, Max - Booked);

    public int Percent => Max <= 0 ? 0 : Math.Min(100, (int)Math.Round(Booked * 100.0 / Max));

    public bool IsFull => Max > 0 && Booked >= Max;

    /// <summary>Pasó del 80 % pero todavía entra gente.</summary>
    public bool IsNearlyFull => !IsFull && Percent >= 80;

    /// <summary>«Lleno», «Casi lleno» o «Disponible».</summary>
    public string Label => IsFull ? "Lleno" : IsNearlyFull ? "Casi lleno" : "Disponible";

    public string BadgeClass => IsFull
        ? "bg-danger-transparent text-danger"
        : IsNearlyFull
            ? "bg-warning-transparent text-warning"
            : "bg-success-transparent text-success";

    /// <summary>El color de la barra de progreso.</summary>
    public string BarClass => IsFull ? "bg-danger" : IsNearlyFull ? "bg-warning" : "bg-success";

    /// <summary>«32 / 48 comensales».</summary>
    public string Meter => $"{Booked} / {Max} comensales";

    /// <summary>
    /// El filo de color del bloque de horario en la agenda.
    /// </summary>
    public string BorderClass => IsFull
        ? "border-danger"
        : IsNearlyFull ? "border-warning" : "border-success";

    /// <summary>
    /// El color del cupo como texto suelto, sin pastilla.
    /// </summary>
    public string TextClass => IsFull
        ? "text-danger"
        : IsNearlyFull ? "text-warning" : "text-success";

    /// <summary>
    /// «Quedan 16 lugares», que es la pregunta de la puerta.
    /// </summary>
    public string RemainingLabel => IsFull
        ? "Sin lugares"
        : Remaining == 1 ? "Queda 1 lugar" : $"Quedan {Remaining} lugares";

    /// <summary>«19:30 · 16 disp.», para los chips del modal.</summary>
    public string ChipLabel => IsFull
        ? $"{Slot:HH\\:mm} · lleno"
        : $"{Slot:HH\\:mm} · {Remaining} disp.";

    /// <summary>
    /// «20:30 · 11 / 48 comensales (23 %)», el detalle de una barrita.
    /// </summary>
    public string DetailLabel => $"{Slot:HH\\:mm} · {Meter} ({Percent} %)";
}

/// <summary>En qué momento del servicio está un horario.</summary>
public enum SlotPhase
{
    /// <summary>Ya pasó: su ventana de sentada se cerró.</summary>
    Past,

    /// <summary>Es el que se está sirviendo ahora mismo.</summary>
    Current,

    /// <summary>Todavía no empieza.</summary>
    Upcoming
}

/// <summary>
/// Sitúa un horario respecto a la hora que es.
/// </summary>
public static class SlotTiming
{
    /// <summary>
    /// Cuánto se considera «en curso» un horario.
    /// </summary>
    public static readonly TimeSpan SeatingWindow = TimeSpan.FromHours(1);

    /// <summary>
    /// En qué fase está el horario, o <c>null</c> si la fecha no es hoy.
    /// </summary>
    public static SlotPhase? PhaseOf(TimeOnly slot, TimeOnly? now)
    {
        if (now is not { } clock)
            return null;

        var elapsed = clock.ToTimeSpan() - slot.ToTimeSpan();

        if (elapsed < TimeSpan.Zero)
            return SlotPhase.Upcoming;

        return elapsed < SeatingWindow ? SlotPhase.Current : SlotPhase.Past;
    }
}

/// <summary>La ocupación del día de un restaurante, para la tira de aforo.</summary>
public sealed record VenueOccupancy(
    Guid VenueId,
    string Name,
    int Guests,
    int Reservations,
    SlotCapacity? Busiest,
    string CuisineType = "",
    IReadOnlyList<SlotCapacity>? Slots = null,
    DateTime? NextOpening = null)
{
    /// <summary>
    /// El restaurante no abre ese día.
    /// </summary>
    public bool IsClosed => Busiest is null;

    /// <summary>
    /// El restaurante abre pero no tiene ni una mesa.
    /// </summary>
    public bool IsEmpty => !IsClosed && Reservations == 0;

    /// <summary>«11 comensales», o «1 comensal».</summary>
    public string GuestsLabel => Guests == 1 ? "1 comensal" : $"{Guests} comensales";

    /// <summary>«7 mesas», o «1 mesa».</summary>
    public string ReservationsLabel => Reservations == 1 ? "1 mesa" : $"{Reservations} mesas";

    /// <summary>
    /// «Pico 20:30 · 11 / 48», el turno que manda el color.
    /// </summary>
    public string PeakLabel => Busiest is { } peak
        ? $"Pico {peak.Slot:HH\\:mm} · {peak.Booked} / {peak.Max}"
        : "";

    /// <summary>El porcentaje del turno pico, que es el que pinta el anillo.</summary>
    public int Percent => Busiest?.Percent ?? 0;

    /// <summary>«Cap. 48/turno», el techo de cada sentada.</summary>
    public string CapacityLabel => Busiest is { } peak ? $"Cap. {peak.Max}/turno" : "";

    /// <summary>
    /// Los horarios que tienen al menos una mesa, en orden.
    /// </summary>
    public IReadOnlyList<SlotCapacity> BookedSlots =>
        [.. (Slots ?? []).Where(s => s.Booked > 0).OrderBy(s => s.Slot)];

    /// <summary>
    /// «Próxima apertura: mar 18:30».
    /// </summary>
    public string NextOpeningLabel => NextOpening is { } next
        ? $"Próxima apertura: {next:ddd} {next:HH\\:mm}"
        : "";
}

/// <summary>Los cuatro indicadores de la cabecera, para la fecha elegida.</summary>
public sealed record TableKpis(
    int GuestsToday,
    int ActiveBookings,
    int PendingBookings,
    int SeatedTables,
    int SeatedGuests,
    int DietaryAlerts)
{
    public static TableKpis Empty { get; } = new(0, 0, 0, 0, 0, 0);
}

/// <summary>
/// Los horarios que ofrece un restaurante.
/// </summary>
public static class SlotPlan
{
    /// <summary>
    /// Cuánto se le reserva a una mesa antes del cierre.
    /// </summary>
    private static readonly TimeSpan LastSeatingBeforeClose = TimeSpan.FromHours(1);

    private static readonly TimeSpan Step = TimeSpan.FromHours(1);

    /// <summary>Los horarios de un turno: cada hora desde que abre.</summary>
    public static IEnumerable<TimeOnly> Of(VenueSchedule schedule)
    {
        if (!schedule.IsValid)
            yield break;

        var last = schedule.CloseTime.Add(-LastSeatingBeforeClose);

        for (var slot = schedule.OpenTime; slot <= last; slot = slot.Add(Step))
            yield return slot;
    }

    /// <summary>
    /// Todos los horarios de un restaurante en una fecha, en orden.
    /// </summary>
    public static IReadOnlyList<(CategoryTag Service, TimeOnly Slot)> For(Venue venue, DateOnly date)
    {
        var day = date.DayOfWeek;

        return
        [
            .. venue.Schedules
                .Where(s => s.OpensOn(day))
                .SelectMany(s => Of(s).Select(slot => (s.Service, Slot: slot)))
                .OrderBy(x => x.Slot)
        ];
    }

    /// <summary>A qué servicio pertenece una hora en este restaurante.</summary>
    public static CategoryTag? ServiceAt(Venue venue, TimeOnly slot) =>
        venue.Schedules.FirstOrDefault(s => slot >= s.OpenTime && slot < s.CloseTime)?.Service;
}

/// <summary>
/// Una estancia en curso, para el desplegable de «huésped hospedado».
/// </summary>
public sealed record StayOption(
    Guid BookingId,
    string Code,
    string GuestName,
    string UnitName,
    string? Email,
    string? Phone)
{
    /// <summary>«AUR-2026-0087 · Camila Toledo · Suite Aura».</summary>
    public string Label => $"{Code} · {GuestName} · {UnitName}";
}

/// <summary>Cómo se enseña cada estado de una mesa.</summary>
public static class TableStatusText
{
    public static readonly TableStatus[] All = Enum.GetValues<TableStatus>();

    public static string Label(this TableStatus status) => status switch
    {
        TableStatus.Pending => "Pendiente",
        TableStatus.Confirmed => "Confirmada",
        TableStatus.Seated => "Sentada",
        TableStatus.Cancelled => "Cancelada",
        _ => "No-show"
    };

    public static string BadgeClass(this TableStatus status) => status switch
    {
        TableStatus.Pending => "bg-warning-transparent text-warning",
        TableStatus.Confirmed => "bg-info-transparent text-info",
        TableStatus.Seated => "bg-success-transparent text-success",

        TableStatus.Cancelled => "bg-dark-transparent text-muted",
        _ => "bg-danger-transparent text-danger"
    };

    public static string Icon(this TableStatus status) => status switch
    {
        TableStatus.Pending => "ti ti-clock",
        TableStatus.Confirmed => "ti ti-circle-check",
        TableStatus.Seated => "ti ti-armchair",
        TableStatus.Cancelled => "ti ti-ban",
        _ => "ti ti-user-x"
    };
}

/// <summary>
/// Las notas de dieta que se ofrecen como chip en el modal.
/// </summary>
public static class DietaryChips
{
    public static readonly string[] All =
    [
        "Sin gluten",
        "Vegano",
        "Vegetariano",
        "Sin lactosa",
        "Alergia a mariscos",
        "Alergia a nueces",
        "Celebración / Aniversario"
    ];

    /// <summary>El separador con el que se encadenan.</summary>
    public const string Separator = " · ";

    /// <summary>Añade o quita un chip del texto, sin duplicar.</summary>
    public static string Toggle(string? notes, string chip)
    {
        var parts = Split(notes).ToList();

        if (!parts.Remove(chip))
            parts.Add(chip);

        return string.Join(Separator, parts);
    }

    /// <summary>El chip ya está en el texto.</summary>
    public static bool Contains(string? notes, string chip) =>
        Split(notes).Contains(chip, StringComparer.OrdinalIgnoreCase);

    private static IEnumerable<string> Split(string? notes) =>
        string.IsNullOrWhiteSpace(notes)
            ? []
            : notes.Split(Separator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}
