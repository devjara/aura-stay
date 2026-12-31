using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Contracts;

/// <summary>La factura que junta las ventas de quien no pidió la suya.</summary>
public interface IGlobalInvoiceRules
{
    /// <summary>A nombre de quién sale.</summary>
    InvoiceCustomer Customer { get; }
}
