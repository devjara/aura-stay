using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Contracts;

/// <summary>Lo que pasa con una factura después de firmarla.</summary>
public interface IStampRules
{
    /// <summary>Pone en el archivo firmado el timbre que dio el proveedor. Nada si no es de esa factura.</summary>
    StampedFile? Attach(string signedFile, string stamp);

    /// <summary>Lo que se imprime de una factura timbrada.</summary>
    StampFacts Read(string stampedFile);

    /// <summary>El archivo timbrado, renglón por renglón, con lo que pide la empresa.</summary>
    IReadOnlyList<InvoiceFileLine> Write(string stampedFile, IReadOnlyList<InvoiceExtra> extras);

    /// <summary>El archivo timbrado que recibe el cliente, con lo que pide su empresa fuera de lo firmado.</summary>
    string Text(string stampedFile, IReadOnlyList<InvoiceExtra> extras);

    /// <summary>Qué dato del cliente señala un rechazo. Nada si no es de sus datos.</summary>
    InvoiceField? FieldOf(string reason);
}
