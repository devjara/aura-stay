using System.Globalization;
using System.Text;
using AuraStay.Invoicing;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Documents;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;

namespace AuraStay.Web.Features.Invoicing.Invoices.Services;

/// <summary>El XML y el PDF de una factura guardada. Se arman al pedirlos y no se guardan.</summary>
public static class InvoiceFiles
{
    public static InvoiceFileRequest RequestOf(InvoiceView invoice) => new(invoice.Issuer!, invoice.Document, invoice.CreatedAt)
    {
        Kind = KindOf(invoice),
        Currency = invoice.Currency,
        Extras = invoice.Extras,
        Period = invoice.Period,
        Related = invoice.Related
    };

    public static byte[] Xml(InvoiceView invoice, IInvoiceFileRules rules) => Encoding.UTF8.GetBytes(rules.Text(RequestOf(invoice)));

    /// <summary>Ej. <c>factura-prueba-20261231-1a2b3c4d.xml</c>, o con el folio fiscal si ya está timbrada. Nunca lleva datos del cliente.</summary>
    public static string NameOf(InvoiceView invoice, string extension) =>
        invoice.Stamp is { FiscalId: { } folio } stamp ? $"{(stamp.IsTest ? "factura-prueba" : "factura")}-{folio.ToLowerInvariant()}.{extension}"
            : string.Create(CultureInfo.InvariantCulture, $"factura-prueba-{invoice.CreatedAt:yyyyMMdd}-{invoice.Id.ToString("N")[^8..]}.{extension}");

    public static string TitleOf(InvoiceView invoice) => invoice.Type switch
    {
        InvoiceType.Global => $"{InvoicingTexts.Get("UiGlobalInvoice")} · {invoice.Document.Name}",
        InvoiceType.CreditNote => $"{InvoicingTexts.Get("UiCreditNote")} · {invoice.Document.Name}",
        _ => invoice.Document.Name
    };

    /// <summary>De dónde sale, y si ya no vale.</summary>
    public static string CaptionOf(InvoiceView invoice) => invoice.Status switch
    {
        InvoiceStatus.Cancelled => $"{invoice.AccountLabel} · {InvoicingTexts.Get("UiCancelled")}",
        InvoiceStatus.Discarded => $"{invoice.AccountLabel} · {InvoicingTexts.Get("UiDiscarded")}",
        _ => invoice.AccountLabel
    };

    public static InvoicePrint PrintOf(InvoiceView invoice, string propertyName, StampFacts? facts = null) => new(propertyName, invoice.Issuer!, invoice.Document, invoice.Country, invoice.Currency, facts?.IssuedAt ?? invoice.CreatedAt)
    {
        Stamp = facts, IsTest = invoice.Stamp?.IsTest ?? true,
        Kind = KindOf(invoice), Account = CaptionOf(invoice), Extras = invoice.Extras
    };

    public static byte[] Pdf(InvoiceView invoice, InvoicePrint print) =>
        PdfWriter.Write(InvoiceSheet.Draw(print), $"{TitleOf(invoice)} · {invoice.Document.Recipient.Name}");

    private static InvoiceFileKind KindOf(InvoiceView invoice) =>
        invoice.Type switch { InvoiceType.Global => InvoiceFileKind.Global, InvoiceType.CreditNote => InvoiceFileKind.CreditNote, _ => InvoiceFileKind.Invoice };
}
