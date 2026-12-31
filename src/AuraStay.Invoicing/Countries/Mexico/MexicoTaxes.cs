using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>Separa lo pagado en base, IVA e impuesto de hospedaje.</summary>
public static class MexicoTaxes
{
    /// <summary>Si los cargos son dinero de verdad: positivos, sin fracciones de centavo y con descripción.</summary>
    public static bool CanSplit(IReadOnlyList<InvoiceCharge> charges) =>
        charges.Count > 0 && charges.All(c => c.Paid > 0m && Round(c.Paid) == c.Paid && !string.IsNullOrWhiteSpace(c.Description));

    /// <summary>Separa lo pagado en base e impuestos sin mover un centavo del total.</summary>
    public static InvoiceLine Split(InvoiceCharge charge, InvoiceRates rates)
    {
        var lodging = charge.Kind == ChargeKind.Lodging ? rates.LodgingTax : 0m;
        var net = Round(charge.Paid / (1m + (rates.Vat + lodging) / 100m));
        var lodgingTax = Round(net * lodging / 100m);
        return new InvoiceLine(charge.Kind, charge.Description, net, charge.Paid - net - lodgingTax, lodgingTax);
    }

    /// <summary>El renglón de lo devuelto, con los impuestos en la proporción de la factura.</summary>
    public static InvoiceLine Refund(InvoiceDocument original, decimal amount, string description)
    {
        var part = amount / original.Total;
        var lodgingTax = Round(original.LodgingTax * part);
        var vat = original.Vat == 0m ? 0m : amount - Round(original.Net * part) - lodgingTax;
        return new InvoiceLine(ChargeKind.Other, description, amount - vat - lodgingTax, vat, lodgingTax);
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
