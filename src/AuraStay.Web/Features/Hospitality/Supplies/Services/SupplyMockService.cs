using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Supplies.Models;

namespace AuraStay.Web.Features.Hospitality.Supplies.Services;

/// <summary>Inventario ligero por página. Cada cambio de saldo conserva su movimiento.</summary>
public sealed partial class SupplyMockService
{
    private readonly object _gate = new();
    private readonly List<SupplyItemCard> _items = [];
    private readonly List<SupplyMovementRow> _movements = [];
    private readonly List<SupplyPurchaseRow> _purchases = [];
    private readonly IReadOnlyList<string> _units;
    private readonly TimeProvider _clock;
    private DateTimeOffset Now => _clock.GetUtcNow();
    public SupplyMockService(IReadOnlyList<string>? units = null, TimeProvider? clock = null, SupplySnapshot? initialSnapshot = null)
    {
        _units = units ?? [];
        _clock = clock ?? TimeProvider.System;
        Seed();
        if (initialSnapshot is not null)
        {
            _items.Clear(); _items.AddRange(initialSnapshot.Items);
            _movements.Clear(); _movements.AddRange(initialSnapshot.Movements);
            _purchases.Clear(); _purchases.AddRange(initialSnapshot.Purchases);
        }
        SeedCountHistory();
    }
    public Task<SupplySnapshot> GetSnapshotAsync()
    {
        lock (_gate)
        {
            var today = DateOnly.FromDateTime(Now.ToLocalTime().Date);
            var items = _items.ToArray();
            var movements = _movements.OrderByDescending(x => x.At).ToArray();
            var purchases = _purchases.OrderByDescending(x => x.At).ToArray();
            return Task.FromResult(new SupplySnapshot(items, movements, SupplyRules.Kpis(items, movements, purchases, today)) { Purchases = purchases });
        }
    }
    public Task<string> GetNextSkuAsync()
    {
        lock (_gate)
        {
            var next = _items.Select(x => x.Sku.StartsWith("INS-") && int.TryParse(x.Sku[4..], out var n) ? n : 0).DefaultIfEmpty(0).Max() + 1;
            return Task.FromResult($"INS-{next:000}");
        }
    }
    public static string? ValidateItem(SupplyDraft draft) => SupplyRules.ValidateItem(draft);
    private static string Actor(string name) => SupplyRules.Actor(name);
    public Task<SupplyItemCard> SaveAsync(SupplyDraft draft, string staff)
    {
        lock (_gate)
        {
            if (ValidateItem(draft) is { } error) throw new InvalidOperationException(error);
            var actor = Actor(staff);
            var sku = SupplyRules.NormalizeSku(draft.Sku);
            if (_items.Any(x => x.Id != draft.Id && x.Sku.Equals(sku, StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Ya existe un insumo con ese SKU, incluso entre los inactivos.");
            var existing = draft.Id is { } id ? _items.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("El insumo ya no existe.") : null;
            if (existing is not null && SupplyRules.ValidateEdit(existing, draft, _movements.Any(x => x.ItemId == existing.Id)) is { } editError)
                throw new InvalidOperationException(editError);
            var item = new SupplyItemCard(existing?.Id ?? Guid.NewGuid(), InputSanitizer.Text(draft.Name, 120)!, sku, draft.Category, draft.Unit,
                draft.Location, draft.Stock, draft.Minimum, draft.UnitCost, InputSanitizer.Text(draft.Supplier, 120) ?? "", draft.Active, (existing?.Version ?? 0) + 1);
            var before = existing?.Stock ?? 0;
            if (item.Stock != before)
                _movements.Add(Movement(item, existing is null ? SupplyMovementKind.Entry : SupplyMovementKind.Count, before, item.Stock,
                    existing is null ? SupplyArea.Purchase : SupplyArea.Count, existing is null ? "Existencia inicial" : "Corrección desde edición del insumo", null, "", actor));
            if (existing is null) _items.Add(item); else _items[_items.FindIndex(x => x.Id == item.Id)] = item;
            return Task.FromResult(item);
        }
    }
    private static void CheckVersion(SupplyItemCard item, long version)
    {
        if (item.Version != version) throw new InvalidOperationException(SupplyRules.VersionConflict);
    }
    public static string? ValidateMovement(SupplyMovementDraft draft, SupplyItemCard? item) => SupplyRules.ValidateMovement(draft, item);
    public Task<SupplyItemCard> RegisterMovementAsync(SupplyMovementDraft draft, string staff)
    {
        lock (_gate)
        {
            var item = _items.FirstOrDefault(x => x.Id == draft.ItemId);
            if (ValidateMovement(draft, item) is { } error) throw new InvalidOperationException(error);
            CheckVersion(item!, draft.ExpectedVersion);
            var actor = Actor(staff);
            var destination = draft.Kind == SupplyMovementKind.Exit && draft.Area == SupplyArea.Units ? draft.DestinationUnit : null;
            if (!string.IsNullOrEmpty(destination) && !_units.Contains(destination)) throw new InvalidOperationException("Selecciona una unidad válida o deja el destino sin unidad específica.");
            var quantity = draft.Quantity!.Value;
            var after = SupplyRules.After(draft.Kind, item!.Stock, quantity);
            var area = SupplyRules.Area(draft);
            var updated = item! with { Stock = after, UnitCost = draft.Kind == SupplyMovementKind.Entry ? draft.PurchaseUnitCost : item.UnitCost, Version = item.Version + 1 };
            var movement = Movement(updated, draft.Kind, item.Stock, after, area, InputSanitizer.Text(draft.Reference, 160) ?? "Salida operativa", destination, InputSanitizer.Text(draft.Notes, 500) ?? "", actor);
            _movements.Add(movement);
            if (draft.Kind == SupplyMovementKind.Entry)
                _purchases.Add(new(Guid.NewGuid(), movement.Id, item.Id, movement.At, item.Name, item.Sku, item.Category, item.Unit,
                    quantity, item.UnitCost, draft.PurchaseUnitCost!.Value, draft.Payment, movement.Reference));
            _items[_items.FindIndex(x => x.Id == item.Id)] = updated;
            return Task.FromResult(updated);
        }
    }
    public Task SetActiveAsync(Guid id, long expectedVersion, bool active)
    {
        lock (_gate)
        {
            var index = _items.FindIndex(x => x.Id == id);
            if (index < 0) throw new InvalidOperationException("El insumo ya no existe.");
            CheckVersion(_items[index], expectedVersion);
            _items[index] = _items[index] with { Active = active, Version = expectedVersion + 1 };
            return Task.CompletedTask;
        }
    }
    private SupplyMovementRow Movement(SupplyItemCard item, SupplyMovementKind kind, decimal before, decimal after, SupplyArea area, string reference, string? unit, string notes, string staff, DateTimeOffset? at = null) =>
        new(Guid.NewGuid(), item.Id, at ?? Now, kind, item.Name, item.Sku, item.Unit, before, after, area, reference, unit, notes, staff);

    private void Seed()
    {
        (string Name, SupplyCategory Category, SupplyUnit Unit, SupplyLocation Location, decimal Final, decimal Minimum, decimal Cost, string Supplier)[] seed = [
            ("Café en grano 1 kg", SupplyCategory.Food, SupplyUnit.Kilogram, SupplyLocation.Kitchen, 3, 5, 280, "Tostador local"),
            ("Agua embotellada 500 ml", SupplyCategory.Food, SupplyUnit.Bottle, SupplyLocation.Kitchen, 18, 24, 8, "Distribuidora Sierra"),
            ("Jabón artesanal", SupplyCategory.Cleaning, SupplyUnit.Piece, SupplyLocation.General, 8, 15, 24, "Amenidades del Valle"),
            ("Shampoo amenidad", SupplyCategory.Cleaning, SupplyUnit.Piece, SupplyLocation.Cleaning, 0, 12, 12, "Amenidades del Valle"),
            ("Juego de toallas blancas", SupplyCategory.Linen, SupplyUnit.Package, SupplyLocation.General, 14, 6, 340, "Textiles del Centro"),
            ("Leña seca (carga)", SupplyCategory.Maintenance, SupplyUnit.Load, SupplyLocation.General, 6, 3, 180, "Proveedor local"),
            ("Detergente multiusos", SupplyCategory.Cleaning, SupplyUnit.Liter, SupplyLocation.Cleaning, 12.5m, 5, 42, "Limpieza Integral"),
            ("Foco LED cálido", SupplyCategory.Maintenance, SupplyUnit.Piece, SupplyLocation.Reception, 4, 4, 65, "Ferretería del Norte"),
            ("Vino tinto casa", SupplyCategory.Food, SupplyUnit.Bottle, SupplyLocation.Kitchen, 14, 6, 160, "Cava Regional"),
            ("Papel higiénico jumbo", SupplyCategory.Cleaning, SupplyUnit.Package, SupplyLocation.General, 10, 4, 210, "Distribuidora Sierra"),
            ("Desinfectante concentrado", SupplyCategory.Cleaning, SupplyUnit.Liter, SupplyLocation.Cleaning, 20, 8, 36, "Limpieza Integral"),
            ("Bolsas para residuos", SupplyCategory.Maintenance, SupplyUnit.Box, SupplyLocation.General, 7, 3, 85, "Proveedor local")];
        decimal[] opening = [5, 2, 12, 6, 16, 6, 7.5m, 2, 14, 10, 20, 7];
        for (var i = 0; i < seed.Length; i++)
        {
            var row = seed[i];
            var item = new SupplyItemCard(Guid.NewGuid(), row.Name, $"INS-{i + 1:000}", row.Category, row.Unit, row.Location, opening[i], row.Minimum, row.Cost, row.Supplier);
            _items.Add(item);
            _movements.Add(Movement(item, SupplyMovementKind.Entry, 0, item.Stock, SupplyArea.Purchase, "Saldo de apertura", null, "", "Recepción", Now.AddDays(-8)));
        }
        (int Index, SupplyMovementKind Kind, decimal Amount, SupplyArea Area, string Reference, string? Unit)[] recent = [
            (0, SupplyMovementKind.Exit, 2, SupplyArea.Kitchen, "Consumo barra", null),
            (1, SupplyMovementKind.Entry, 24, SupplyArea.Purchase, "Compra semanal · Nota #402", null),
            (1, SupplyMovementKind.Exit, 8, SupplyArea.Units, "Reposición de agua", _units.FirstOrDefault()),
            (2, SupplyMovementKind.Exit, 4, SupplyArea.Units, "Reposición de amenidades", _units.FirstOrDefault()),
            (4, SupplyMovementKind.Exit, 2, SupplyArea.Cleaning, "Cambio de blancos", null),
            (3, SupplyMovementKind.Exit, 6, SupplyArea.Units, "Preparación de unidades", null),
            (6, SupplyMovementKind.Entry, 5, SupplyArea.Purchase, "Proveedor local · Nota #405", null),
            (7, SupplyMovementKind.Entry, 2, SupplyArea.Purchase, "Reposición de focos", null)];
        var now = Now.ToLocalTime();
        var start = now.AddHours(-3); if (start.Date != now.Date) start = new DateTimeOffset(now.Date, now.Offset);
        for (var i = 0; i < recent.Length; i++)
        {
            var move = recent[i]; var item = _items[move.Index];
            var after = item.Stock + (move.Kind == SupplyMovementKind.Entry ? move.Amount : -move.Amount);
            _movements.Add(Movement(item, move.Kind, item.Stock, after, move.Area, move.Reference, move.Unit, "", i % 2 == 0 ? "Recepción" : "Gerencia", start.AddTicks((now - start).Ticks * (i + 1) / 9)));
            _items[move.Index] = item with { Stock = after, Version = item.Version + 1 };
            if (move.Kind == SupplyMovementKind.Entry)
            {
                var payment = move.Index == 1 ? SupplyPayment.Cash : move.Index == 6 ? SupplyPayment.Transfer : SupplyPayment.Card;
                var previous = move.Index == 1 ? 7m : move.Index == 6 ? 44m : 60m;
                var movement = _movements[^1];
                _purchases.Add(new(Guid.NewGuid(), movement.Id, item.Id, movement.At, item.Name, item.Sku, item.Category, item.Unit, move.Amount, previous, item.UnitCost!.Value, payment, move.Reference));
            }
        }
        // Compras históricas previas al saldo de apertura: no vuelven a sumar existencias.
        foreach (var (index, quantity, previous, payment, days) in new[] { (0, 5m, 260m, SupplyPayment.Transfer, 10), (4, 16m, 360m, SupplyPayment.Card, 20), (9, 10m, 210m, SupplyPayment.Cash, 35) })
        {
            var item = _items[index];
            _purchases.Add(new(Guid.NewGuid(), null, item.Id, Now.AddDays(-days), item.Name, item.Sku, item.Category, item.Unit, quantity, previous, item.UnitCost!.Value, payment, $"{item.Supplier} · Compra previa a apertura"));
        }
    }
}
