namespace AuraStay.Invoicing.Models;

public enum InvoiceFileKind { Invoice, Global, CreditNote }

public enum GlobalPeriodLength { Day, Week, Month }

/// <summary>El periodo que junta una factura global.</summary>
public sealed record GlobalPeriod(GlobalPeriodLength Length, DateOnly From);

public enum RelationKind { Credit, Replacement }

/// <summary>La relación con otra factura. Sin <paramref name="FiscalId"/>, la otra todavía no está timbrada.</summary>
public sealed record InvoiceRelation(RelationKind Kind, string? FiscalId = null);

/// <summary>Lo que hace falta para escribir el archivo de una factura.</summary>
public sealed record InvoiceFileRequest(InvoiceIssuer Issuer, InvoiceDocument Document, DateTime IssuedAt)
{
    public InvoiceFileKind Kind { get; init; }
    public string Currency { get; init; } = "MXN";

    /// <summary>Los datos que pide la empresa.</summary>
    public IReadOnlyList<InvoiceExtra> Extras { get; init; } = [];

    /// <summary>Solo en la factura global.</summary>
    public GlobalPeriod? Period { get; init; }

    /// <summary>La factura de la que resta o a la que sustituye.</summary>
    public InvoiceRelation? Related { get; init; }
}
