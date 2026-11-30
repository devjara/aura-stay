using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;

namespace AuraStay.Web.Features.Restaurant.TableBookings.Models;

/// <summary>
/// Una reserva de mesa, tal y como la pinta la pantalla.
/// </summary>
/// <remarks>
/// <para>
/// <b>Se llama <c>TableBooking</c> y no <c>RestaurantReservation</c>.</b> La
/// entidad EF ya tiene ese nombre, y esta solución arrastra el problema de dos
/// tipos <c>Unit</c> con verdades distintas. Tampoco <c>Reservation</c> a
/// secas: en este panel «reserva» sin apellido es la de alojamiento, y
/// confundir las dos es justo el error que la columna «Huésped / Estancia»
/// existe para evitar.
/// </para>
/// <para>
/// <b><c>StayCode</c> y <c>StayUnitName</c> viajan desnormalizados.</b> Son de
/// la reserva de alojamiento, no de la mesa, pero la fila los pinta y no tiene
/// cómo ir a buscarlos. Es lo mismo que hace <c>Booking.HouseTimes</c> con el
/// horario de la propiedad, y por la misma razón: una pantalla que tuviera que
/// resolverlo donde se pinta acabaría enseñando un guion cuando el servicio
/// tardara.
/// </para>
/// </remarks>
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
    /// <remarks>
    /// Una cancelación y un no-show <b>liberan la mesa</b>. Si contaran, el
    /// aforo diría «lleno» con medio comedor vacío, que es el fallo que deja
    /// a la hostess rechazando gente sin motivo.
    /// </remarks>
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
    /// <remarks>
    /// Pendiente se confirma y confirmada se sienta; lo demás ya terminó. Vive
    /// aquí y no en el componente porque la tabla y la agenda pintan el mismo
    /// botón, y dos switches separados acabarían discrepando.
    /// </remarks>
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
/// <param name="Booked">Comensales ya reservados, sin contar bajas.</param>
/// <param name="Max">El <c>MaxCapacityPerSlot</c> del restaurante.</param>
public sealed record SlotCapacity(TimeOnly Slot, MealPeriod Period, int Booked, int Max)
{
    /// <summary>Lugares que quedan. Nunca negativo.</summary>
    /// <remarks>
    /// Se recorta en cero a propósito. El cupo puede quedar sobrepasado por una
    /// edición o por un cambio de aforo a la baja, y «quedan -6 lugares» no es
    /// una frase que ayude a nadie: para eso está <see cref="IsFull"/>.
    /// </remarks>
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
    /// <remarks>
    /// <c>bg-secondary</c> no aparece: en este tema es naranja y se leería como
    /// una advertencia. Es el mismo aviso que dejó la sesión de las seis vistas.
    /// </remarks>
    public string BarClass => IsFull ? "bg-danger" : IsNearlyFull ? "bg-warning" : "bg-success";

    /// <summary>«32 / 48 comensales».</summary>
    public string Meter => $"{Booked} / {Max} comensales";

    /// <summary>
    /// El filo de color del bloque de horario en la agenda.
    /// </summary>
    /// <remarks>
    /// Vive aquí y no en el componente por lo mismo que
    /// <see cref="BadgeClass"/> y <see cref="BarClass"/>: tres escaleras de
    /// «lleno / casi lleno / disponible» repartidas acabarían discrepando, y
    /// un filo verde sobre una pastilla roja no se lee, se duda.
    /// </remarks>
    public string BorderClass => IsFull
        ? "border-danger"
        : IsNearlyFull ? "border-warning" : "border-success";

    /// <summary>
    /// El color del cupo como texto suelto, sin pastilla.
    /// </summary>
    /// <remarks>
    /// Hace falta aparte de <see cref="BadgeClass"/> porque aquella trae su
    /// fondo: reutilizarla para un texto plano obligaba a taparlo con
    /// <c>bg-transparent</c> encima, y el que gane depende del orden en que
    /// el tema cargue las clases.
    /// </remarks>
    public string TextClass => IsFull
        ? "text-danger"
        : IsNearlyFull ? "text-warning" : "text-success";

    /// <summary>
    /// «Quedan 16 lugares», que es la pregunta de la puerta.
    /// </summary>
    /// <remarks>
    /// En primer plano va lo que queda y no el «32 / 48»: a quien llega sin
    /// reserva se le responde con un hueco, y restar de cabeza delante del
    /// huésped es como se acepta un grupo que no cabe.
    /// </remarks>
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
    /// <remarks>
    /// Va entero en el <c>title</c> porque la barra sola no dice de qué hora
    /// es: en una mini-gráfica de ocho barras de tres píxeles, señalar la
    /// tercera y contar no es forma de saber si la cena cabe.
    /// </remarks>
    public string DetailLabel => $"{Slot:HH\\:mm} · {Meter} ({Percent} %)";
}

/// <summary>En qué momento del servicio está un horario.</summary>
/// <remarks>
/// Es lo que separa «a las 20:30 no ha llegado nadie todavía» de «a las 20:30
/// no apareció nadie». La misma fila, el mismo cupo y dos lecturas opuestas
/// para quien está en la puerta, así que el estado se nombra en vez de
/// dejarlo a la vista de cada componente.
/// </remarks>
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
/// <remarks>
/// Separado del componente para poder probarlo: el límite entre «ahora» y «ya
/// pasó» es un cálculo con bordes, y los bordes de una hora son justo donde la
/// agenda de la puerta se equivoca.
/// </remarks>
public static class SlotTiming
{
    /// <summary>
    /// Cuánto se considera «en curso» un horario.
    /// </summary>
    /// <remarks>
    /// Una hora, el mismo paso con el que <see cref="SlotPlan"/> reparte las
    /// sentadas: si fuera menos, entre las 20:45 y las 21:00 no habría ningún
    /// turno marcado como actual y la agenda se quedaría sin «ahora».
    /// </remarks>
    public static readonly TimeSpan SeatingWindow = TimeSpan.FromHours(1);

    /// <summary>
    /// En qué fase está el horario, o <c>null</c> si la fecha no es hoy.
    /// </summary>
    /// <remarks>
    /// <c>null</c> y no <see cref="SlotPhase.Upcoming"/> para una fecha que no
    /// es hoy. Marcar como «próximo» el desayuno del martes que viene es
    /// cierto y a la vez inútil, y teñir de pasado la agenda de ayer entera
    /// solo estorba cuando lo que se va a hacer es corregirla.
    /// </remarks>
    public static SlotPhase? PhaseOf(TimeOnly slot, TimeOnly? now)
    {
        if (now is not { } clock)
            return null;

        // Resta de TimeSpan y no `slot.Add(SeatingWindow)`: TimeOnly da la
        // vuelta a medianoche, así que a las 23:45 un horario de las 23:30
        // se comparaba contra las 00:30 y salía «ya pasó» estando en plena
        // sentada. Un bar que cierra a la una lo habría enseñado cada noche.
        var elapsed = clock.ToTimeSpan() - slot.ToTimeSpan();

        if (elapsed < TimeSpan.Zero)
            return SlotPhase.Upcoming;

        return elapsed < SeatingWindow ? SlotPhase.Current : SlotPhase.Past;
    }
}

/// <summary>La ocupación del día de un restaurante, para la tira de aforo.</summary>
/// <param name="Busiest">El turno más cargado, que es el que marca el color.</param>
/// <param name="Slots">
/// Los horarios del día, para la mini-gráfica. Vacío si no abre.
/// </param>
/// <param name="NextOpening">
/// Cuándo vuelve a abrir, si está cerrado hoy y abre en la semana.
/// </param>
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
    /// <remarks>
    /// Distinto de «abre y está vacío»: un bloque al 0 % se lee como que no
    /// ha llegado nadie, cuando lo que pasa es que es su día de cierre.
    /// </remarks>
    public bool IsClosed => Busiest is null;

    /// <summary>
    /// El restaurante abre pero no tiene ni una mesa.
    /// </summary>
    /// <remarks>
    /// Tercer caso, distinto de los dos anteriores: con el comedor abierto y
    /// vacío la barra al 0 % es cierta, pero sin decirlo se lee igual que un
    /// día de cierre. La tira lo escribe con todas las letras.
    /// </remarks>
    public bool IsEmpty => !IsClosed && Reservations == 0;

    /// <summary>«11 comensales», o «1 comensal».</summary>
    public string GuestsLabel => Guests == 1 ? "1 comensal" : $"{Guests} comensales";

    /// <summary>«7 mesas», o «1 mesa».</summary>
    public string ReservationsLabel => Reservations == 1 ? "1 mesa" : $"{Reservations} mesas";

    /// <summary>
    /// «Pico 20:30 · 11 / 48», el turno que manda el color.
    /// </summary>
    /// <remarks>
    /// Se dice «pico» y no se deja la hora suelta porque un restaurante con
    /// «20:30» debajo del nombre parece abrir a esa hora. Lo que marca es el
    /// turno más cargado, que es lo que decide si todavía cabe un grupo.
    /// </remarks>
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
    /// <remarks>
    /// Solo los que tienen gente. Una barra de altura cero no es un dato: es
    /// una muesca que se cuenta como horario lleno de nada y ensucia la lectura
    /// de los que sí importan. Lo que falta por llenar ya lo dice el anillo.
    /// </remarks>
    public IReadOnlyList<SlotCapacity> BookedSlots =>
        [.. (Slots ?? []).Where(s => s.Booked > 0).OrderBy(s => s.Slot)];

    /// <summary>
    /// «Próxima apertura: mar 18:30».
    /// </summary>
    /// <remarks>
    /// Para la tarjeta de un restaurante cerrado. Sin esto, «No opera este
    /// día» deja a quien busca mesa sin el paso siguiente, y el paso siguiente
    /// está en los turnos del propio restaurante.
    /// </remarks>
    public string NextOpeningLabel => NextOpening is { } next
        ? $"Próxima apertura: {next:ddd} {next:HH\\:mm}"
        : "";
}

/// <summary>Los cuatro indicadores de la cabecera, para la fecha elegida.</summary>
/// <remarks>
/// Hablan del día entero y <b>no de lo que el filtro deja ver</b>, como en el
/// resto del panel: un aforo que cambiara al teclear en el buscador sería un
/// recuento de la tabla, no del comedor.
/// </remarks>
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
/// <remarks>
/// <b>Se generan, no se guardan.</b> La base tiene el turno con su hora de
/// apertura y cierre, no una lista de horarios de sentada; inventar una tabla
/// para eso cuando el reparto es regular sería guardar lo que se puede
/// calcular. El día que un restaurante quiera horarios irregulares —20:00 y
/// 22:30 y nada en medio—, esto se cambia por una columna.
/// </remarks>
public static class SlotPlan
{
    /// <summary>
    /// Cuánto se le reserva a una mesa antes del cierre.
    /// </summary>
    /// <remarks>
    /// Una hora. Es lo que impide ofrecer una sentada a las 22:45 en una cocina
    /// que cierra a las 23:00.
    /// </remarks>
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
    /// <remarks>
    /// Solo de los turnos que abren ese día de la semana: un martes no se puede
    /// reservar en un turno que solo opera de miércoles a domingo.
    /// </remarks>
    public static IReadOnlyList<(MealPeriod Period, TimeOnly Slot)> For(Venue venue, DateOnly date)
    {
        var day = date.DayOfWeek;

        return
        [
            .. venue.Schedules
                .Where(s => s.OpensOn(day))
                .SelectMany(s => Of(s).Select(slot => (s.Period, Slot: slot)))
                .OrderBy(x => x.Slot)
        ];
    }

    /// <summary>A qué turno pertenece una hora en este restaurante.</summary>
    /// <remarks>
    /// Devuelve <c>null</c> si ningún turno la cubre, que es lo que pasa con una
    /// reserva vieja cuyo horario cambió después. La fila la enseña igual: la
    /// mesa existió aunque el turno ya no.
    /// </remarks>
    public static MealPeriod? PeriodAt(Venue venue, TimeOnly slot) =>
        venue.Schedules.FirstOrDefault(s => slot >= s.OpenTime && slot < s.CloseTime)?.Period;
}

/// <summary>
/// Una estancia en curso, para el desplegable de «huésped hospedado».
/// </summary>
/// <remarks>
/// Es un extracto de la reserva de alojamiento, no la reserva: la pantalla solo
/// necesita identificarla y autorrellenar el contacto. Traer el <c>Booking</c>
/// entero ataría esta vista a un tipo de Reservaciones que ya es el núcleo
/// compartido de media solución, que es la deuda anotada en la bitácora.
/// </remarks>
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
/// <remarks>
/// Etiqueta, color e icono en el mismo sitio, como <c>GuestKindText</c> y
/// <c>DietTagText</c>: repartirlos por los componentes garantiza que un día la
/// tabla y la agenda pinten distinto el mismo estado.
/// </remarks>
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

        // Cancelada en gris apagado y no-show en rojo: la primera es una
        // decisión del huésped y la segunda es una mesa que se perdió.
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
/// <remarks>
/// <para>
/// <b>Son texto libre, no un enumerado.</b> <c>DietaryNotes</c> es un
/// <c>nvarchar(1000)</c> y tiene que seguir siéndolo: lo que cocina necesita
/// saber no cabe en una lista cerrada —«alergia al marisco salvo langostino»
/// es una frase, no una casilla—. Los chips solo ahorran teclear lo que más se
/// repite.
/// </para>
/// <para>
/// No se confunden con <c>DietTag</c>, que sí es un enumerado: aquel etiqueta
/// un platillo de la carta y lo filtra; esto avisa a cocina sobre una persona.
/// </para>
/// </remarks>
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
    /// <remarks>
    /// Trabaja sobre el texto y no sobre una lista aparte porque el textarea es
    /// la verdad: el coordinador puede escribir a mano y los chips tienen que
    /// reflejar lo que hay escrito, no una selección paralela que se desincronice.
    /// </remarks>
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
