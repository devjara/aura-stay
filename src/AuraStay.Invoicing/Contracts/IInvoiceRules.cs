using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Contracts;

/// <summary>Cómo se arman y se corrigen los documentos de un país.</summary>
public interface IInvoiceRules
{
    /// <summary>Si las empresas pueden pedir datos suyos en la factura, ej. la adenda de México.</summary>
    bool HasAddenda { get; }

    /// <summary>Lo que le falta al negocio para poder facturar.</summary>
    IReadOnlyList<InvoiceProblem> CheckIssuer(InvoiceIssuer issuer);

    /// <summary>Los documentos que salen de una cuenta, uno o varios, o lo que falta para emitirlos.</summary>
    InvoicePlan Plan(InvoiceRequest request);

    /// <summary>La nota de crédito por una parte de una factura, con sus impuestos en proporción.</summary>
    InvoiceDocument CreditNote(InvoiceDocument original, decimal amount, string description);

    /// <summary>La clave oficial de un motivo de cancelación.</summary>
    string CancelCode(CancelReason reason);
}
