using AuraStay.Web.Features.Hospitality.Supplies.Models;
using AuraStay.Web.Features.Hospitality.Supplies.Services;

namespace AuraStay.Tests.Support.Fixtures;

/// <summary>Los doce insumos que se siembran en la base de pruebas, con sus movimientos y sus compras de ese día.</summary>
public sealed class SupplySeed
{
    public List<SupplyItemCard> Items { get; } = [];
    public List<SupplyMovementRow> Movements { get; } = [];
    public List<SupplyPurchaseRow> Purchases { get; } = [];

    public SupplySeed(DateTimeOffset at, string? unit = null)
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
            Items.Add(item);
            Movements.Add(Row(item, SupplyMovementKind.Entry, 0, item.Stock, SupplyArea.Purchase, "Saldo de apertura", null, "", "Recepción", at.AddDays(-8)));
        }
        (int Index, SupplyMovementKind Kind, decimal Amount, SupplyArea Area, string Reference, string? Unit)[] recent = [
            (0, SupplyMovementKind.Exit, 2, SupplyArea.Kitchen, "Consumo barra", null),
            (1, SupplyMovementKind.Entry, 24, SupplyArea.Purchase, "Compra semanal · Nota #402", null),
            (1, SupplyMovementKind.Exit, 8, SupplyArea.Units, "Reposición de agua", unit),
            (2, SupplyMovementKind.Exit, 4, SupplyArea.Units, "Reposición de amenidades", unit),
            (4, SupplyMovementKind.Exit, 2, SupplyArea.Cleaning, "Cambio de blancos", null),
            (3, SupplyMovementKind.Exit, 6, SupplyArea.Units, "Preparación de unidades", null),
            (6, SupplyMovementKind.Entry, 5, SupplyArea.Purchase, "Proveedor local · Nota #405", null),
            (7, SupplyMovementKind.Entry, 2, SupplyArea.Purchase, "Reposición de focos", null)];
        var now = at.ToLocalTime();
        var start = now.AddHours(-3); if (start.Date != now.Date) start = new DateTimeOffset(now.Date, now.Offset);
        for (var i = 0; i < recent.Length; i++)
        {
            var move = recent[i]; var item = Items[move.Index];
            var after = item.Stock + (move.Kind == SupplyMovementKind.Entry ? move.Amount : -move.Amount);
            Movements.Add(Row(item, move.Kind, item.Stock, after, move.Area, move.Reference, move.Unit, "", i % 2 == 0 ? "Recepción" : "Gerencia", start.AddTicks((now - start).Ticks * (i + 1) / 9)));
            Items[move.Index] = item with { Stock = after, Version = item.Version + 1 };
            if (move.Kind == SupplyMovementKind.Entry)
            {
                var payment = move.Index == 1 ? SupplyPayment.Cash : move.Index == 6 ? SupplyPayment.Transfer : SupplyPayment.Card;
                var previous = move.Index == 1 ? 7m : move.Index == 6 ? 44m : 60m;
                var movement = Movements[^1];
                Purchases.Add(new(Guid.NewGuid(), movement.Id, item.Id, movement.At, item.Name, item.Sku, item.Category, item.Unit, move.Amount, previous, item.UnitCost!.Value, payment, move.Reference));
            }
        }
    }

    public SupplyKpis Kpis(DateOnly today) => SupplyRules.Kpis([.. Items], [.. Movements], [.. Purchases], today);

    private static SupplyMovementRow Row(SupplyItemCard item, SupplyMovementKind kind, decimal before, decimal after, SupplyArea area, string reference, string? unit, string notes, string staff, DateTimeOffset at) =>
        new(Guid.NewGuid(), item.Id, at, kind, item.Name, item.Sku, item.Unit, before, after, area, reference, unit, notes, staff);
}
