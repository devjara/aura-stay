using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Contracts;

/// <summary>Lo que el país pide ver en la hoja impresa, además de los importes.</summary>
public interface IInvoicePrintRules
{
    /// <summary>Las claves oficiales de un renglón.</summary>
    InvoiceLineCodes CodesOf(ChargeKind charge, InvoiceFileKind kind);

    /// <summary>Cómo llama el país a ese documento, ej. «Ingreso».</summary>
    string TypeOf(InvoiceFileKind kind);

    /// <summary>El importe con letra, en el idioma del país.</summary>
    string InWords(decimal amount, string currency);
}
