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
        if (rates.Vat == 0m)
            net = charge.Paid - lodgingTax;

        List<InvoiceTax> taxes = [new(TaxKind.Vat, net, rates.Vat, charge.Paid - net - lodgingTax)];
        if (lodging > 0m)
            taxes.Add(new(TaxKind.LodgingTax, net, lodging, lodgingTax));
        return new InvoiceLine(charge.Kind, charge.Description, net, taxes);
    }

    /// <summary>Lo devuelto en la proporción de la factura, con un renglón por cada tasa de IVA.</summary>
    public static IReadOnlyList<InvoiceLine> Refund(InvoiceDocument original, decimal amount, string description)
    {
        var groups = original.Lines.GroupBy(l => l.Taxes.FirstOrDefault(t => t.Kind == TaxKind.Vat)?.Rate)
            .Select(g => InvoiceLine.Combine(ChargeKind.Other, description, [.. g])).OrderByDescending(l => l.Total).ToList();
        var (total, left) = (original.Total, amount);
        List<InvoiceLine> lines = [];

        foreach (var group in groups)
        {
            var share = lines.Count == groups.Count - 1 ? left : Math.Min(left, Round(amount * group.Total / total));
            left -= share;
            lines.Add(Part(group, share));
        }

        return [.. lines.Where(l => l.Total > 0m)];
    }

    private static InvoiceLine Part(InvoiceLine line, decimal amount)
    {
        var part = amount / line.Total;
        var others = line.Taxes.Where(t => t.Kind != TaxKind.Vat).Select(t => t with { Base = Round(t.Base * part), Amount = Round(t.Amount * part) }).ToList();
        var vat = line.Taxes.FirstOrDefault(t => t.Kind == TaxKind.Vat);
        var rest = amount - others.Sum(t => t.Amount);
        var net = line.Vat == 0m ? rest : Math.Min(rest, Round(line.Net * part));
        return line with { Net = net, Taxes = vat is null ? others : [vat with { Base = net, Amount = rest - net }, .. others] };
    }

    private static decimal Round(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
