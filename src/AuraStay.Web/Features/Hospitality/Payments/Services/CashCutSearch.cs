using System.Globalization;
using AuraStay.Web.Features.Hospitality.Payments.Models;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>
/// El buscador de cortes y de salidas de efectivo: sin distinguir mayúsculas ni acentos.
/// </summary>
public static class CashCutSearch
{
    public static IReadOnlyList<CashCutRow> Cuts(IReadOnlyList<CashCutRow> rows, string? text) =>
        string.IsNullOrWhiteSpace(text) ? rows
            : [.. rows.Where(r => Matches(text, r.Code, r.KindLabel, r.Shift.Code, r.CountedBy.Name, r.ReceivedBy?.Name, r.Notes, Day(r.CountedBy.At)))];

    public static IReadOnlyList<CashOutflowRow> Outflows(IReadOnlyList<CashOutflowRow> rows, string? text) =>
        string.IsNullOrWhiteSpace(text) ? rows
            : [.. rows.Where(r => Matches(text, r.Concept, r.RegisteredBy.Name, Origin(r), Day(r.At)))];

    public static string Origin(CashOutflowRow row) => row.IsSupplyPurchase ? "Compra de Insumos · Automática" : "Salida manual";

    private static string Day(DateTimeOffset at) => at.ToString("dd/MM/yyyy", CultureInfo.InvariantCulture);

    private static bool Matches(string text, params string?[] fields) =>
        fields.Any(f => f is not null && CultureInfo.InvariantCulture.CompareInfo.IndexOf(f, text.Trim(), CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0);
}
