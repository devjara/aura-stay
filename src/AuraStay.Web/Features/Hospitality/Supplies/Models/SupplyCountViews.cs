namespace AuraStay.Web.Features.Hospitality.Supplies.Models;

public sealed record SupplyCountStaff(string Id, string Name);
public sealed class SupplyCountLineDraft(SupplyItemCard item)
{
    public SupplyItemCard Item { get; } = item;
    public decimal? Counted { get; set; }
    public string Reason { get; set; } = "";
    public decimal? Difference => Counted - Item.Stock;
    public decimal? Impact => Difference * (Item.UnitCost ?? 0);
    public bool HasDifference => Difference is { } value && value != 0;
}
public sealed class SupplyCountDraft
{
    public Guid CommandId { get; init; } = Guid.NewGuid();
    public string Location { get; set; } = "";
    public string Category { get; set; } = "";
    public string CounterId { get; set; } = "";
    public string CounterPin { get; set; } = "";
    public bool Blind { get; set; }
    public bool WasBlind { get; set; }
    public DateTimeOffset OpenedAt { get; init; } = DateTimeOffset.Now;
    public IReadOnlyList<SupplyCountLineDraft> Lines { get; init; } = [];
    public IReadOnlyList<SupplyCountLineDraft> Visible => Lines.Where(x =>
        (Location.Length == 0 || x.Item.Location.ToString() == Location) &&
        (Category.Length == 0 || x.Item.Category.ToString() == Category)).ToArray();
    public IReadOnlyList<SupplyCountLineDraft> Captured => Lines.Where(x => x.Counted.HasValue).ToArray();
    public int AdjustmentCount => Captured.Count(x => x.HasDifference);
    public decimal NetImpact => Captured.Sum(x => x.Impact ?? 0);
    public int CapturedOutsideFilter => Captured.Count - Visible.Count(x => x.Counted.HasValue);
}
public sealed record SupplyCountLineRow(Guid ItemId, string Name, string Sku, SupplyUnit Unit,
    SupplyLocation Location, decimal SystemStock, decimal Counted, decimal? UnitCost, string Reason)
{
    public decimal Difference => Counted - SystemStock;
    public decimal Impact => Difference * (UnitCost ?? 0);
}
public sealed record SupplyCountHistoryRow(Guid Id, Guid CommandId, string Code, DateTimeOffset At,
    SupplyCountStaff Counter, SupplyCountStaff RecordedBy, bool Blind, IReadOnlyList<SupplyCountLineRow> Lines,
    bool IsExample = false)
{
    public int Reviewed => Lines.Count;
    public IReadOnlyList<SupplyCountLineRow> Adjusted => Lines.Where(x => x.Difference != 0).ToArray();
    public int AdjustmentCount => Adjusted.Count;
    public decimal NetImpact => Lines.Sum(x => x.Impact);
    public string LocationLabel => Lines.Select(x => x.Location).Distinct().Count() == 1
        ? SupplyLabels.Location(Lines[0].Location) : "Varias bodegas";
}
public sealed record SupplyCountPrintRequest(SupplyCountDraft Draft, SupplyCountStaff Counter);
public sealed record SupplyCountSheet(IReadOnlyList<SupplyItemCard> Items, SupplyCountStaff Counter, bool Blind, DateTimeOffset At);
public static class SupplyCountLabels
{
    public const string PreviewNotice = "Conteo físico en vista previa: los cambios de esta sesión no se guardan en SQL. El inventario operativo permanece separado.";
    public static string Difference(decimal? value) => value is null ? "Pendiente" : value == 0 ? "Cuadrado" : value < 0 ? $"Faltante {SupplyLabels.Quantity(value.Value)}" : $"Sobrante +{SupplyLabels.Quantity(value.Value)}";
    public static string Tone(decimal? value) => value is null ? "light" : value == 0 ? "success" : value < 0 ? "danger" : "info";
    public static string Impact(decimal value) => (value > 0 ? "+" : value < 0 ? "−" : "") + SupplyPurchaseLabels.Money(Math.Abs(value));
}
