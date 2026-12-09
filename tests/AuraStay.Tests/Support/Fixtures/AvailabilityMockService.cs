using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;

using AuraStay.Web.Features.Hospitality.Availability.Services;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>
/// Monta el tape chart y guarda lo que es propio de esta vista: los bloqueos
/// manuales y las retenciones del motor de reservas.
/// </summary>
public sealed class AvailabilityMockService
{
    private readonly BookingMockService _bookings;
    private readonly List<ManualBlock> _blocks;
    private readonly List<AvailabilityHold> _holds;

    public AvailabilityMockService(BookingMockService bookings)
    {
        _bookings = bookings;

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

    /// <summary>
    /// Todo lo que la vista pinta para una ventana: columnas de día con su
    /// ocupación, filas de unidad con sus barras colocadas, y el resumen.
    /// </summary>
    public async Task<TapeChartData> BuildChartAsync(
        AvailabilityFilter filter,
        CancellationToken ct = default)
    {
        var inWindow = await _bookings.QueryAsync(
            new BookingFilter
            {
                Preset = DateRangePreset.Custom,
                CustomFrom = filter.Anchor,
                CustomTo = filter.LastDay
            },
            ct);

        var live = inWindow.Where(b => b.Status is not BookingStatus.Cancelled).ToList();

        return TapeChartBuilder.Build(filter, Units, live, _blocks, _holds, Today, DateTime.Now);
    }

    public ManualBlock? FindBlock(Guid id) => _blocks.FirstOrDefault(b => b.Id == id);

    /// <summary>
    /// Todos los bloqueos, sin filtrar ni ordenar.
    /// </summary>
    public IReadOnlyList<ManualBlock> Blocks => _blocks;

    public AvailabilityHold? FindHold(Guid id) => _holds.FirstOrDefault(h => h.Id == id);

    /// <summary>
    /// Qué estorba para vender [from, to) en una unidad. Lista vacía = se puede.
    /// </summary>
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

    /// <summary>
    /// Bloqueos de prueba, colocados en huecos reales del calendario de reservas.
    /// </summary>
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

        PlaceCoveringToday(
            BlockKind.Maintenance,
            "Repintado de terraza y cambio de mosquiteros.",
            6,
            "Marco Ibarra");

        Place(-4, 5, BlockKind.Maintenance, "Fuga en el baño principal.", 9, "Marco Ibarra");

        Place(4, 2, BlockKind.Internal, "Cortesía de prensa.", 2, "Lucía Herrera", exportToIcal: false);

        Place(9, 5, BlockKind.OwnerUse, "Estancia de los propietarios.", 20, "Daniel Ortega");

        Place(14, 2, BlockKind.DeepCleaning, "Lavado de alfombras y colchones.", 3, "Sofía Naranjo");

        Place(21, 3, BlockKind.PrivateEvent, "Boda Rivas-Luna, terraza y suite.", 11, "Daniel Ortega");

        Place(40, 10, BlockKind.SeasonalClosure, "Cierre por temporada baja.", 25, "Daniel Ortega");

        PlaceInPast(-6, 3, BlockKind.Maintenance, "Cambio de minisplit.", 14, "Marco Ibarra");

        return blocks;
    }

    /// <summary>
    /// Retenciones del motor web, también sobre huecos reales.
    /// </summary>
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

        Place(2, 2, 4, "J. Rivas");

        return holds;
    }
}
