using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Availability.Models;

/// <summary>Por qué una unidad está fuera de venta sin haber una reserva.</summary>
public enum BlockKind
{
    /// <summary>Mantenimiento: pintura, fumigación, reparaciones.</summary>
    Maintenance = 0,

    /// <summary>El dueño o la familia usan la unidad.</summary>
    OwnerUse = 1,

    /// <summary>Cortesía, staff, inventario: interno y no vendible.</summary>
    Internal = 2,

    /// <summary>Limpieza profunda: lavado de alfombras, colchones, cisterna.</summary>
    DeepCleaning = 3,

    /// <summary>Evento privado o boda que toma la unidad entera.</summary>
    PrivateEvent = 4,

    /// <summary>Cierre de temporada: la unidad sale del inventario unas semanas.</summary>
    SeasonalClosure = 5,

    /// <summary>
    /// Fechas traídas del calendario de una OTA por la sincronización iCal.
    /// </summary>
    /// <remarks>
    /// Se pintan y cuentan como ocupación, pero <b>no se crean, editan ni
    /// liberan a mano</b>: las escribe la sincronización y la siguiente pasada
    /// desharía cualquier cambio. Por eso no aparecen entre los motivos que se
    /// ofrecen al bloquear (<see cref="BlockKindRules.Selectable"/>).
    /// </remarks>
    ExternalIcal = 6
}

public static class BlockKindRules
{
    /// <summary>Los motivos que una persona puede elegir al bloquear.</summary>
    public static readonly BlockKind[] Selectable =
        [.. Enum.GetValues<BlockKind>().Where(k => k != BlockKind.ExternalIcal)];
}

/// <summary>
/// En qué momento de su vida está un bloqueo respecto de hoy.
/// </summary>
/// <remarks>
/// No se guarda en el bloqueo: se deduce de sus fechas con
/// <see cref="ManualBlock.Phase"/>. Guardarlo obligaría a recorrer la tabla
/// cada medianoche para pasar los "Próximo" a "En curso", y un bloqueo
/// guardado con la fase equivocada mentiría hasta que alguien lo tocara.
/// </remarks>
public enum BlockPhase
{
    /// <summary>Empieza en el futuro: todavía no quita nada de venta.</summary>
    Upcoming = 0,

    /// <summary>Cubre la noche de hoy: la unidad está fuera de venta ahora.</summary>
    InProgress = 1,

    /// <summary>Ya se liberó: queda como historial.</summary>
    Finished = 2
}

/// <summary>
/// Bloqueo manual de una unidad. No es una reserva: no tiene huésped, ni
/// folio, ni tarifa, y por eso vive aquí y no en el slice de Reservaciones.
/// </summary>
/// <remarks>
/// <see cref="To"/> es exclusivo, igual que el check-out de una reserva: un
/// bloqueo del 10 al 12 ocupa las noches del 10 y del 11, y el 12 la unidad
/// ya se puede vender. Mantener el mismo convenio en los dos evita tener que
/// recordar cuál es cuál al dibujarlos en la misma fila.
/// </remarks>
public sealed record ManualBlock
{
    public required Guid Id { get; init; }
    public required string UnitName { get; init; }
    public required DateOnly From { get; init; }
    public required DateOnly To { get; init; }
    public required BlockKind Kind { get; init; }
    public string? Note { get; init; }
    public DateOnly CreatedOn { get; init; }

    /// <summary>Quién lo dio de alta. Recepción pregunta esto antes que nada.</summary>
    public string CreatedBy { get; init; } = "";

    /// <summary>
    /// Si el bloqueo sale también en el <c>.ics</c> que exportamos a las OTAs.
    /// </summary>
    /// <remarks>
    /// Casi siempre sí: una unidad en obra tampoco se puede vender por
    /// Booking o Airbnb. Pero hay bloqueos que son solo contables —cortesías,
    /// inventario, una unidad que se guarda para recepción— y publicarlos en
    /// las OTAs regalaría disponibilidad que sí existe. Por eso es una
    /// decisión por bloqueo y no un ajuste global.
    /// </remarks>
    public bool ExportToIcal { get; init; } = true;

    public int Nights => Math.Max(0, To.DayNumber - From.DayNumber);

    /// <summary>True si el bloqueo solapa el rango [from, to].</summary>
    public bool OverlapsRange(DateOnly from, DateOnly to) => From <= to && from <= To;

    /// <summary>La unidad está bloqueada esa noche.</summary>
    public bool CoversNight(DateOnly night) => From <= night && night < To;

    /// <summary>
    /// Dónde cae el bloqueo respecto de <paramref name="today"/>.
    /// </summary>
    /// <remarks>
    /// Con <see cref="To"/> exclusivo, un bloqueo que libera hoy ya está
    /// terminado: la unidad se puede vender esta noche. De ahí que el corte
    /// sea <c>To &lt;= today</c> y no <c>To &lt; today</c>.
    /// </remarks>
    public BlockPhase Phase(DateOnly today) =>
        To <= today ? BlockPhase.Finished
      : From > today ? BlockPhase.Upcoming
      : BlockPhase.InProgress;

    /// <summary>
    /// Noches del bloqueo que caen dentro de [from, to), recortando lo que
    /// sobresale por los bordes.
    /// </summary>
    /// <remarks>
    /// Es lo que necesita el KPI de noches fuera de venta del mes: un bloqueo
    /// del 28 de octubre al 3 de noviembre aporta 2 noches a noviembre, no 6.
    /// Contarlo entero en los dos meses sería inflar la cifra que gerencia usa
    /// para medir inventario perdido.
    /// </remarks>
    public int NightsWithin(DateOnly from, DateOnly to)
    {
        var start = From > from ? From : from;
        var end = To < to ? To : to;

        return Math.Max(0, end.DayNumber - start.DayNumber);
    }
}

/// <summary>
/// Retención temporal del motor de reservas directas: alguien está pagando en
/// la web ahora mismo y la unidad le queda apartada 15 minutos.
/// </summary>
/// <remarks>
/// En producción esto lo sostiene <c>sp_getapplock</c> en SQL Server; aquí es
/// un registro en memoria con su hora de caducidad. Recepción necesita verlo
/// en el calendario para no vender por teléfono lo que la web está cobrando.
/// </remarks>
public sealed record AvailabilityHold
{
    public required Guid Id { get; init; }
    public required string UnitName { get; init; }
    public required DateOnly From { get; init; }
    public required DateOnly To { get; init; }

    /// <summary>Cuándo se suelta la retención si no se completa el pago.</summary>
    public required DateTime ExpiresAt { get; init; }

    /// <summary>Lo poco que se sabe del cliente: "A. R." o el correo a medias.</summary>
    public string? GuestHint { get; init; }

    public int Nights => Math.Max(0, To.DayNumber - From.DayNumber);

    public bool OverlapsRange(DateOnly from, DateOnly to) => From <= to && from <= To;

    public bool CoversNight(DateOnly night) => From <= night && night < To;

    public bool IsExpired(DateTime now) => ExpiresAt <= now;

    /// <summary>Minutos que quedan, redondeados hacia arriba y nunca negativos.</summary>
    public int MinutesLeft(DateTime now) =>
        Math.Max(0, (int)Math.Ceiling((ExpiresAt - now).TotalMinutes));
}

/// <summary>
/// Familia de unidad para el filtro de la cabecera.
///
/// Las unidades tienen categorías finas ("Cabaña frente al mar", "Cabaña
/// jardín") y el filtro trabaja con las gruesas que usa recepción al hablar.
/// </summary>
public enum UnitFamily
{
    Cabin = 0,
    Suite = 1,
    Villa = 2,
    Other = 3
}

/// <summary>Traducción a etiquetas y clases del tema para lo propio de esta vista.</summary>
public static class AvailabilityDisplay
{
    public static string Label(this BlockKind kind) => kind switch
    {
        BlockKind.Maintenance => "Mantenimiento",
        BlockKind.OwnerUse => "Uso del dueño",
        BlockKind.Internal => "Interno",
        BlockKind.DeepCleaning => "Limpieza profunda",
        BlockKind.PrivateEvent => "Evento privado",
        BlockKind.SeasonalClosure => "Cierre de temporada",
        BlockKind.ExternalIcal => "Calendario de OTA",
        _ => kind.ToString()
    };

    public static string Icon(this BlockKind kind) => kind switch
    {
        BlockKind.Maintenance => "ti ti-tool",
        BlockKind.OwnerUse => "ti ti-home-heart",
        BlockKind.Internal => "ti ti-lock",
        BlockKind.DeepCleaning => "ti ti-spray",
        BlockKind.PrivateEvent => "ti ti-confetti",
        BlockKind.SeasonalClosure => "ti ti-calendar-off",
        BlockKind.ExternalIcal => "ti ti-calendar-share",
        _ => "ti ti-point"
    };

    /// <summary>
    /// Badge suave del motivo, para la tabla de bloqueos.
    /// </summary>
    /// <remarks>
    /// Solo la tabla usa estos colores. En el tape chart todos los bloqueos
    /// comparten el gris rayado a propósito: ahí lo que el ojo tiene que
    /// distinguir es "esto no es una reserva", no de qué tipo de bloqueo se
    /// trata. Seis colores más en la cinta la volverían ilegible.
    /// </remarks>
    public static string BadgeClass(this BlockKind kind) => kind switch
    {
        BlockKind.Maintenance => "bg-warning-transparent text-warning",
        BlockKind.DeepCleaning => "bg-info-transparent text-info",
        BlockKind.OwnerUse => "bg-purple-transparent text-purple",
        BlockKind.PrivateEvent => "bg-primary-transparent text-primary",
        BlockKind.SeasonalClosure => "bg-secondary-transparent text-secondary",
        _ => "bg-light text-default"
    };

    public static string Label(this BlockPhase phase) => phase switch
    {
        BlockPhase.InProgress => "En curso",
        BlockPhase.Upcoming => "Próximo",
        BlockPhase.Finished => "Finalizado",
        _ => phase.ToString()
    };

    public static string PillClass(this BlockPhase phase) => phase switch
    {
        BlockPhase.InProgress => "bg-danger-transparent text-danger",
        BlockPhase.Upcoming => "bg-info-transparent text-info",
        _ => "bg-light text-muted"
    };

    public static string Icon(this BlockPhase phase) => phase switch
    {
        BlockPhase.InProgress => "ti ti-player-record",
        BlockPhase.Upcoming => "ti ti-clock",
        _ => "ti ti-check"
    };

    public static string Label(this UnitFamily family) => family switch
    {
        UnitFamily.Cabin => "Cabañas",
        UnitFamily.Suite => "Suites",
        UnitFamily.Villa => "Villas",
        _ => "Otras"
    };

    /// <summary>
    /// Familia a partir de la categoría de la unidad. Se deduce en vez de
    /// guardarse para que añadir una unidad nueva no obligue a tocar dos sitios.
    /// </summary>
    public static UnitFamily Family(this Unit unit)
    {
        var text = $"{unit.Category} {unit.Name}";

        if (text.Contains("Cabaña", StringComparison.OrdinalIgnoreCase))
            return UnitFamily.Cabin;

        if (text.Contains("Suite", StringComparison.OrdinalIgnoreCase))
            return UnitFamily.Suite;

        if (text.Contains("Villa", StringComparison.OrdinalIgnoreCase))
            return UnitFamily.Villa;

        return UnitFamily.Other;
    }
}

/// <summary>
/// Resultado de un alta en lote o de una edición: lo que se escribió, o por
/// qué no se pudo.
/// </summary>
/// <remarks>
/// Las dos listas no se llenan nunca a la vez. Devolver los conflictos como
/// datos y no como excepción es lo que permite al modal pintarlos dentro del
/// formulario sin perder lo que el usuario ya escribió.
/// </remarks>
public sealed record BlockBatchResult(
    IReadOnlyList<ManualBlock> Created,
    IReadOnlyList<string> Conflicts)
{
    public bool Succeeded => Conflicts.Count == 0 && Created.Count > 0;
}
