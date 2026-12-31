using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>El XML del CFDI 4.0 sin sello ni timbre.</summary>
internal sealed class MexicoFile : IInvoiceFileRules
{
    private const string VatCode = "002";
    private const string ServiceUnit = "E48";
    private const string Taxed = "02";
    private const string NotTaxed = "01";
    private const decimal SamplePaid = 4640m;

    private static readonly XNamespace Cfdi = "http://www.sat.gob.mx/cfd/4";
    private static readonly XNamespace Local = "http://www.sat.gob.mx/implocal";

    public InvoiceDocument Sample(InvoiceIssuer issuer, string taxId, string name)
    {
        var regime = Rfc.Clean(taxId).Length == Rfc.PersonLength ? "612" : "601";
        var recipient = new InvoiceRecipient(Rfc.Clean(taxId), FiscalData.CleanName(name), regime, SatCatalog.UsesFor(regime)[0], issuer.PostalCode);
        var charge = new InvoiceCharge(ChargeKind.Lodging, InvoicingTexts.Get("UiSampleStay"), SamplePaid);
        return new InvoiceDocument("CFDI 4.0", recipient, [MexicoTaxes.Split(charge, issuer.Rates)]) { Payment = new PaymentTerms("04", SatCatalog.OnePayment) };
    }

    public IReadOnlyList<InvoiceFileLine> Write(InvoiceIssuer issuer, InvoiceDocument document, IReadOnlyList<InvoiceExtra> extras, DateTime issuedAt)
    {
        var lines = new List<InvoiceFileLine>();
        Flatten(Voucher(issuer, document, extras, issuedAt), 0, false, lines);
        return lines;
    }

    private static XElement Voucher(InvoiceIssuer issuer, InvoiceDocument document, IReadOnlyList<InvoiceExtra> extras, DateTime issuedAt)
    {
        var to = document.Recipient;
        var vat = document.Taxes.Where(t => t.Kind == TaxKind.Vat).ToList();
        var root = new XElement(Cfdi + "Comprobante",
            Value("Version", "4.0"),
            Value("Fecha", issuedAt.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)),
            document.Payment is { } form ? Value("FormaPago", form.Form) : null,
            Value("SubTotal", Money(document.Net)),
            Value("Moneda", "MXN"),
            Value("Total", Money(document.Total)),
            Value("TipoDeComprobante", "I"),
            Value("Exportacion", "01"),
            document.Payment is { } method ? Value("MetodoPago", method.Method) : null,
            Value("LugarExpedicion", issuer.PostalCode),
            new XElement(Cfdi + "Emisor", Value("Rfc", Rfc.Clean(issuer.TaxId)), Value("Nombre", FiscalData.CleanName(issuer.Name)), Value("RegimenFiscal", issuer.Regime)),
            new XElement(Cfdi + "Receptor", Value("Rfc", to.TaxId), Value("Nombre", to.Name), Value("DomicilioFiscalReceptor", to.PostalCode),
                to.ForeignCountry is { } country ? Value("ResidenciaFiscal", country) : null, to.ForeignTaxId is { } foreign ? Value("NumRegIdTrib", foreign) : null,
                Value("RegimenFiscalReceptor", to.Regime), Value("UsoCFDI", to.Use)),
            new XElement(Cfdi + "Conceptos", document.Lines.Select(Concept)));

        if (vat.Count > 0)
            root.Add(new XElement(Cfdi + "Impuestos", Value("TotalImpuestosTrasladados", Money(vat.Sum(t => t.Amount))), Transfers(vat)));
        if (document.Taxes.Where(t => t.Kind == TaxKind.LodgingTax).ToList() is { Count: > 0 } lodging)
            root.Add(new XElement(Cfdi + "Complemento", LocalTaxes(lodging)));
        if (extras.Count > 0)
            root.Add(new XElement(Cfdi + "Addenda", extras.Select(x => new XElement("Dato", Value("nombre", x.Label), Value("valor", x.Value ?? InvoicingTexts.Get("UiAddendaAskedFile"), x.Value is null)))));
        return root;
    }

    private static XElement Concept(InvoiceLine line)
    {
        var vat = line.Taxes.Where(t => t.Kind == TaxKind.Vat).ToList();
        return new XElement(Cfdi + "Concepto",
            Value("ClaveProdServ", line.Kind switch { ChargeKind.Lodging => "90111501", ChargeKind.Restaurant => "90101501", _ => "01010101" }),
            Value("Cantidad", "1"), Value("ClaveUnidad", ServiceUnit), Value("Descripcion", line.Description),
            Value("ValorUnitario", Money(line.Net)), Value("Importe", Money(line.Net)), Value("ObjetoImp", vat.Count > 0 ? Taxed : NotTaxed),
            vat.Count > 0 ? new XElement(Cfdi + "Impuestos", Transfers(vat)) : null);
    }

    private static XElement Transfers(IEnumerable<InvoiceTax> taxes) => new(Cfdi + "Traslados", taxes.Select(t => new XElement(Cfdi + "Traslado",
        Value("Base", Money(t.Base)), Value("Impuesto", VatCode), Value("TipoFactor", "Tasa"),
        Value("TasaOCuota", (t.Rate / 100m).ToString("0.000000", CultureInfo.InvariantCulture)), Value("Importe", Money(t.Amount)))));

    private static XElement LocalTaxes(IReadOnlyList<InvoiceTax> taxes) => new(Local + "ImpuestosLocales",
        Value("version", "1.0"), Value("TotaldeRetenciones", Money(0m)), Value("TotaldeTraslados", Money(taxes.Sum(t => t.Amount))),
        taxes.Select(t => new XElement(Local + "TrasladosLocales", Value("ImpLocTrasladado", "ISH"), Value("TasadeTraslado", Money(t.Rate)), Value("Importe", Money(t.Amount)))));

    private static void Flatten(XElement element, int depth, bool extra, List<InvoiceFileLine> lines)
    {
        var tag = element.Name.Namespace == Cfdi ? $"cfdi:{element.Name.LocalName}" : element.Name.Namespace == Local ? $"implocal:{element.Name.LocalName}" : element.Name.LocalName;
        var isExtra = extra || element.Name == Cfdi + "Addenda";
        var values = element.Attributes().Select(a => new InvoiceFileValue(a.Name.LocalName, a.ToString()[(a.Name.LocalName.Length + 1)..]) { IsAsked = a.Annotation<Asked>() is not null }).ToList();
        lines.Add(new InvoiceFileLine(depth, $"<{tag}", values, element.HasElements ? ">" : "/>") { IsExtra = isExtra });
        if (!element.HasElements)
            return;

        foreach (var child in element.Elements())
            Flatten(child, depth + 1, isExtra, lines);
        lines.Add(new InvoiceFileLine(depth, $"</{tag}", [], ">") { IsExtra = isExtra });
    }

    /// <summary>Un atributo sin los caracteres que un XML no admite.</summary>
    private static XAttribute Value(string name, string? value, bool asked = false)
    {
        var attribute = new XAttribute(name, string.Concat((value ?? "").Where(XmlConvert.IsXmlChar)));
        if (asked)
            attribute.AddAnnotation(new Asked());
        return attribute;
    }

    private static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Marca un dato que se pregunta en cada factura.</summary>
    private sealed class Asked;
}
