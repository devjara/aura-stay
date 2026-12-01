using System.Text.RegularExpressions;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Supplies.Models;

namespace AuraStay.Web.Features.Hospitality.Supplies.Services;

/// <summary>Inventario ligero por página. Cada cambio de saldo conserva su movimiento.</summary>
public sealed class SupplyMockService
{
    private readonly object _gate = new();
    private readonly List<SupplyItemCard> _items = [];
    private readonly List<SupplyMovementRow> _movements = [];
    private readonly List<SupplyPurchaseRow> _purchases = [];
    private readonly IReadOnlyList<string> _units;
    private readonly TimeProvider _clock;
    private DateTimeOffset Now => _clock.GetUtcNow();
    public SupplyMockService(IReadOnlyList<string>? units = null, TimeProvider? clock = null)
    {
        _units = units ?? [];
        _clock = clock ?? TimeProvider.System;
        Seed();
    }
    public Task<SupplySnapshot> GetSnapshotAsync()
    {
        lock (_gate)
        {
            var today = Now.ToLocalTime().Date;
            var movements = _movements.Where(x => x.At.LocalDateTime.Date == today).ToArray();
            var month = _purchases.Where(x => new SupplyPurchaseFilter().Matches(x, DateOnly.FromDateTime(today))).ToArray();
            return Task.FromResult(new SupplySnapshot(_items.ToArray(), _movements.OrderByDescending(x => x.At).ToArray(),
                new(_items.Count(x => x.Active), _items.Count(x => x.Active && x.Low), _items.Count(x => x.Active && x.Exhausted),
                    movements.Count(x => x.Kind == SupplyMovementKind.Entry), movements.Count(x => x.Kind == SupplyMovementKind.Exit), movements.Count(x => x.Kind == SupplyMovementKind.Count))
                {
                    WarehouseValue = _items.Where(x => x.Active).Sum(x => x.Stock * (x.UnitCost ?? 0)),
                    MonthlySpend = month.Sum(x => x.Total), MonthlyCash = month.Where(x => x.Payment == SupplyPayment.Cash).Sum(x => x.Total),
                    MonthlyBank = month.Where(x => x.Payment is SupplyPayment.Transfer or SupplyPayment.Card).Sum(x => x.Total),
                    MonthlyIncreases = month.Count(x => x.Increased)
                }) { Purchases = _purchases.OrderByDescending(x => x.At).ToArray() });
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
    public static string? ValidateItem(SupplyDraft draft)
    {
        if (string.IsNullOrWhiteSpace(InputSanitizer.Text(draft.Name)) || draft.Name.Length > 120) return "Escribe un nombre de hasta 120 caracteres.";
        if (!Regex.IsMatch(draft.Sku.Trim().ToUpperInvariant(), "^[A-Z0-9][A-Z0-9_-]{1,29}$")) return "El SKU admite de 2 a 30 letras, números, guiones o guiones bajos.";
        if (!Enum.IsDefined(draft.Category) || !Enum.IsDefined(draft.Unit) || !Enum.IsDefined(draft.Location)) return "Selecciona categoría, unidad y ubicación válidas.";
        if (!ValidAmount(draft.Stock) || !ValidAmount(draft.Minimum)) return "Existencia y mínimo deben estar entre 0 y 1,000,000, con hasta tres decimales.";
        if (!IsFractional(draft.Unit) && (decimal.Truncate(draft.Stock) != draft.Stock || decimal.Truncate(draft.Minimum) != draft.Minimum)) return "Esta unidad de medida requiere cantidades enteras.";
        if (draft.UnitCost is { } cost && (cost < 0 || cost > 1000000 || decimal.Round(cost, 2) != cost)) return "El costo admite un importe no negativo con hasta dos decimales.";
        if (draft.Supplier.Length > 120) return "El proveedor admite hasta 120 caracteres.";
        return null;
    }
    private static bool ValidAmount(decimal value) => value >= 0 && value <= 1000000 && decimal.Round(value, 3) == value;
    private static bool IsFractional(SupplyUnit unit) => unit is SupplyUnit.Kilogram or SupplyUnit.Liter;
    private static string Actor(string name) => InputSanitizer.Text(name, 120) ?? throw new InvalidOperationException("No se pudo identificar al personal que registra el cambio.");
    public Task<SupplyItemCard> SaveAsync(SupplyDraft draft, string staff)
    {
        lock (_gate)
        {
            if (ValidateItem(draft) is { } error) throw new InvalidOperationException(error);
            var actor = Actor(staff);
            var sku = draft.Sku.Trim().ToUpperInvariant();
            if (_items.Any(x => x.Id != draft.Id && x.Sku.Equals(sku, StringComparison.OrdinalIgnoreCase))) throw new InvalidOperationException("Ya existe un insumo con ese SKU, incluso entre los inactivos.");
            var existing = draft.Id is { } id ? _items.FirstOrDefault(x => x.Id == id) ?? throw new InvalidOperationException("El insumo ya no existe.") : null;
            if (existing is not null)
            {
                CheckVersion(existing, draft.ExpectedVersion);
                if (existing.Unit != draft.Unit && _movements.Any(x => x.ItemId == existing.Id)) throw new InvalidOperationException("La unidad de medida no se puede cambiar después de registrar movimientos. Crea otro insumo para una presentación distinta.");
                if (!draft.Active && draft.Stock != existing.Stock) throw new InvalidOperationException("Reactiva el insumo antes de modificar sus existencias.");
            }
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
        if (item.Version != version) throw new InvalidOperationException("La existencia cambió desde que abriste el formulario. Ciérralo y vuelve a intentarlo con el saldo actualizado.");
    }
    public static string? ValidateMovement(SupplyMovementDraft draft, SupplyItemCard? item)
    {
        if (item is null) return "Selecciona un insumo del catálogo.";
        if (!item.Active) return "El insumo está inactivo. Reactívalo antes de registrar un movimiento.";
        if (!Enum.IsDefined(draft.Kind) || !Enum.IsDefined(draft.Area)) return "Selecciona un tipo y área válidos.";
        if (draft.Quantity is not { } quantity || !ValidAmount(quantity) || (draft.Kind != SupplyMovementKind.Count && quantity == 0)) return draft.Kind == SupplyMovementKind.Count ? "Indica el total contado: cero o una cantidad positiva con hasta tres decimales." : "La cantidad debe ser mayor que cero y tener hasta tres decimales.";
        if (!item.Fractional && decimal.Truncate(quantity) != quantity) return "Esta unidad de medida requiere cantidades enteras.";
        if (draft.Kind == SupplyMovementKind.Exit && quantity > item.Stock) return "La salida excede la existencia disponible. No se permiten saldos negativos.";
        if (draft.Kind == SupplyMovementKind.Entry && item.Stock + quantity > 1000000) return "La existencia resultante excede el límite de 1,000,000.";
        if (draft.Kind == SupplyMovementKind.Count && quantity == item.Stock) return "El conteo coincide con la existencia actual; no hay ajuste que registrar.";
        if (draft.Kind == SupplyMovementKind.Entry && string.IsNullOrWhiteSpace(InputSanitizer.Text(draft.Reference))) return "Indica el proveedor o referencia de la entrada.";
        if (draft.Kind == SupplyMovementKind.Count && string.IsNullOrWhiteSpace(InputSanitizer.Text(draft.Reference))) return "Indica el motivo del ajuste de conteo.";
        if (draft.Kind == SupplyMovementKind.Exit && draft.Area is SupplyArea.Purchase or SupplyArea.Count) return "Selecciona el área de destino de la salida.";
        if (draft.Reference.Length > 160 || draft.Notes.Length > 500) return "La referencia admite 160 caracteres y las notas 500.";
        if (draft.Kind == SupplyMovementKind.Entry)
        {
            if (draft.PurchaseUnitCost is not { } cost || cost < 0 || cost > 1000000 || decimal.Round(cost, 2) != cost)
                return "Indica un costo unitario entre 0 y 1,000,000 con hasta dos decimales.";
            if (!Enum.IsDefined(draft.Payment)) return "Selecciona una forma de pago válida.";
            if (draft.Payment == SupplyPayment.Courtesy && cost != 0) return "Una cortesía debe tener costo cero.";
        }
        return null;
    }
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
            var after = draft.Kind switch { SupplyMovementKind.Entry => item!.Stock + quantity, SupplyMovementKind.Exit => item!.Stock - quantity, _ => quantity };
            var area = draft.Kind == SupplyMovementKind.Entry ? SupplyArea.Purchase : draft.Kind == SupplyMovementKind.Count ? SupplyArea.Count : draft.Area;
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
