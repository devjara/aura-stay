namespace AuraStay.Invoicing.Models;

public enum TaxKind { Vat, LodgingTax }

/// <summary>Un impuesto de un renglón: sobre cuánto se cobra, a qué tasa, en por ciento, y cuánto es.</summary>
public sealed record InvoiceTax(TaxKind Kind, decimal Base, decimal Rate, decimal Amount)
{
    /// <summary>Suma los del mismo tipo y tasa. Dos tasas distintas nunca se mezclan.</summary>
    public static IReadOnlyList<InvoiceTax> Merge(IEnumerable<InvoiceTax> taxes) =>
        [.. taxes.GroupBy(t => (t.Kind, t.Rate)).OrderBy(g => g.Key.Kind).ThenByDescending(g => g.Key.Rate)
            .Select(g => new InvoiceTax(g.Key.Kind, g.Sum(t => t.Base), g.Key.Rate, g.Sum(t => t.Amount)))];
}
