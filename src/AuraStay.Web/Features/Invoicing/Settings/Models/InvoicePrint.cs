using AuraStay.Invoicing;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Features.Configuration.Appearance.Models;
using AuraStay.Web.Features.Configuration.Appearance.Services;

namespace AuraStay.Web.Features.Invoicing.Settings.Models;

/// <summary>Todo lo que va escrito en la hoja de una factura.</summary>
public sealed record InvoicePrint(string PropertyName, InvoiceIssuer Issuer, InvoiceDocument Document, string Country, string Currency, DateTime IssuedOn)
{
    public InvoiceFileKind Kind { get; init; }

    /// <summary>De qué cuenta sale.</summary>
    public string Account { get; init; } = "";

    public IReadOnlyList<InvoiceExtra> Extras { get; init; } = [];

    /// <summary>Lo que pide el país. <c>null</c> si todavía no lo sabemos.</summary>
    public IInvoicePrintRules? Rules { get; init; }

    /// <summary>La venta de ejemplo de los ajustes, no una factura guardada.</summary>
    public bool IsSample { get; init; }

    /// <summary>El folio, el QR y los sellos. <c>null</c> mientras no se timbre.</summary>
    public StampFacts? Stamp { get; init; }

    /// <summary>No tiene validez fiscal.</summary>
    public bool IsTest { get; init; } = true;

    public BrandSnapshot Brand { get; init; } = BrandSnapshot.None;
    public PrintLogo? Logo { get; init; }

    public string Title => InvoicingTexts.Get(Kind switch { InvoiceFileKind.Global => "UiGlobalInvoice", InvoiceFileKind.CreditNote => "UiCreditNote", _ => "UiPdfInvoice" });
}
