namespace AuraStay.Invoicing;

public enum PartyKind { Person, Company }

public enum ChargeKind { Lodging, Restaurant, Other }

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

/// <summary>Lo que se puede guardar de un sello: nada secreto.</summary>
public sealed record SealFacts(string TaxId, string Serial, DateTime ExpiresAtUtc);

/// <summary>El sello leído, o la clave del texto que dice por qué no sirve.</summary>
public sealed record SealCheck(SealFacts? Facts, string? Problem);

/// <summary>Si un identificador fiscal está bien escrito.</summary>
public enum TaxIdCheck
{
    Invalid,

    /// <summary>La forma es correcta y el dígito verificador no cuadra: se confirma con el cliente.</summary>
    Doubtful,

    Valid
}

public enum InvoiceField { TaxId, Name, Regime, Use, PostalCode, Residence, Charges, Rates }

/// <summary>El negocio que factura.</summary>
public sealed record InvoiceIssuer(string TaxId, string Name, string Regime, string PostalCode, InvoiceRates Rates);

/// <summary>Las tasas del negocio, en por ciento.</summary>
public sealed record InvoiceRates(decimal Vat, decimal LodgingTax);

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

/// <summary>Una opción de un catálogo fiscal.</summary>
public sealed record InvoiceOption(string Code, string Name)
{
    public string Label => $"{Code} · {Name}";
}

public sealed record InvoiceRequest(InvoiceIssuer Issuer, InvoiceCustomer Customer, IReadOnlyList<InvoiceCharge> Charges);

/// <summary>Un dato que falta o no sirve.</summary>
public sealed record InvoiceProblem(InvoiceField Field, string Key)
{
    public string Message => InvoicingTexts.Get(Key);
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

/// <summary>Lo que se emitiría. Con algún problema no lleva documentos.</summary>
public sealed record InvoicePlan(IReadOnlyList<InvoiceDocument> Documents, IReadOnlyList<InvoiceProblem> Problems)
{
    /// <summary>Lo que conviene confirmar y no impide emitir.</summary>
    public IReadOnlyList<InvoiceProblem> Warnings { get; init; } = [];

    public bool IsReady => Problems.Count == 0;
}
