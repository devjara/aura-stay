using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Supplies.Models;

namespace AuraStay.Web.Features.Hospitality.Supplies.Services;

public sealed partial class SupplyMockService
{
    private readonly List<SupplyCountHistoryRow> _counts = [];
    private int _nextCount = 8;
    public Task<IReadOnlyList<SupplyCountHistoryRow>> GetCountHistoryAsync()
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<SupplyCountHistoryRow>>(_counts.ToArray());
    }
    public Task<SupplyCountHistoryRow> ApplyCountAsync(SupplyCountDraft draft, SupplyCountStaff counter, SupplyCountStaff session)
    {
        lock (_gate)
        {
            if (_counts.FirstOrDefault(x => x.CommandId == draft.CommandId) is { } previous) return Task.FromResult(previous);
            if (draft.Captured.Count == 0) throw new InvalidOperationException("Captura al menos un insumo. Los campos vacíos no se modifican.");
            if (string.IsNullOrWhiteSpace(counter.Id) || string.IsNullOrWhiteSpace(session.Id) || draft.CounterId != counter.Id)
                throw new InvalidOperationException("Selecciona un responsable válido para el conteo.");
            if (draft.CounterPin.Length > 0 && (draft.CounterPin.Length != 4 || draft.CounterPin.Any(c => c is < '0' or > '9')))
                throw new InvalidOperationException("El PIN de mostrador debe tener cuatro dígitos.");
            if (draft.Captured.Select(x => x.Item.Id).Distinct().Count() != draft.Captured.Count)
                throw new InvalidOperationException("El conteo contiene insumos repetidos.");
            var now = Now;
            var code = $"CNT-{_nextCount:0000}";
            var lines = new List<SupplyCountLineRow>();
            var updatedItems = new List<SupplyItemCard>();
            var movements = new List<SupplyMovementRow>();
            // Se valida todo antes de tocar una existencia; un error no deja un conteo parcial.
            foreach (var entry in draft.Captured)
            {
                var current = _items.FirstOrDefault(x => x.Id == entry.Item.Id)
                    ?? throw new InvalidOperationException($"El insumo {entry.Item.Sku} ya no existe.");
                if (!current.Active) throw new InvalidOperationException($"{current.Name} está inactivo. Reabre el conteo.");
                if (current.Version != entry.Item.Version) throw new InvalidOperationException($"{current.Name}: {SupplyRules.VersionConflict}");
                var quantity = entry.Counted!.Value;
                if (quantity < 0 || quantity > SupplyRules.MaxAmount || decimal.Round(quantity, 3) != quantity || (!current.Fractional && decimal.Truncate(quantity) != quantity))
                    throw new InvalidOperationException($"{current.Name}: usa una cantidad entre 0 y 1,000,000; solo litros y kg admiten hasta tres decimales.");
                var reason = InputSanitizer.Text(entry.Reason, 500) ?? "";
                if (entry.Reason.Length > 500) throw new InvalidOperationException($"{current.Name}: la observación admite hasta 500 caracteres.");
                if (current.Stock != quantity && string.IsNullOrWhiteSpace(reason))
                    throw new InvalidOperationException($"{current.Name}: indica el motivo de la diferencia.");
                lines.Add(new(current.Id, current.Name, current.Sku, current.Unit, current.Location, current.Stock, quantity, current.UnitCost, reason));
                if (current.Stock == quantity) continue;
                var updated = current with { Stock = quantity, Version = current.Version + 1 };
                updatedItems.Add(updated);
                movements.Add(Movement(updated, SupplyMovementKind.Count, current.Stock, quantity, SupplyArea.Count, code, null, reason, SupplyRules.Actor(counter.Name), now));
            }
            var count = new SupplyCountHistoryRow(Guid.NewGuid(), draft.CommandId, code, now,
                counter with { Name = SupplyRules.Actor(counter.Name) }, session with { Name = SupplyRules.Actor(session.Name) }, draft.Blind || draft.WasBlind, lines.ToArray());
            foreach (var updated in updatedItems) _items[_items.FindIndex(x => x.Id == updated.Id)] = updated;
            _movements.AddRange(movements);
            _counts.Insert(0, count);
            _nextCount++;
            draft.CounterPin = "";
            return Task.FromResult(count);
        }
    }
    private void SeedCountHistory()
    {
        // Ejemplos independientes de los saldos actuales: no vuelven a aplicar ajustes.
        var ana = new SupplyCountStaff("sample-ana", "Ana López");
        var carlos = new SupplyCountStaff("sample-carlos", "Carlos Ruiz");
        _counts.Add(new(Guid.NewGuid(), Guid.NewGuid(), "CNT-0007", Now.AddDays(-1), ana, ana, false,
        [
            new(Guid.NewGuid(), "Café en grano 1 kg", "INS-001", SupplyUnit.Kilogram, SupplyLocation.Kitchen, 4, 3, 280, "Consumo no registrado"),
            new(Guid.NewGuid(), "Aceite de cocina", "INS-H02", SupplyUnit.Bottle, SupplyLocation.Kitchen, 8, 7, 60, "Rotura / merma")
        ], true));
        _counts.Add(new(Guid.NewGuid(), Guid.NewGuid(), "CNT-0006", Now.AddDays(-3), carlos, carlos, true,
        [
            new(Guid.NewGuid(), "Detergente multiusos", "INS-007", SupplyUnit.Liter, SupplyLocation.Cleaning, 12.5m, 12.5m, 42, ""),
            new(Guid.NewGuid(), "Desinfectante concentrado", "INS-011", SupplyUnit.Liter, SupplyLocation.Cleaning, 20, 20, 36, "")
        ], true));
    }
}
