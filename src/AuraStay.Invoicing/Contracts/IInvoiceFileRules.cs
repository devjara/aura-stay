using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Contracts;

/// <summary>El archivo oficial de una factura, visto antes de emitirla.</summary>
public interface IInvoiceFileRules
{
    /// <summary>Una venta de ejemplo a nombre de esa empresa, con las tasas del negocio. Admite datos a medio escribir.</summary>
    InvoiceDocument Sample(InvoiceIssuer issuer, string taxId, string name);

    /// <summary>El archivo sin timbrar, renglón por renglón, con lo que pide la empresa.</summary>
    IReadOnlyList<InvoiceFileLine> Write(InvoiceFileRequest request);

    /// <summary>El mismo archivo completo, para descargarlo. Lleva escrito que es de prueba.</summary>
    string Text(InvoiceFileRequest request);

    /// <summary>Solo lo que se firma y se manda a timbrar, sin lo que pide la empresa.</summary>
    string ToSign(InvoiceFileRequest request);
}
