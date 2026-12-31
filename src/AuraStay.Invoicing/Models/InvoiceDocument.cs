namespace AuraStay.Invoicing.Models;

/// <summary>Por qué se cancela una factura.</summary>
public enum CancelReason
{
    /// <summary>Tenía un dato mal y otra la sustituye.</summary>
    Replaced,

    /// <summary>Estaba repetida o no le tocaba.</summary>
    Duplicate,

    /// <summary>La venta no se hizo.</summary>
    NotDone,

    /// <summary>El cliente pidió la suya y su venta iba en la global.</summary>
    SplitFromGlobal
}

/// <summary>Un cargo ya separado en base e impuestos.</summary>
public sealed record InvoiceLine(ChargeKind Kind, string Description, decimal Net, IReadOnlyList<InvoiceTax> Taxes)
{
    public decimal Vat => Of(TaxKind.Vat);
    public decimal LodgingTax => Of(TaxKind.LodgingTax);
    public decimal Total => Net + Taxes.Sum(t => t.Amount);

    /// <summary>Varios renglones en uno, con los impuestos de cada tasa por separado.</summary>
    public static InvoiceLine Combine(ChargeKind kind, string description, IReadOnlyList<InvoiceLine> lines) =>
        new(kind, description, lines.Sum(l => l.Net), InvoiceTax.Merge(lines.SelectMany(l => l.Taxes)));

    private decimal Of(TaxKind kind) => Taxes.Where(t => t.Kind == kind).Sum(t => t.Amount);
}

/// <summary>El receptor tal como va escrito en el documento.</summary>
public sealed record InvoiceRecipient(string TaxId, string Name, string Regime, string Use, string PostalCode)
{
    /// <summary>ISO-2 del país donde vive, solo si no es el del negocio.</summary>
    public string? ForeignCountry { get; init; }

    /// <summary>Su identificador en ese país o su pasaporte.</summary>
    public string? ForeignTaxId { get; init; }
}

public sealed record InvoiceDocument(string Name, InvoiceRecipient Recipient, IReadOnlyList<InvoiceLine> Lines)
{
    /// <summary>Cómo se pagó. <c>null</c> si el país no lo pide.</summary>
    public PaymentTerms? Payment { get; init; }

    public decimal Net => Lines.Sum(l => l.Net);
    public decimal Vat => Lines.Sum(l => l.Vat);
    public decimal LodgingTax => Lines.Sum(l => l.LodgingTax);
    public decimal Total => Lines.Sum(l => l.Total);

    /// <summary>Los impuestos del documento, uno por tipo y tasa.</summary>
    public IReadOnlyList<InvoiceTax> Taxes => InvoiceTax.Merge(Lines.SelectMany(l => l.Taxes));
}
