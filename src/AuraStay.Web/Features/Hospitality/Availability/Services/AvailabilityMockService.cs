using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;

namespace AuraStay.Web.Features.Hospitality.Availability.Services;

/// <summary>
/// Monta el tape chart y guarda lo que es propio de esta vista: los bloqueos
/// manuales y las retenciones del motor de reservas.
/// </summary>
/// <remarks>
/// Las reservas <b>no</b> se duplican aquí: se piden a
/// <see cref="BookingMockService"/>, que es su dueño. Si cada vista tuviera su
/// copia, un check-in hecho desde el panel de detalle no se vería en el
/// calendario y nadie sabría cuál de las dos miente.
///
/// Scoped, igual que el store de reservas, para que la demo de un usuario no
/// se filtre a otra sesión.
/// </remarks>
public sealed class AvailabilityMockService
{
    private readonly BookingMockService _bookings;
    private readonly List<ManualBlock> _blocks;
    private readonly List<AvailabilityHold> _holds;

    public AvailabilityMockService(BookingMockService bookings)
    {
        _bookings = bookings;

        // El orden importa: las retenciones tienen que esquivar también los
        // bloqueos, así que se siembran después y recibiéndolos.
        _blocks = BuildBlocks(bookings.Units, bookings.Snapshot, bookings.Today);
        _holds = BuildHolds(bookings.Units, bookings.Snapshot, _blocks, bookings.Today);
    }

    public DateOnly Today => _bookings.Today;

    public IReadOnlyList<Unit> Units => _bookings.Units;

    /// <summary>Familias presentes, para no ofrecer un filtro que no filtra nada.</summary>
    public IReadOnlyList<UnitFamily> Families => Units
        .Select(u => u.Family())
        .Distinct()
        .OrderBy(f => f)
        .ToList();

    // ───────────────────────── Consultas ─────────────────────────

    /// <summary>
    /// Todo lo que la vista pinta para una ventana: columnas de día con su
    /// ocupación, filas de unidad con sus barras colocadas, y el resumen.
    /// </summary>
    public async Task<TapeChartData> BuildChartAsync(
        AvailabilityFilter filter,
        CancellationToken ct = default)
    {
        // Se piden al dueño de las reservas, con su propio filtro de rango.
        var inWindow = await _bookings.QueryAsync(
            new BookingFilter
            {
                Preset = DateRangePreset.Custom,
                CustomFrom = filter.Anchor,
                CustomTo = filter.LastDay
            },
            ct);

        // Una cancelada no ocupa la unidad: en el calendario no existe.
        var live = inWindow.Where(b => b.Status is not BookingStatus.Cancelled).ToList();

        return TapeChartBuilder.Build(filter, Units, live, _blocks, _holds, Today, DateTime.Now);
    }

    public ManualBlock? FindBlock(Guid id) => _blocks.FirstOrDefault(b => b.Id == id);

    /// <summary>
    /// Todos los bloqueos, sin filtrar ni ordenar.
    /// </summary>
    /// <remarks>
    /// Este servicio es el <b>dueño</b> de los bloqueos: el calendario los
    /// pinta y la pantalla de Bloqueos manuales los lista, pero los dos leen
    /// de aquí. Con una copia en cada vista, liberar un bloqueo desde la lista
    /// no se vería en la cinta y nadie sabría cuál de las dos miente, que es
    /// el mismo motivo por el que las reservas se le piden a
    /// <see cref="BookingMockService"/> en vez de duplicarlas.
    /// </remarks>
    public IReadOnlyList<ManualBlock> Blocks => _blocks;

    public AvailabilityHold? FindHold(Guid id) => _holds.FirstOrDefault(h => h.Id == id);

    /// <summary>
    /// Qué estorba para vender [from, to) en una unidad. Lista vacía = se puede.
    /// </summary>
    /// <remarks>
    /// Es la misma pregunta que contestará <c>AvailabilityService</c> contra
    /// SQL con <c>sp_getapplock</c>; aquí se resuelve en memoria pero con el
    /// mismo criterio de solape, que es lo que importa que sea correcto.
    /// </remarks>
    /// <param name="ignoreBlockId">
    /// Bloqueo que no cuenta como conflicto. Lo necesita la edición: un
    /// bloqueo siempre choca consigo mismo, y sin excluirlo no se podría
    /// alargar un día una obra ya registrada.
    /// </param>
    public async Task<IReadOnlyList<string>> FindConflictsAsync(
        string unitName,
        DateOnly from,
        DateOnly to,
        CancellationToken ct = default,
        Guid? ignoreBlockId = null)
    {
        var now = DateTime.Now;
        var reasons = new List<string>();

        var all = await _bookings.QueryAsync(
            new BookingFilter
            {
                Preset = DateRangePreset.Custom,
                CustomFrom = from.AddDays(-1),
                CustomTo = to.AddDays(1)
            },
            ct);

        // Solape de intervalos semiabiertos: [a,b) choca con [c,d) si a<d y c<b.
        // Con esta forma, un check-in el mismo día que el check-out de otro no
        // es conflicto, que es justo lo que permite la mitad de celda.
        foreach (var booking in all.Where(b =>
                     b.UnitName == unitName &&
                     b.Status is not BookingStatus.Cancelled &&
                     b.CheckIn < to && from < b.CheckOut))
        {
            reasons.Add($"{booking.Code} · {booking.GuestName} ({booking.CheckIn:dd MMM}–{booking.CheckOut:dd MMM})");
        }

        foreach (var block in _blocks.Where(b =>
                     b.UnitName == unitName &&
                     b.Id != ignoreBlockId &&
                     b.From < to && from < b.To))
            reasons.Add($"{block.Kind.Label()} ({block.From:dd MMM}–{block.To:dd MMM})");

        foreach (var hold in _holds.Where(h =>
                     h.UnitName == unitName && !h.IsExpired(now) && h.From < to && from < h.To))
        {
            reasons.Add($"Retención web, {hold.MinutesLeft(now)} min");
        }

        return reasons;
    }

    // ───────────────────────── Comandos ─────────────────────────

    /// <summary>Crea un bloqueo manual. Devuelve null si choca con algo.</summary>
    public async Task<ManualBlock?> CreateBlockAsync(
        string unitName,
        DateOnly from,
        DateOnly to,
        BlockKind kind,
        string? note,
        CancellationToken ct = default,
        bool exportToIcal = true,
        string? createdBy = null)
    {
        if (to <= from)
            return null;

        var conflicts = await FindConflictsAsync(unitName, from, to, ct);
        if (conflicts.Count > 0)
            return null;

        var block = new ManualBlock
        {
            Id = Guid.NewGuid(),
            UnitName = unitName,
            From = from,
            To = to,
            Kind = kind,
            Note = note,
            CreatedOn = Today,
            CreatedBy = createdBy ?? "",
            ExportToIcal = exportToIcal
        };

        _blocks.Add(block);
        return block;
    }

    /// <summary>
    /// Crea el mismo bloqueo en una o varias unidades.
    /// </summary>
    /// <remarks>
    /// Es <b>todo o nada</b>: si alguna unidad choca, no se crea ninguna. Una
    /// fumigación de cuatro cabañas en la que entran tres y falla una deja el
    /// trabajo a medias sin que nadie se dé cuenta, y la cuarta se seguiría
    /// vendiendo. Por eso se comprueban todas antes de escribir ninguna.
    ///
    /// Vive aquí, con los datos, y no en la pantalla de Bloqueos manuales:
    /// el calendario crea bloqueos también, y la regla de todo-o-nada tiene
    /// que ser la misma vista desde donde se cree.
    /// </remarks>
    public async Task<BlockBatchResult> CreateBlocksAsync(
        IReadOnlyList<string> unitNames,
        DateOnly from,
        DateOnly to,
        BlockKind kind,
        string? note,
        bool exportToIcal,
        string createdBy,
        CancellationToken ct = default)
    {
        if (unitNames.Count == 0)
            return new BlockBatchResult([], ["Elige al menos una unidad."]);

        if (to <= from)
            return new BlockBatchResult([], ["El rango de fechas no es válido."]);

        var conflicts = new List<string>();

        foreach (var unitName in unitNames)
        {
            var reasons = await FindConflictsAsync(unitName, from, to, ct);

            // El nombre de la unidad delante: con varias seleccionadas,
            // "AUR-2026-0087 del 27 al 29" no dice en cuál está el problema.
            conflicts.AddRange(reasons.Select(r => $"{unitName} · {r}"));
        }

        if (conflicts.Count > 0)
            return new BlockBatchResult([], conflicts);

        var created = new List<ManualBlock>(unitNames.Count);

        foreach (var unitName in unitNames)
        {
            var block = await CreateBlockAsync(
                unitName, from, to, kind, note, ct, exportToIcal, createdBy);

            if (block is not null)
                created.Add(block);
        }

        return new BlockBatchResult(created, []);
    }

    /// <summary>
    /// Cambia fechas, motivo, nota o exportación de un bloqueo existente.
    /// Devuelve null si no existe, si el rango es inválido o si choca.
    /// </summary>
    /// <remarks>
    /// La unidad no se puede cambiar. Mover un bloqueo de unidad es, en la
    /// práctica, liberar una y bloquear otra: dos decisiones operativas
    /// distintas, y quien lo haga debería ver los conflictos de la unidad
    /// destino antes de soltar la de origen.
    /// </remarks>
    public async Task<ManualBlock?> UpdateBlockAsync(
        Guid id,
        DateOnly from,
        DateOnly to,
        BlockKind kind,
        string? note,
        bool exportToIcal,
        CancellationToken ct = default)
    {
        if (to <= from)
            return null;

        var index = _blocks.FindIndex(b => b.Id == id);
        if (index < 0)
            return null;

        var current = _blocks[index];

        var conflicts = await FindConflictsAsync(current.UnitName, from, to, ct, ignoreBlockId: id);
        if (conflicts.Count > 0)
            return null;

        var updated = current with
        {
            From = from,
            To = to,
            Kind = kind,
            Note = note,
            ExportToIcal = exportToIcal
        };

        _blocks[index] = updated;
        return updated;
    }

    /// <summary>
    /// Devuelve la unidad a la venta: borra el bloqueo o lo corta en hoy.
    /// </summary>
    /// <remarks>
    /// Las dos cosas son "liberar", y cuál toca depende de la fase:
    ///
    /// <list type="bullet">
    /// <item>Si todavía no ha empezado, se borra: nunca quitó nada de venta y
    /// dejar un bloqueo de cero noches sería basura en la tabla.</item>
    /// <item>Si está en curso, se <b>acorta</b> poniendo <c>To</c> en hoy. Las
    /// noches ya transcurridas pasaron de verdad fuera de venta y el KPI del
    /// mes tiene que seguir contándolas; borrarlas falsearía el inventario
    /// perdido. Con <c>To</c> exclusivo, <c>To = hoy</c> deja la unidad
    /// vendible esta misma noche, que es lo que pide recepción cuando la obra
    /// acaba antes de lo previsto.</item>
    /// <item>Si ya terminó, se borra: no hay nada que liberar y lo que se
    /// está pidiendo es quitar el registro.</item>
    /// </list>
    /// </remarks>
    public Task<bool> ReleaseBlockAsync(Guid id, CancellationToken ct = default)
    {
        var index = _blocks.FindIndex(b => b.Id == id);
        if (index < 0)
            return Task.FromResult(false);

        var block = _blocks[index];

        if (block.Phase(Today) is BlockPhase.InProgress && block.From < Today)
            _blocks[index] = block with { To = Today };
        else
            _blocks.RemoveAt(index);

        return Task.FromResult(true);
    }

    // ───────────────────────── Seed ─────────────────────────

    /// <summary>
    /// Bloqueos de prueba, colocados en huecos reales del calendario de reservas.
    /// </summary>
    /// <remarks>
    /// Hacen falta casos concretos — uno activo hoy para el punto rojo de
    /// mantenimiento, otro que cruce el borde izquierdo de la ventana para
    /// probar el recorte — así que no se sortean. Pero tampoco pueden ir en
    /// fechas fijas: el seed de reservas ocupa las unidades a su aire, y un
    /// bloqueo encima de una reserva pintaría dos barras superpuestas, que es
    /// justo lo que el calendario tiene que hacer imposible. Por eso cada uno
    /// se coloca buscando un hueco de verdad.
    /// </remarks>
    private static List<ManualBlock> BuildBlocks(
        IReadOnlyList<Unit> units,
        IReadOnlyList<Booking> taken,
        DateOnly today)
    {
        if (units.Count == 0)
            return [];

        var blocks = new List<ManualBlock>();

        bool IsFree(string unitName, DateOnly from, DateOnly to) =>
            !taken.Any(b =>
                b.UnitName == unitName &&
                b.Status is not BookingStatus.Cancelled &&
                b.CheckIn < to && from < b.CheckOut) &&
            !blocks.Any(b => b.UnitName == unitName && b.From < to && from < b.To);

        /// Coloca un bloqueo en la primera unidad y fecha libres, buscando a
        /// partir del desplazamiento pedido. Si no hay sitio, no inventa nada.
        void Place(
            int startOffset,
            int nights,
            BlockKind kind,
            string note,
            int daysCreatedAgo,
            string createdBy,
            bool exportToIcal = true)
        {
            for (var slide = 0; slide < 45; slide++)
            {
                var from = today.AddDays(startOffset + slide);
                var to = from.AddDays(nights);

                foreach (var unit in units)
                {
                    if (!IsFree(unit.Name, from, to))
                        continue;

                    blocks.Add(new ManualBlock
                    {
                        Id = Guid.NewGuid(),
                        UnitName = unit.Name,
                        From = from,
                        To = to,
                        Kind = kind,
                        Note = note,
                        CreatedOn = today.AddDays(-daysCreatedAgo),
                        CreatedBy = createdBy,
                        ExportToIcal = exportToIcal
                    });

                    return;
                }
            }
        }

        /// Igual que Place pero deslizando hacia atrás, para sembrar historial.
        /// Si slidease hacia delante acabaría pisando el presente y el bloqueo
        /// dejaría de estar finalizado, que es justo lo que se quiere probar.
        void PlaceInPast(
            int startOffset,
            int nights,
            BlockKind kind,
            string note,
            int daysCreatedAgo,
            string createdBy,
            bool exportToIcal = true)
        {
            for (var slide = 0; slide < 40; slide++)
            {
                var from = today.AddDays(startOffset - slide);
                var to = from.AddDays(nights);

                // Tiene que haber terminado de verdad: To exclusivo, así que
                // To == today ya cuenta como liberado.
                if (to > today)
                    continue;

                foreach (var unit in units)
                {
                    if (!IsFree(unit.Name, from, to))
                        continue;

                    blocks.Add(new ManualBlock
                    {
                        Id = Guid.NewGuid(),
                        UnitName = unit.Name,
                        From = from,
                        To = to,
                        Kind = kind,
                        Note = note,
                        CreatedOn = today.AddDays(-daysCreatedAgo),
                        CreatedBy = createdBy,
                        ExportToIcal = exportToIcal
                    });

                    return;
                }
            }
        }

        /// Coloca un bloqueo que cubra hoy sí o sí. No puede usar Place: al
        /// deslizar hacia delante dejaría de cubrirlo, y entonces el punto
        /// rojo de mantenimiento no se vería en la demo. Prueba rangos cada
        /// vez más cortos, todos conteniendo hoy.
        void PlaceCoveringToday(BlockKind kind, string note, int daysCreatedAgo, string createdBy)
        {
            (int Start, int Nights)[] candidates =
            [
                (-1, 4), (0, 3), (-2, 4), (0, 2), (-1, 2), (0, 1)
            ];

            foreach (var (start, nights) in candidates)
            {
                var from = today.AddDays(start);
                var to = from.AddDays(nights);

                foreach (var unit in units)
                {
                    if (!IsFree(unit.Name, from, to))
                        continue;

                    blocks.Add(new ManualBlock
                    {
                        Id = Guid.NewGuid(),
                        UnitName = unit.Name,
                        From = from,
                        To = to,
                        Kind = kind,
                        Note = note,
                        CreatedOn = today.AddDays(-daysCreatedAgo),
                        CreatedBy = createdBy,
                        ExportToIcal = true
                    });

                    return;
                }
            }
        }

        // Activo hoy: enciende el punto rojo de mantenimiento.
        PlaceCoveringToday(
            BlockKind.Maintenance,
            "Repintado de terraza y cambio de mosquiteros.",
            6,
            "Marco Ibarra");

        // Empieza antes de la ventana por defecto: prueba el recorte izquierdo.
        Place(-4, 5, BlockKind.Maintenance, "Fuga en el baño principal.", 9, "Marco Ibarra");

        // Interno y sin exportar: una cortesía no debe quitar disponibilidad
        // en Booking ni Airbnb, así que es el caso de "Solo interno".
        Place(4, 2, BlockKind.Internal, "Cortesía de prensa.", 2, "Lucía Herrera", exportToIcal: false);

        Place(9, 5, BlockKind.OwnerUse, "Estancia de los propietarios.", 20, "Daniel Ortega");

        Place(14, 2, BlockKind.DeepCleaning, "Lavado de alfombras y colchones.", 3, "Sofía Naranjo");

        // Varias noches y fuera de venta en todos los canales: una boda toma
        // la unidad entera.
        Place(21, 3, BlockKind.PrivateEvent, "Boda Rivas-Luna, terraza y suite.", 11, "Daniel Ortega");

        Place(40, 10, BlockKind.SeasonalClosure, "Cierre por temporada baja.", 25, "Daniel Ortega");

        // Historial, para que el filtro "Finalizados" tenga algo que enseñar.
        PlaceInPast(-6, 3, BlockKind.Maintenance, "Cambio de minisplit.", 14, "Marco Ibarra");

        return blocks;
    }

    /// <summary>
    /// Retenciones del motor web, también sobre huecos reales.
    /// </summary>
    /// <remarks>
    /// Caducan de verdad, así que se siembran relativas al reloj: al cargar la
    /// vista siempre quedan minutos, y si la pestaña se queda abierta se van
    /// soltando solas, que es lo que pasaría en producción.
    /// </remarks>
    private static List<AvailabilityHold> BuildHolds(
        IReadOnlyList<Unit> units,
        IReadOnlyList<Booking> taken,
        IReadOnlyList<ManualBlock> blocks,
        DateOnly today)
    {
        if (units.Count == 0)
            return [];

        var now = DateTime.Now;
        var holds = new List<AvailabilityHold>();

        bool IsFree(string unitName, DateOnly from, DateOnly to) =>
            !taken.Any(b =>
                b.UnitName == unitName &&
                b.Status is not BookingStatus.Cancelled &&
                b.CheckIn < to && from < b.CheckOut) &&
            !blocks.Any(b => b.UnitName == unitName && b.From < to && from < b.To) &&
            !holds.Any(h => h.UnitName == unitName && h.From < to && from < h.To);

        void Place(int startOffset, int nights, int minutesLeft, string hint)
        {
            for (var slide = 0; slide < 30; slide++)
            {
                var from = today.AddDays(startOffset + slide);
                var to = from.AddDays(nights);

                foreach (var unit in units)
                {
                    if (!IsFree(unit.Name, from, to))
                        continue;

                    holds.Add(new AvailabilityHold
                    {
                        Id = Guid.NewGuid(),
                        UnitName = unit.Name,
                        From = from,
                        To = to,
                        ExpiresAt = now.AddMinutes(minutesLeft),
                        GuestHint = hint
                    });

                    return;
                }
            }
        }

        Place(6, 3, 11, "a.mo…@gmail.com");

        // Esta queda en ámbar: menos de 5 minutos enciende el punto de aviso.
        Place(2, 2, 4, "J. Rivas");

        return holds;
    }
}
