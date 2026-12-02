using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Supplies.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Supplies.Services;

/// <summary>
/// Insumos y almacén contra SQL Server (<c>ops.SupplyItems</c> y
/// <c>ops.SupplyMovements</c>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Misma superficie que <see cref="SupplyMockService"/>, sin el nombre de
/// quien registra.</b> El mock lo recibía como texto; aquí sale de la sesión,
/// con su id, y el cliente no puede firmar por otro.
/// </para>
/// <para>
/// <b>Una compra es una entrada con pago.</b> No hay tabla de compras: la
/// pestaña «Compras y costos» proyecta las entradas que llevan costo y forma
/// de pago. Así el gasto tiene una sola fuente y no puede sumar distinto en
/// dos sitios.
/// </para>
/// <para>
/// <b>Todo cambio de saldo es una sola transacción</b>: movimiento,
/// existencia, costo de referencia y compra van en el mismo
/// <c>SaveChanges</c>. El contador <see cref="E.SupplyItem.Version"/> es
/// token de concurrencia: si dos personas registran a la vez sobre el mismo
/// insumo, la segunda falla y relee. Lo mismo pasa al repetir un comando ya
/// aplicado, así que un doble clic no duplica stock ni gasto.
/// </para>
/// <para>
/// <b>Las reglas no están aquí</b> sino en <see cref="SupplyRules"/>, y se
/// evalúan contra la fila recién leída, nunca contra el saldo que trae el
/// formulario.
/// </para>
/// <para>
/// <b>Escribir pide <c>units:edit</c>.</b> La política de la página solo deja
/// entrar a verla.
/// </para>
/// </remarks>
public sealed class SupplyService(
    AppDbContext db,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants,
    TimeProvider clock,
    ILogger<SupplyService> log)
{
    // ──────────────────────────────── lectura ────────────────────────────────

    public async Task<SupplySnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        var items = (await db.SupplyItems.AsNoTracking().OrderBy(x => x.Name).ToListAsync(ct)).Select(ToCard).ToArray();

        var rows = await db.SupplyMovements
            .AsNoTracking()
            .OrderByDescending(x => x.AtUtc)
            .Select(x => new { Movement = x, Unit = x.Unit == null ? null : x.Unit.Name })
            .ToListAsync(ct);

        var movements = rows.Select(r => ToRow(r.Movement, r.Unit)).ToArray();
        var purchases = rows.Where(r => r.Movement.Payment.HasValue).Select(r => ToPurchase(r.Movement)).ToArray();
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        return new SupplySnapshot(items, movements, SupplyRules.Kpis(items, movements, purchases, today)) { Purchases = purchases };
    }

    /// <summary>
    /// El siguiente SKU <c>INS-…</c> de la propiedad.
    /// </summary>
    /// <remarks>
    /// Solo una sugerencia. Si dos personas dan de alta a la vez, el índice
    /// único hace fallar a la segunda y se le pide repetir.
    /// </remarks>
    public async Task<string> GetNextSkuAsync(CancellationToken ct = default)
    {
        var skus = await db.SupplyItems.Where(x => x.Sku.StartsWith("INS-")).Select(x => x.Sku).ToListAsync(ct);
        var next = skus.Select(s => int.TryParse(s.AsSpan(4), out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
        return $"INS-{next:000}";
    }

    /// <summary>Las unidades activas, para el destino de una salida.</summary>
    public async Task<IReadOnlyList<string>> GetUnitsAsync(CancellationToken ct = default) =>
        await db.Units
            .AsNoTracking()
            .Where(u => u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => u.Name)
            .ToListAsync(ct);

    // ──────────────────────────────── escritura ──────────────────────────────

    public async Task<SupplyItemCard> SaveAsync(SupplyDraft draft, CancellationToken ct = default)
    {
        await RequireEditAsync();
        if (SupplyRules.ValidateItem(draft) is { } error) throw new InvalidOperationException(error);

        var actor = Actor();
        var sku = SupplyRules.NormalizeSku(draft.Sku);
        if (await db.SupplyItems.AnyAsync(x => x.Id != draft.Id && x.Sku == sku, ct))
            throw new InvalidOperationException("Ya existe un insumo con ese SKU, incluso entre los inactivos.");

        var now = clock.GetUtcNow().UtcDateTime;
        E.SupplyItem row;
        decimal before;
        var created = draft.Id is null;

        if (created)
        {
            row = new E.SupplyItem
            {
                Id = Guid.CreateVersion7(),
                PropertyId = tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa en la sesión."),
                CreatedAtUtc = now,
                Version = 0
            };
            db.SupplyItems.Add(row);
            before = 0;
        }
        else
        {
            row = await db.SupplyItems.FirstOrDefaultAsync(x => x.Id == draft.Id, ct)
                ?? throw new InvalidOperationException("El insumo ya no existe.");
            var hasMovements = await db.SupplyMovements.AnyAsync(x => x.SupplyItemId == row.Id, ct);
            if (SupplyRules.ValidateEdit(ToCard(row), draft, hasMovements) is { } editError)
                throw new InvalidOperationException(editError);
            before = row.Stock;
        }

        row.Name = InputSanitizer.Text(draft.Name, 120)!;
        row.Sku = sku;
        row.Category = SupplyRules.ToStock(draft.Category);
        row.Measure = SupplyRules.ToStock(draft.Unit);
        row.Place = SupplyRules.ToStock(draft.Location);
        row.Stock = draft.Stock;
        row.Minimum = draft.Minimum;
        row.UnitCost = draft.UnitCost;
        row.Supplier = InputSanitizer.Text(draft.Supplier, 120) ?? "";
        row.IsActive = draft.Active;
        row.UpdatedAtUtc = now;
        row.Version++;

        // El saldo no cambia sin dejar huella: el alta con existencia abre con
        // una entrada (que no es compra) y corregirlo al editar es un ajuste.
        if (row.Stock != before)
        {
            db.SupplyMovements.Add(Movement(row, created ? StockMovementType.Entry : StockMovementType.Count, before, row.Stock,
                created ? StockArea.Purchase : StockArea.Count,
                created ? "Existencia inicial" : "Corrección desde edición del insumo", null, "", actor, now));
        }

        await SaveOrExplainAsync($"guardar el insumo {sku}", ct);
        log.LogInformation("Insumo guardado: {Sku} · existencia {Before} → {After}.", sku, before, row.Stock);
        return ToCard(row);
    }

    public async Task<SupplyItemCard> RegisterMovementAsync(SupplyMovementDraft draft, CancellationToken ct = default)
    {
        await RequireEditAsync();

        var row = await db.SupplyItems.FirstOrDefaultAsync(x => x.Id == draft.ItemId, ct);
        var card = row is null ? null : ToCard(row);
        if (SupplyRules.ValidateMovement(draft, card) is { } error) throw new InvalidOperationException(error);
        if (row!.Version != draft.ExpectedVersion) throw new InvalidOperationException(SupplyRules.VersionConflict);

        var actor = Actor();
        Guid? unitId = null;
        if (draft.Kind == SupplyMovementKind.Exit && draft.Area == SupplyArea.Units && !string.IsNullOrEmpty(draft.DestinationUnit))
        {
            unitId = await db.Units
                .Where(u => u.Status == UnitStatus.Active && u.Name == draft.DestinationUnit)
                .Select(u => (Guid?)u.Id)
                .FirstOrDefaultAsync(ct)
                ?? throw new InvalidOperationException("Selecciona una unidad válida o deja el destino sin unidad específica.");
        }

        var quantity = draft.Quantity!.Value;
        var before = row.Stock;
        var after = SupplyRules.After(draft.Kind, before, quantity);
        var now = clock.GetUtcNow().UtcDateTime;

        var movement = Movement(row, SupplyRules.ToStock(draft.Kind), before, after, SupplyRules.ToStock(SupplyRules.Area(draft)),
            InputSanitizer.Text(draft.Reference, 160) ?? "Salida operativa", unitId, InputSanitizer.Text(draft.Notes, 500) ?? "", actor, now);

        // Una entrada es siempre compra: guarda el costo que tenía el insumo
        // antes, leído de la fila y no del formulario, y pasa a ser el nuevo
        // costo de referencia. Una cortesía también, a cero.
        if (draft.Kind == SupplyMovementKind.Entry)
        {
            movement.PurchaseUnitCost = draft.PurchaseUnitCost!.Value;
            movement.PreviousUnitCost = row.UnitCost;
            movement.Payment = SupplyRules.ToStock(draft.Payment);
            row.UnitCost = draft.PurchaseUnitCost.Value;
        }

        row.Stock = after;
        row.UpdatedAtUtc = now;
        row.Version++;
        db.SupplyMovements.Add(movement);

        await SaveOrExplainAsync($"registrar el movimiento de {row.Sku}", ct);
        log.LogInformation("Movimiento de insumo: {Sku} · {Type} · {Before} → {After}.", row.Sku, movement.Type, before, after);
        return ToCard(row);
    }

    public async Task SetActiveAsync(Guid id, long expectedVersion, bool active, CancellationToken ct = default)
    {
        await RequireEditAsync();

        var row = await db.SupplyItems.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("El insumo ya no existe.");
        if (row.Version != expectedVersion) throw new InvalidOperationException(SupplyRules.VersionConflict);

        row.IsActive = active;
        row.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        row.Version++;

        await SaveOrExplainAsync($"{(active ? "reactivar" : "desactivar")} el insumo {row.Sku}", ct);
        log.LogInformation("Insumo {Sku} {State}.", row.Sku, active ? "reactivado" : "desactivado");
    }

    // ──────────────────────────────── internos ───────────────────────────────

    private async Task RequireEditAsync()
    {
        var current = principal.Current;
        if (current is null || !(await grants.ForAsync(current)).Allows(ModuleAccess.Units, AccessLevel.Edit))
            throw new InvalidOperationException("Tu perfil permite ver el almacén, pero no registrar cambios.");
    }

    private (Guid? Id, string Name) Actor() => (session.Id, SupplyRules.Actor(session.FullName));

    private static E.SupplyMovement Movement(E.SupplyItem item, StockMovementType type, decimal before, decimal after,
        StockArea area, string reference, Guid? unitId, string notes, (Guid? Id, string Name) actor, DateTime at) => new()
        {
            Id = Guid.CreateVersion7(),
            PropertyId = item.PropertyId,
            SupplyItemId = item.Id,
            Type = type,
            AtUtc = at,
            Before = before,
            After = after,
            Area = area,
            UnitId = unitId,
            Reference = reference,
            Notes = notes,
            StaffUserId = actor.Id,
            StaffName = actor.Name,
            ItemName = item.Name,
            ItemSku = item.Sku,
            ItemCategory = item.Category,
            ItemMeasure = item.Measure
        };

    private async Task SaveOrExplainAsync(string what, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            log.LogWarning(ex, "Conflicto de versión al {What}.", what);
            db.ChangeTracker.Clear();
            throw new InvalidOperationException(SupplyRules.VersionConflict);
        }
        catch (DbUpdateException ex)
        {
            log.LogWarning(ex, "No se pudo {What}.", what);
            db.ChangeTracker.Clear();
            throw new InvalidOperationException($"No se pudo {what}. Inténtalo de nuevo.");
        }
    }

    private static DateTimeOffset Utc(DateTime value) => new(DateTime.SpecifyKind(value, DateTimeKind.Utc));

    private static SupplyItemCard ToCard(E.SupplyItem x) =>
        new(x.Id, x.Name, x.Sku, SupplyRules.ToView(x.Category), SupplyRules.ToView(x.Measure), SupplyRules.ToView(x.Place),
            x.Stock, x.Minimum, x.UnitCost, x.Supplier, x.IsActive, x.Version);

    private static SupplyMovementRow ToRow(E.SupplyMovement x, string? unit) =>
        new(x.Id, x.SupplyItemId, Utc(x.AtUtc), SupplyRules.ToView(x.Type), x.ItemName, x.ItemSku, SupplyRules.ToView(x.ItemMeasure),
            x.Before, x.After, SupplyRules.ToView(x.Area), x.Reference, unit, x.Notes, x.StaffName);

    private static SupplyPurchaseRow ToPurchase(E.SupplyMovement x) =>
        new(x.Id, x.Id, x.SupplyItemId, Utc(x.AtUtc), x.ItemName, x.ItemSku, SupplyRules.ToView(x.ItemCategory), SupplyRules.ToView(x.ItemMeasure),
            x.After - x.Before, x.PreviousUnitCost, x.PurchaseUnitCost!.Value, SupplyRules.ToView(x.Payment!.Value), x.Reference);
}
