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
public sealed class SupplyService(
    IDbContextFactory<AppDbContext> dbFactory,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants,
    TimeProvider clock,
    SupplyAlertService alerts,
    ILogger<SupplyService> log)
{
    public async Task<SupplySnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var items = (await db.SupplyItems.AsNoTracking().Include(x => x.Category).Include(x => x.Subcategory).OrderBy(x => x.Name).ToListAsync(ct)).Select(ToCard).ToArray();

        var rows = await db.SupplyMovements
            .AsNoTracking()
            .OrderByDescending(x => x.AtUtc)
            .Select(x => new { Movement = x, Unit = x.Unit == null ? null : x.Unit.Name })
            .ToListAsync(ct);

        var movements = rows.Select(r => ToRow(r.Movement, r.Unit)).ToArray();
        var purchases = rows.Where(r => r.Movement.Payment.HasValue).Select(r => ToPurchase(r.Movement)).ToArray();
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        return new SupplySnapshot(items, movements, SupplyRules.Kpis(items, movements, purchases, today)) 
        {
            Purchases = purchases,
            Categories = await CategoryLookup.OptionsAsync(db, CategoryCatalog.Supplies, tenant.PropertyId, ct)
        };
    }

    /// <summary>
    /// El siguiente SKU <c>INS-…</c> de la propiedad.
    /// </summary>
    public async Task<string> GetNextSkuAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var skus = await db.SupplyItems.Where(x => x.Sku.StartsWith("INS-")).Select(x => x.Sku).ToListAsync(ct);
        var next = skus.Select(s => int.TryParse(s.AsSpan(4), out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
        return $"INS-{next:000}";
    }

    /// <summary>Las unidades activas, para el destino de una salida.</summary>
    public async Task<IReadOnlyList<string>> GetUnitsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Units
            .AsNoTracking()
            .Where(u => u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => u.Name)
            .ToListAsync(ct);
    }

    public async Task<SupplyItemCard> SaveAsync(SupplyDraft draft, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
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
            row = await db.SupplyItems.Include(x => x.Category).Include(x => x.Subcategory).FirstOrDefaultAsync(x => x.Id == draft.Id, ct)
                ?? throw new InvalidOperationException("El insumo ya no existe.");
            var hasMovements = await db.SupplyMovements.AnyAsync(x => x.SupplyItemId == row.Id, ct);
            if (SupplyRules.ValidateEdit(ToCard(row), draft, hasMovements) is { } editError)
                throw new InvalidOperationException(editError);
            before = row.Stock;
        }

        var category = await CategoryLookup.ResolveAsync(db, CategoryCatalog.Supplies, row.PropertyId, draft.CategoryId, draft.SubcategoryId, ct);

        row.Name = InputSanitizer.Text(draft.Name, 120)!;
        row.Sku = sku;
        row.CategoryId = category.Id;
        row.SubcategoryId = category.SubcategoryId;
        row.Measure = SupplyRules.ToStock(draft.Unit);
        row.Place = SupplyRules.ToStock(draft.Location);
        row.Stock = draft.Stock;
        row.Minimum = draft.Minimum;
        row.UnitCost = draft.UnitCost;
        row.Supplier = InputSanitizer.Text(draft.Supplier, 120) ?? "";
        row.IsActive = draft.Active;
        row.UpdatedAtUtc = now;
        row.Version++;

        if (row.Stock != before)
        {
            db.SupplyMovements.Add(Movement(row, category.Label, created ? StockMovementType.Entry : StockMovementType.Count, before, row.Stock,
                created ? StockArea.Purchase : StockArea.Count,
                created ? "Existencia inicial" : "Corrección desde edición del insumo", null, "", actor, now));
        }

        await SaveOrExplainAsync(db, $"guardar el insumo {sku}", ct);
        log.LogInformation("Insumo guardado: {Sku} · existencia {Before} → {After}.", sku, before, row.Stock);
        await alerts.CheckAsync([(row.Id, before)], ct);
        return ToCard(row, category);
    }

    public async Task<SupplyItemCard> RegisterMovementAsync(SupplyMovementDraft draft, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await RequireEditAsync();

        var row = await db.SupplyItems.Include(x => x.Category).Include(x => x.Subcategory).FirstOrDefaultAsync(x => x.Id == draft.ItemId, ct);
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

        var movement = Movement(row, card!.Category.Label, SupplyRules.ToStock(draft.Kind), before, after, SupplyRules.ToStock(SupplyRules.Area(draft)),
            InputSanitizer.Text(draft.Reference, 160) ?? "Salida operativa", unitId, InputSanitizer.Text(draft.Notes, 500) ?? "", actor, now);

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

        await SaveOrExplainAsync(db, $"registrar el movimiento de {row.Sku}", ct);
        log.LogInformation("Movimiento de insumo: {Sku} · {Type} · {Before} → {After}.", row.Sku, movement.Type, before, after);
        await alerts.CheckAsync([(row.Id, before)], ct);
        return ToCard(row);
    }

    public async Task SetActiveAsync(Guid id, long expectedVersion, bool active, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await RequireEditAsync();

        var row = await db.SupplyItems.FirstOrDefaultAsync(x => x.Id == id, ct)
            ?? throw new InvalidOperationException("El insumo ya no existe.");
        if (row.Version != expectedVersion) throw new InvalidOperationException(SupplyRules.VersionConflict);

        row.IsActive = active;
        row.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;
        row.Version++;

        await SaveOrExplainAsync(db, $"{(active ? "reactivar" : "desactivar")} el insumo {row.Sku}", ct);
        log.LogInformation("Insumo {Sku} {State}.", row.Sku, active ? "reactivado" : "desactivado");
    }

    private async Task RequireEditAsync()
    {
        var current = principal.Current;
        if (current is null || !(await grants.ForAsync(current)).Allows(ModuleAccess.Supplies, AccessLevel.Edit))
            throw new InvalidOperationException("Tu perfil permite ver el almacén, pero no registrar cambios.");
    }

    private (Guid? Id, string Name) Actor() => (session.Id, SupplyRules.Actor(session.FullName));

    private static E.SupplyMovement Movement(E.SupplyItem item, CategoryLabel category, StockMovementType type, decimal before, decimal after,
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
            ItemCategory = category.Name,
            ItemCategoryTone = category.Tone,
            ItemMeasure = item.Measure
        };

    private async Task SaveOrExplainAsync(AppDbContext db, string what, CancellationToken ct)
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

    private static SupplyItemCard ToCard(E.SupplyItem x) => ToCard(x, CategoryLookup.Tag(x.Category, x.Subcategory));

    private static SupplyItemCard ToCard(E.SupplyItem x, CategoryTag category) =>
        new(x.Id, x.Name, x.Sku, category, SupplyRules.ToView(x.Measure), SupplyRules.ToView(x.Place),
            x.Stock, x.Minimum, x.UnitCost, x.Supplier, x.IsActive, x.Version);

    private static SupplyMovementRow ToRow(E.SupplyMovement x, string? unit) =>
        new(x.Id, x.SupplyItemId, Utc(x.AtUtc), SupplyRules.ToView(x.Type), x.ItemName, x.ItemSku, SupplyRules.ToView(x.ItemMeasure),
            x.Before, x.After, SupplyRules.ToView(x.Area), x.Reference, unit, x.Notes, x.StaffName);

    private static SupplyPurchaseRow ToPurchase(E.SupplyMovement x) =>
        new(x.Id, x.Id, x.SupplyItemId, Utc(x.AtUtc), x.ItemName, x.ItemSku, new CategoryLabel(x.ItemCategory, x.ItemCategoryTone), SupplyRules.ToView(x.ItemMeasure),
            x.After - x.Before, x.PreviousUnitCost, x.PurchaseUnitCost!.Value, SupplyRules.ToView(x.Payment!.Value), x.Reference);
}
