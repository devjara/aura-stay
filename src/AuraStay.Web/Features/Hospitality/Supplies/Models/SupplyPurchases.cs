using System.Globalization;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Supplies.Models;

public enum SupplyPayment { Cash, Transfer, Card, Courtesy }

public sealed record SupplyPurchaseRow(Guid Id, Guid? MovementId, Guid ItemId, DateTimeOffset At,
    string ItemName, string Sku, CategoryLabel Category, SupplyUnit Unit, decimal Quantity,
    decimal? PreviousCost, decimal UnitCost, SupplyPayment Payment, string Reference)
{
    public decimal Total => decimal.Round(Quantity * UnitCost, 2, MidpointRounding.AwayFromZero);
    public decimal? Variation => PreviousCost is > 0 ? (UnitCost - PreviousCost.Value) / PreviousCost.Value * 100 : null;
    public bool Increased => PreviousCost is { } previous && UnitCost > previous;
    public bool Decreased => PreviousCost is { } previous && UnitCost < previous;
    public string VariationColor => Increased ? "warning" : Decreased ? "success" : "dark";
    public string VariationLabel => Variation is { } percent && percent != 0
        ? $"{(percent > 0 ? "↑ +" : "↓ ")}{percent.ToString("0.0", CultureInfo.GetCultureInfo("es-MX"))}%"
        : PreviousCost is null ? "Sin referencia" : PreviousCost == UnitCost ? "Sin cambio" : "Nuevo costo";
}

public sealed record SupplyPurchaseFilter
{
    public string Search { get; set; } = "";
    public string Period { get; set; } = "month";
    public string Payment { get; set; } = "";
    public string Variation { get; set; } = "";
    public bool Matches(SupplyPurchaseRow row, DateOnly today)
    {
        var date = DateOnly.FromDateTime(row.At.LocalDateTime);
        var inPeriod = Period switch
        {
            "month" => date.Year == today.Year && date.Month == today.Month && date <= today,
            "week" => date >= today.AddDays(-6) && date <= today,
            "days" => date >= today.AddDays(-29) && date <= today,
            _ => true
        };
        return inPeriod && (Payment.Length == 0 || row.Payment.ToString() == Payment) &&
            (Variation.Length == 0 || (Variation == "up" ? row.Increased : row.Decreased)) &&
            $"{row.ItemName} {row.Sku} {row.Reference}".Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase);
    }
}

public static class SupplyPurchaseLabels
{
    public static string Money(decimal value) => value.ToString("C2", CultureInfo.GetCultureInfo("es-MX"));
    public static string Payment(SupplyPayment payment) => payment switch
    {
        SupplyPayment.Cash => "Efectivo / Caja chica", SupplyPayment.Transfer => "Transferencia",
        SupplyPayment.Card => "Tarjeta", _ => "Sin costo / Cortesía"
    };
    public static string Color(SupplyPayment payment) => payment switch
    {
        SupplyPayment.Cash => "warning", SupplyPayment.Transfer => "info", SupplyPayment.Card => "purple", _ => "dark"
    };
}
