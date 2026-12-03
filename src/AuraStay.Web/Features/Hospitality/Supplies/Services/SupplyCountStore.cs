using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Supplies.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Supplies.Services;

/// <summary>
/// Conteos físicos de bodega en <c>ops.SupplyCounts</c>, con sus ajustes.
/// </summary>
/// <remarks>
/// <para>
/// <b>Sustituye a <c>SupplyMockService.ApplyCountAsync</c></b> con el mismo
/// borrador (<see cref="SupplyCountDraft"/>) y el mismo historial
/// (<see cref="SupplyCountHistoryRow"/>).
/// </para>
/// <para>
/// <b>Un lote, un <c>SaveChanges</c>.</b> Cabecera, partidas, movimientos de
/// ajuste y existencias se confirman o se revierten juntos. Llamar en bucle al
/// registro unitario de movimientos dejaría medio conteo aplicado al primer
/// fallo.
/// </para>
/// <para>
/// <b>El formulario no es autoridad.</b> Del borrador se toma qué insumos se
/// contaron, cuánto, por qué, la versión que tenía la pantalla y quién se
/// declara responsable. El saldo, el costo, el nombre y la ubicación se
/// releen de la fila.
/// </para>
/// </remarks>
public sealed class SupplyCountStore(AppDbContext db, TimeProvider clock, ILogger<SupplyCountStore> log)
{
    public const string Prefix = "CNT-";
    public const int HistorySize = 50;
    private const int CodeAttempts = 4;
    private static readonly int[] Duplicate = [2601, 2627];

    /// <summary>Los conteos más recientes, con sus partidas.</summary>
    public async Task<IReadOnlyList<SupplyCountHistoryRow>> GetHistoryAsync(Guid propertyId, CancellationToken ct = default)
    {
        var rows = await Counts(propertyId).AsNoTracking()
            .Include(c => c.Lines)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(HistorySize)
            .AsSplitQuery()
            .ToListAsync(ct);

        return [.. rows.Select(ToRow)];
    }

    /// <summary>Quienes pueden declararse responsables de un conteo: el personal activo.</summary>
    public async Task<IReadOnlyList<SupplyCountStaff>> GetStaffAsync(Guid propertyId, CancellationToken ct = default)
    {
        var users = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId && u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName })
            .ToListAsync(ct);

        // A texto aquí y no en SQL, que lo devolvería en mayúsculas.
        return [.. users.Select(u => new SupplyCountStaff(u.Id.ToString(), u.FullName))];
    }

    /// <summary>
    /// Aplica un conteo: audita lo revisado y ajusta solo lo que no cuadró.
    /// </summary>
    /// <param name="recordedBy">El usuario de la sesión. Nunca uno elegido en pantalla.</param>
    /// <remarks>
    /// El PIN de mostrador no se guarda ni se verifica: no hay todavía un
    /// directorio con PIN contra el que comprobarlo. El responsable queda como
    /// declarado y quien registra, como comprobado.
    /// </remarks>
    public async Task<SupplyCountHistoryRow> ApplyAsync(Guid propertyId, SupplyCountDraft draft, SupplyCountStaff recordedBy,
        CancellationToken ct = default)
    {
        draft.CounterPin = "";

        if (await ByCommandAsync(propertyId, draft.CommandId, ct) is { } repeated) return repeated;

        var captured = draft.Captured;

        if (captured.Count == 0)
            throw new InvalidOperationException("Captura al menos un insumo. Los campos vacíos no se modifican.");

        if (captured.Select(x => x.Item.Id).Distinct().Count() != captured.Count)
            throw new InvalidOperationException("El conteo contiene insumos repetidos.");

        var recorderId = Guid.TryParse(recordedBy.Id, out var r) && r != Guid.Empty
            ? r
            : throw new InvalidOperationException("No hay un usuario de sesión válido para registrar el conteo.");

        var staff = await GetStaffAsync(propertyId, ct);
        var counter = staff.FirstOrDefault(s => s.Id == draft.CounterId)
            ?? throw new InvalidOperationException("Selecciona un responsable válido para el conteo.");

        for (var attempt = 1; ; attempt++)
        {
            var ids = captured.Select(x => x.Item.Id).ToArray();
            var items = await db.SupplyItems.IgnoreQueryFilters()
                .Where(i => i.PropertyId == propertyId && ids.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, ct);

            var now = clock.GetUtcNow().UtcDateTime;
            var codes = await Counts(propertyId).AsNoTracking().Select(c => c.Code).ToListAsync(ct);
            var count = new E.SupplyCount
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                Code = NextCode(codes),
                CommandId = draft.CommandId,
                Blind = draft.Blind || draft.WasBlind,
                CounterUserId = Guid.Parse(counter.Id),
                CounterName = SupplyRules.Actor(counter.Name),
                RecordedByUserId = recorderId,
                RecordedByName = SupplyRules.Actor(recordedBy.Name),
                CreatedAtUtc = now
            };

            // Se valida todo antes de tocar una existencia.
            foreach (var entry in captured)
            {
                var item = items.GetValueOrDefault(entry.Item.Id)
                    ?? throw new InvalidOperationException($"El insumo {entry.Item.Sku} ya no existe.");

                var line = Line(item, entry);

                if (item.Version != entry.Item.Version)
                    throw new InvalidOperationException($"{item.Name}: {SupplyRules.VersionConflict}");

                var countLine = new E.SupplyCountLine
                {
                    Id = Guid.CreateVersion7(),
                    PropertyId = propertyId,
                    SupplyCountId = count.Id,
                    SupplyItemId = item.Id,
                    ItemName = item.Name,
                    ItemSku = item.Sku,
                    ItemMeasure = item.Measure,
                    ItemPlace = item.Place,
                    SystemStock = item.Stock,
                    Counted = line.Counted,
                    UnitCost = item.UnitCost,
                    Reason = line.Reason
                };

                if (line.Counted != item.Stock)
                {
                    var movement = new E.SupplyMovement
                    {
                        Id = Guid.CreateVersion7(),
                        PropertyId = propertyId,
                        SupplyItemId = item.Id,
                        Type = StockMovementType.Count,
                        AtUtc = now,
                        Before = item.Stock,
                        After = line.Counted,
                        Area = StockArea.Count,
                        Reference = count.Code,
                        Notes = line.Reason,
                        StaffUserId = count.CounterUserId,
                        StaffName = count.CounterName,
                        ItemName = item.Name,
                        ItemSku = item.Sku,
                        ItemCategory = item.Category,
                        ItemMeasure = item.Measure
                    };

                    db.SupplyMovements.Add(movement);
                    countLine.SupplyMovementId = movement.Id;

                    item.Stock = line.Counted;
                    item.UpdatedAtUtc = now;
                    item.Version++;
                }

                count.Lines.Add(countLine);
            }

            db.SupplyCounts.Add(count);

            try
            {
                await db.SaveChangesAsync(ct);

                log.LogInformation("Conteo {Code}: {Reviewed} partidas revisadas, {Adjusted} ajustadas.",
                    count.Code, count.Lines.Count, count.Lines.Count(l => l.SupplyMovementId != null));

                return ToRow(count);
            }
            catch (DbUpdateConcurrencyException ex)
            {
                db.ChangeTracker.Clear();
                log.LogWarning(ex, "Conteo cruzado con otro movimiento de insumos.");

                return await ByCommandAsync(propertyId, draft.CommandId, ct)
                    ?? throw new InvalidOperationException(SupplyRules.VersionConflict);
            }
            catch (DbUpdateException ex) when (IsDuplicate(ex))
            {
                db.ChangeTracker.Clear();

                if (await ByCommandAsync(propertyId, draft.CommandId, ct) is { } winner) return winner;

                if (attempt >= CodeAttempts) throw new InvalidOperationException("No se pudo registrar el conteo. Inténtalo de nuevo.");

                log.LogWarning("Folio de conteo repetido en la propiedad {PropertyId}; reintento {Attempt}.", propertyId, attempt);
            }
        }
    }

    // ──────────────────────────────── reglas ────────────────────────────────

    /// <summary>
    /// Una partida capturada, validada contra la fila y no contra la tarjeta del formulario.
    /// </summary>
    /// <remarks>
    /// Mismas reglas que la vista previa: activo, entre 0 y un millón, hasta
    /// tres decimales y solo en kg y litros, y motivo cuando no cuadra.
    /// </remarks>
    public static (decimal Counted, string Reason) Line(E.SupplyItem item, SupplyCountLineDraft entry)
    {
        if (!item.IsActive) throw new InvalidOperationException($"{item.Name} está inactivo. Reabre el conteo.");

        var quantity = entry.Counted ?? throw new InvalidOperationException($"{item.Name}: captura la cantidad.");
        var fractional = SupplyRules.IsFractional(SupplyRules.ToView(item.Measure));

        if (quantity < 0 || quantity > SupplyRules.MaxAmount || decimal.Round(quantity, 3) != quantity
            || (!fractional && decimal.Truncate(quantity) != quantity))
            throw new InvalidOperationException($"{item.Name}: usa una cantidad entre 0 y 1,000,000; solo litros y kg admiten hasta tres decimales.");

        if (entry.Reason.Length > 500)
            throw new InvalidOperationException($"{item.Name}: la observación admite hasta 500 caracteres.");

        var reason = InputSanitizer.Text(entry.Reason, 500) ?? "";

        if (item.Stock != quantity && string.IsNullOrWhiteSpace(reason))
            throw new InvalidOperationException($"{item.Name}: indica el motivo de la diferencia.");

        return (quantity, reason);
    }

    /// <summary>El folio siguiente: cuenta desde el mayor, no desde cuántos hay.</summary>
    public static string NextCode(IEnumerable<string> existing) =>
        $"{Prefix}{existing.Where(c => c.StartsWith(Prefix, StringComparison.Ordinal))
            .Select(c => int.TryParse(c.AsSpan(Prefix.Length), out var n) ? n : 0)
            .DefaultIfEmpty(0).Max() + 1:0000}";

    // ──────────────────────────────── interno ────────────────────────────────

    private IQueryable<E.SupplyCount> Counts(Guid propertyId) =>
        db.SupplyCounts.IgnoreQueryFilters().Where(c => c.PropertyId == propertyId);

    private async Task<SupplyCountHistoryRow?> ByCommandAsync(Guid propertyId, Guid command, CancellationToken ct)
    {
        var row = await Counts(propertyId).AsNoTracking().Include(c => c.Lines)
            .FirstOrDefaultAsync(c => c.CommandId == command, ct);

        return row is null ? null : ToRow(row);
    }

    private SupplyCountHistoryRow ToRow(E.SupplyCount c) =>
        new(c.Id, c.CommandId, c.Code,
            TimeZoneInfo.ConvertTime(new DateTimeOffset(DateTime.SpecifyKind(c.CreatedAtUtc, DateTimeKind.Utc)), clock.LocalTimeZone),
            new SupplyCountStaff(c.CounterUserId.ToString(), c.CounterName),
            new SupplyCountStaff(c.RecordedByUserId.ToString(), c.RecordedByName),
            c.Blind,
            [.. c.Lines.OrderBy(l => l.ItemName).Select(l => new SupplyCountLineRow(l.SupplyItemId, l.ItemName, l.ItemSku,
                SupplyRules.ToView(l.ItemMeasure), SupplyRules.ToView(l.ItemPlace), l.SystemStock, l.Counted, l.UnitCost, l.Reason))]);

    private static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is SqlException sql && Duplicate.Contains(sql.Number);
}
