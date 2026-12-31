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
public sealed record InvoiceLine(ChargeKind Kind, string Description, decimal Net, decimal Vat, decimal LodgingTax)
{
    public decimal Total => Net + Vat + LodgingTax;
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
    public decimal Net => Lines.Sum(l => l.Net);
    public decimal Vat => Lines.Sum(l => l.Vat);
    public decimal LodgingTax => Lines.Sum(l => l.LodgingTax);
    public decimal Total => Lines.Sum(l => l.Total);
}
