namespace AuraStay.Web.Features.Hospitality.Supplies.Models;

public enum SupplyCategory { Food, Cleaning, Linen, Maintenance }
public enum SupplyUnit { Piece, Bottle, Liter, Kilogram, Box, Package, Load }
public enum SupplyLocation { General, Kitchen, Cleaning, Reception }
public enum SupplyMovementKind { Entry, Exit, Count }
public enum SupplyArea { Kitchen, Cleaning, Units, Maintenance, Reception, Purchase, Count }

public sealed record SupplyItemCard(Guid Id, string Name, string Sku, SupplyCategory Category,
    SupplyUnit Unit, SupplyLocation Location, decimal Stock, decimal Minimum, decimal? UnitCost,
    string Supplier, bool Active = true, long Version = 1)
{
    public bool Exhausted => Stock == 0;
    public bool Low => Stock <= Minimum;
    public bool Fractional => Unit is SupplyUnit.Kilogram or SupplyUnit.Liter;
    public string State => Exhausted ? "Agotado" : Low ? "Stock bajo" : "Óptimo";
    public string Color => Exhausted ? "danger" : Low ? "warning" : "success";
    public int Progress => Stock == 0 ? 0 : Minimum == 0 ? 100 : (int)Math.Min(100, Stock / (Minimum * 2) * 100);
}
public sealed record SupplyMovementRow(Guid Id, Guid ItemId, DateTimeOffset At, SupplyMovementKind Kind,
    string ItemName, string Sku, SupplyUnit Unit, decimal Before, decimal After,
    SupplyArea Area, string Reference, string? DestinationUnit, string Notes, string Staff)
{
    public decimal Delta => After - Before;
    public string QuantityLabel => $"{(Delta > 0 ? "+" : "")}{SupplyLabels.Quantity(Delta)} {SupplyLabels.Unit(Unit)}";
}
public sealed record SupplyKpis(int ActiveItems, int LowItems, int ExhaustedItems, int EntriesToday, int ExitsToday, int CountsToday)
{
    public int MovementsToday => EntriesToday + ExitsToday + CountsToday;
    public decimal WarehouseValue { get; init; }
    public decimal MonthlySpend { get; init; }
    public decimal MonthlyCash { get; init; }
    public decimal MonthlyBank { get; init; }
    public int MonthlyIncreases { get; init; }
}
public sealed record SupplySnapshot(IReadOnlyList<SupplyItemCard> Items, IReadOnlyList<SupplyMovementRow> Movements, SupplyKpis Kpis)
{
    public IReadOnlyList<SupplyPurchaseRow> Purchases { get; init; } = [];
}

public sealed record SupplyDraft
{
    public Guid? Id { get; set; }
    public long ExpectedVersion { get; set; }
    public string Name { get; set; } = "";
    public string Sku { get; set; } = "";
    public SupplyCategory Category { get; set; }
    public SupplyUnit Unit { get; set; }
    public SupplyLocation Location { get; set; }
    public decimal Stock { get; set; }
    public decimal Minimum { get; set; }
    public decimal? UnitCost { get; set; }
    public string Supplier { get; set; } = "";
    public bool Active { get; set; } = true;
    public static SupplyDraft From(SupplyItemCard item) => new()
    {
        Id = item.Id, ExpectedVersion = item.Version, Name = item.Name, Sku = item.Sku, Category = item.Category,
        Unit = item.Unit, Location = item.Location, Stock = item.Stock, Minimum = item.Minimum,
        UnitCost = item.UnitCost, Supplier = item.Supplier, Active = item.Active
    };
}
public sealed record SupplyMovementDraft
{
    public decimal? PurchaseUnitCost { get; set; }
    public SupplyPayment Payment { get; set; }
    public Guid ItemId { get; set; }
    public long ExpectedVersion { get; set; }
    public SupplyMovementKind Kind { get; set; }
    public decimal? Quantity { get; set; }
    public SupplyArea Area { get; set; } = SupplyArea.Purchase;
    public string Reference { get; set; } = "";
    public string? DestinationUnit { get; set; }
    public string Notes { get; set; } = "";
}
public sealed record SupplyCatalogFilter
{
    public string Search { get; set; } = "";
    public string Category { get; set; } = "";
    public string Location { get; set; } = "";
    public string State { get; set; } = "";
    public bool IncludeInactive { get; set; }
    public bool Matches(SupplyItemCard item) => (IncludeInactive || item.Active) &&
        (Category.Length == 0 || item.Category.ToString() == Category) &&
        (Location.Length == 0 || item.Location.ToString() == Location) &&
        (State.Length == 0 || (State == "alert" ? item.Low : State == "empty" ? item.Exhausted : !item.Low)) &&
        $"{item.Name} {item.Sku} {item.Supplier}".Contains(Search, StringComparison.OrdinalIgnoreCase);
}
public sealed record SupplyHistoryFilter
{
    public string Search { get; set; } = "";
    public string Kind { get; set; } = "";
    public string Area { get; set; } = "";
    public string Period { get; set; } = "today";
    public bool Matches(SupplyMovementRow movement, DateOnly today)
    {
        var date = DateOnly.FromDateTime(movement.At.LocalDateTime);
        var inPeriod = Period switch { "today" => date == today, "week" => date >= today.AddDays(-6) && date <= today,
            "month" => date.Year == today.Year && date.Month == today.Month && date <= today, _ => true };
        return inPeriod && (Kind.Length == 0 || movement.Kind.ToString() == Kind) &&
            (Area.Length == 0 || movement.Area.ToString() == Area) &&
            $"{movement.ItemName} {movement.Sku} {movement.Reference} {movement.DestinationUnit} {movement.Notes} {movement.Staff}".Contains(Search, StringComparison.OrdinalIgnoreCase);
    }
}
public static class SupplyLabels
{
    public static string Category(SupplyCategory value) => value switch { SupplyCategory.Food => "Alimentos y bebidas", SupplyCategory.Cleaning => "Limpieza y amenidades", SupplyCategory.Linen => "Blancos y lencería", _ => "Mantenimiento y general" };
    public static string CategoryColor(SupplyCategory value) => value switch { SupplyCategory.Food => "primary", SupplyCategory.Cleaning => "info", SupplyCategory.Linen => "purple", _ => "dark" };
    public static string Unit(SupplyUnit value) => value switch { SupplyUnit.Piece => "pzas", SupplyUnit.Bottle => "botellas", SupplyUnit.Liter => "L", SupplyUnit.Kilogram => "kg", SupplyUnit.Box => "cajas", SupplyUnit.Package => "paquetes", _ => "cargas" };
    public static string UnitName(SupplyUnit value) => value switch { SupplyUnit.Piece => "Pieza", SupplyUnit.Bottle => "Botella", SupplyUnit.Liter => "Litro", SupplyUnit.Kilogram => "Kilogramo", SupplyUnit.Box => "Caja", SupplyUnit.Package => "Paquete", _ => "Carga" };
    public static string Location(SupplyLocation value) => value switch { SupplyLocation.General => "Almacén General", SupplyLocation.Kitchen => "Cocina / Bar", SupplyLocation.Cleaning => "Cuarto de Limpieza", _ => "Recepción" };
    public static string Area(SupplyArea value) => value switch { SupplyArea.Kitchen => "Cocina / Bar", SupplyArea.Cleaning => "Limpieza", SupplyArea.Units => "Unidades de alojamiento", SupplyArea.Maintenance => "Mantenimiento", SupplyArea.Reception => "Recepción", SupplyArea.Purchase => "Compra / Proveedor", _ => "Conteo de almacén" };
    public static string Kind(SupplyMovementKind value) => value switch { SupplyMovementKind.Entry => "Entrada", SupplyMovementKind.Exit => "Salida", _ => "Ajuste" };
    public static string KindColor(SupplyMovementKind value) => value switch { SupplyMovementKind.Entry => "success", SupplyMovementKind.Exit => "info", _ => "dark" };
    public static string KindIcon(SupplyMovementKind value) => value switch { SupplyMovementKind.Entry => "ri-add-circle-line", SupplyMovementKind.Exit => "ri-subtract-line", _ => "ri-scales-3-line" };
    public static string Quantity(decimal value) => value.ToString("0.###", System.Globalization.CultureInfo.GetCultureInfo("es-MX"));
}
