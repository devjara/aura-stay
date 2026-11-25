using System.Globalization;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Availability.Models;

/// <summary>Cuántos días se ven de golpe.</summary>
public enum WindowSize
{
    Week = 7,
    Fortnight = 14,
    Month = 30
}

/// <summary>Qué se está mirando: ventana de fechas y filtro de familia.</summary>
public sealed record AvailabilityFilter
{
    /// <summary>Primer día visible.</summary>
    public DateOnly Anchor { get; init; }

    public WindowSize Size { get; init; } = WindowSize.Fortnight;

    /// <summary>Familia de unidad, o <c>null</c> para todas.</summary>
    public UnitFamily? Family { get; init; }

    public int Days => (int)Size;

    /// <summary>Último día visible, inclusivo.</summary>
    public DateOnly LastDay => Anchor.AddDays(Days - 1);

    /// <summary>
    /// Fin exclusivo de la ventana, que es lo que hay que comparar contra un
    /// check-out: una reserva que sale el primer día invisible no se ve.
    /// </summary>
    public DateOnly EndExclusive => Anchor.AddDays(Days);

    /// <summary>"24 nov – 07 dic 2026" para la cabecera.</summary>
    public string Caption(CultureInfo culture) =>
        $"{Anchor.ToString("dd MMM", culture)} – {LastDay.ToString("dd MMM yyyy", culture)}";

    /// <summary>Mes y año del primer día visible, capitalizado.</summary>
    public string MonthCaption(CultureInfo culture)
    {
        var text = Anchor.ToString("MMMM yyyy", culture);
        return char.ToUpper(text[0], culture) + text[1..];
    }

    /// <summary>Mueve la ventana una ventana completa hacia delante o atrás.</summary>
    public AvailabilityFilter Shift(int windows) => this with { Anchor = Anchor.AddDays(Days * windows) };
}

/// <summary>Una columna del encabezado: el día y cómo va de ocupación.</summary>
public sealed record DayColumn(
    DateOnly Date,
    bool IsToday,
    bool IsPast,
    int Occupied,
    int Total)
{
    /// <summary>Sábado y domingo. Viernes se marca aparte con <see cref="IsWeekendEdge"/>.</summary>
    public bool IsWeekend => Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>
    /// Viernes: no es fin de semana pero en un resort se comporta como tal,
    /// y la idea del sombreado es ubicar de un vistazo el pico de demanda.
    /// </summary>
    public bool IsWeekendEdge => Date.DayOfWeek is DayOfWeek.Friday;

    /// <summary>"MAR", en tres letras y mayúsculas.</summary>
    public string DowLabel(CultureInfo culture) =>
        Date.ToString("ddd", culture).TrimEnd('.').ToUpper(culture)[..Math.Min(3, Date.ToString("ddd", culture).TrimEnd('.').Length)];

    public string DayLabel => Date.Day.ToString(CultureInfo.InvariantCulture);

    /// <summary>Primer día del mes: la rejilla marca ahí el cambio de mes.</summary>
    public bool StartsMonth => Date.Day == 1;

    public string MonthLabel(CultureInfo culture) => Date.ToString("MMM", culture);

    /// <summary>"6/8".</summary>
    public string OccupancyLabel => $"{Occupied}/{Total}";

    public int OccupancyPercent => Total == 0
        ? 0
        : (int)Math.Round(Occupied * 100d / Total);

    /// <summary>
    /// Clase del dato de ocupación. Lleno no es una alarma — es la meta — así
    /// que el color sube de intensidad, no de gravedad.
    /// </summary>
    public string OccupancyClass => OccupancyPercent switch
    {
        >= 100 => "tape-occ-full",
        >= 70 => "tape-occ-high",
        >= 35 => "tape-occ-mid",
        _ => "tape-occ-low"
    };
}

/// <summary>Qué representa una barra de la cinta.</summary>
public enum SegmentKind
{
    Booking = 0,
    Block = 1,
    Hold = 2
}

/// <summary>
/// Una barra ya colocada en la fila de una unidad.
/// </summary>
/// <remarks>
/// La geometría se calcula aquí, en <see cref="Place"/>, y no en el marcado:
/// es la única parte de la vista con aritmética de verdad y conviene poder
/// probarla sin navegador.
///
/// <para><b>Medias celdas.</b> Una barra empieza a mitad del día de entrada y
/// acaba a mitad del día de salida. Así la reserva que sale el 14 ocupa la
/// mitad izquierda de esa columna y la que entra el 14 la mitad derecha: se
/// tocan sin encimarse, que es como se lee un tape chart de hotel.</para>
/// </remarks>
public sealed record TapeSegment
{
    public required SegmentKind Kind { get; init; }

    /// <summary>Id de la reserva, bloqueo o retención de origen.</summary>
    public required Guid SourceId { get; init; }

    public required string UnitName { get; init; }

    /// <summary>Texto dentro de la barra. Corto: el espacio es el que es.</summary>
    public required string Label { get; init; }

    public required DateOnly From { get; init; }
    public required DateOnly To { get; init; }

    /// <summary>Desplazamiento desde el borde izquierdo, en días (puede ser 0,5).</summary>
    public required double Offset { get; init; }

    /// <summary>Ancho en días.</summary>
    public required double Width { get; init; }

    /// <summary>Empieza antes de la ventana: el borde izquierdo va recto y con flecha.</summary>
    public bool ClippedStart { get; init; }

    /// <summary>Acaba después de la ventana.</summary>
    public bool ClippedEnd { get; init; }

    /// <summary>Clase de color, del origen de la reserva o del tipo de bloqueo.</summary>
    public required string ToneClass { get; init; }

    public string? Icon { get; init; }

    /// <summary>Punto de aviso: saldo pendiente, o minutos que le quedan a una retención.</summary>
    public bool Flagged { get; init; }

    /// <summary>Texto del <c>title</c>: código, fechas, noches, estado y saldo.</summary>
    public required string Tooltip { get; init; }

    /// <summary>Noches reales del segmento, no las visibles.</summary>
    public int Nights => Math.Max(0, To.DayNumber - From.DayNumber);

    /// <summary>Caben las dos líneas de texto dentro de la barra.</summary>
    public bool IsRoomy => Width >= 2;

    /// <summary>
    /// Coloca el tramo [from, to) dentro de la ventana, recortándolo si se sale.
    /// Devuelve <c>null</c> si no toca la ventana en absoluto.
    /// </summary>
    public static (double Offset, double Width, bool ClippedStart, bool ClippedEnd)? Place(
        DateOnly from,
        DateOnly to,
        DateOnly windowStart,
        int windowDays)
    {
        // Media celda a cada lado: el convenio de los tape charts.
        var rawStart = (from.DayNumber - windowStart.DayNumber) + 0.5;
        var rawEnd = (to.DayNumber - windowStart.DayNumber) + 0.5;

        if (rawEnd <= 0 || rawStart >= windowDays)
            return null;

        var offset = Math.Max(0, rawStart);
        var end = Math.Min(windowDays, rawEnd);
        var width = end - offset;

        // Un tramo de cero noches (from == to) no tiene nada que dibujar.
        if (width <= 0)
            return null;

        return (offset, width, rawStart < 0, rawEnd > windowDays);
    }
}

/// <summary>Fila de la cinta: una unidad con sus barras ya colocadas.</summary>
public sealed record TapeRow
{
    public required Unit Unit { get; init; }
    public required IReadOnlyList<TapeSegment> Segments { get; init; }

    /// <summary>Hay mantenimiento activo hoy: el punto rojo junto al nombre.</summary>
    public bool UnderMaintenance { get; init; }

    /// <summary>Noches vendidas de la ventana, para el resumen de la fila.</summary>
    public int BookedNights { get; init; }

    public UnitFamily Family => Unit.Family();

    /// <summary>"2 ad · 1 ni" — capacidad, no ocupación.</summary>
    public string CapacityLabel => Unit.MaxChildren > 0
        ? $"{Unit.MaxAdults} ad · {Unit.MaxChildren} ni"
        : $"{Unit.MaxAdults} ad";
}

/// <summary>Los tres datos de la tira de resumen, del periodo visible.</summary>
public sealed record AvailabilitySummary(
    int OccupancyPercent,
    int FreeToday,
    int ActiveBlocks)
{
    public static readonly AvailabilitySummary Empty = new(0, 0, 0);
}

/// <summary>Todo lo que la vista necesita para una ventana concreta.</summary>
public sealed record TapeChartData(
    IReadOnlyList<DayColumn> Days,
    IReadOnlyList<TapeRow> Rows,
    AvailabilitySummary Summary)
{
    public static readonly TapeChartData Empty = new([], [], AvailabilitySummary.Empty);
}
