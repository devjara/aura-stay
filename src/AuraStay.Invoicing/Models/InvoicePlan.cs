namespace AuraStay.Invoicing.Models;

public enum InvoiceField { TaxId, Name, Regime, Use, PostalCode, Residence, Charges, Rates, Payment }

/// <summary>Un dato que falta o no sirve.</summary>
public sealed record InvoiceProblem(InvoiceField Field, string Key)
{
    public string Message => InvoicingTexts.Get(Key);
}

/// <summary>Lo que se emitiría. Con algún problema no lleva documentos.</summary>
public sealed record InvoicePlan(IReadOnlyList<InvoiceDocument> Documents, IReadOnlyList<InvoiceProblem> Problems)
{
    /// <summary>Lo que conviene confirmar y no impide emitir.</summary>
    public IReadOnlyList<InvoiceProblem> Warnings { get; init; } = [];

    public bool IsReady => Problems.Count == 0;
}
