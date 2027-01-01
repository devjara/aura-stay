namespace AuraStay.Invoicing.Models;

public enum ChargeKind { Lodging, Restaurant, Event, Other }

/// <summary>El negocio que factura.</summary>
public sealed record InvoiceIssuer(string TaxId, string Name, string Regime, string PostalCode, InvoiceRates Rates);

/// <summary>A nombre de quién sale el documento.</summary>
public sealed record InvoiceCustomer
{
    public PartyKind Kind { get; init; }

    /// <summary>ISO-2 del país donde vive, que no siempre es su nacionalidad.</summary>
    public required string Residence { get; init; }

    public string? TaxId { get; init; }
    public string? Name { get; init; }
    public string? Regime { get; init; }
    public string? Use { get; init; }
    public string? PostalCode { get; init; }

    /// <summary>Todos los que no pidieron factura. Solo en la global.</summary>
    public bool IsGeneralPublic { get; init; }

    /// <summary>Lo que se escribió de los datos que pide su empresa. No es fiscal ni cambia el importe.</summary>
    public IReadOnlyList<InvoiceExtra> Extras { get; init; } = [];
}

/// <summary>Un dato que pide una empresa en su factura. Sin valor, se pregunta cada vez.</summary>
public sealed record InvoiceExtra(string Label, string? Value);

/// <summary>Un cargo de la cuenta, con el importe que pagó el cliente, impuestos incluidos.</summary>
public sealed record InvoiceCharge(ChargeKind Kind, string Description, decimal Paid)
{
    /// <summary>Las tasas con las que se cobró, si no son las de hoy.</summary>
    public InvoiceRates? Rates { get; init; }

    /// <summary>El cargo ya separado en otra factura: se copia sin volver a calcularlo.</summary>
    public InvoiceLine? Settled { get; init; }
}

public sealed record InvoiceRequest(InvoiceIssuer Issuer, InvoiceCustomer Customer, IReadOnlyList<InvoiceCharge> Charges)
{
    public InvoiceSettlement Settlement { get; init; } = InvoiceSettlement.Empty;
}
