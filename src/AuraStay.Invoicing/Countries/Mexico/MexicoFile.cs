using System.Globalization;
using System.Xml;
using System.Xml.Linq;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>El XML del CFDI 4.0 sin sello ni timbre.</summary>
internal sealed class MexicoFile : IInvoiceFileRules
{
    internal const string Declaration = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>";
    private const string VatCode = "002";
    private const int MaxReference = 100;
    private const string Taxed = "02";
    private const string NotTaxed = "01";
    private const decimal SamplePaid = 4640m;

    private static readonly MexicoPrint Print = new();
    internal static readonly XNamespace Cfdi = "http://www.sat.gob.mx/cfd/4";
    private static readonly XNamespace Local = "http://www.sat.gob.mx/implocal";
    private static readonly XNamespace Schema = "http://www.w3.org/2001/XMLSchema-instance";

    public InvoiceDocument Sample(InvoiceIssuer issuer, string taxId, string name)
    {
        var regime = Rfc.Clean(taxId).Length == Rfc.PersonLength ? "612" : "601";
        var recipient = new InvoiceRecipient(Rfc.Clean(taxId), FiscalData.CleanName(name), regime, SatCatalog.UsesFor(regime)[0], issuer.PostalCode);
        var charge = new InvoiceCharge(ChargeKind.Lodging, InvoicingTexts.Get("UiSampleStay"), SamplePaid);
        return new InvoiceDocument("CFDI 4.0", recipient, [MexicoTaxes.Split(charge, issuer.Rates)]) { Payment = new PaymentTerms("04", SatCatalog.OnePayment) };
    }

    public IReadOnlyList<InvoiceFileLine> Write(InvoiceFileRequest request) => Lines(WithAddenda(request));

    /// <summary>Un archivo renglón por renglón.</summary>
    internal static IReadOnlyList<InvoiceFileLine> Lines(XElement root)
    {
        var lines = new List<InvoiceFileLine>();
        Flatten(root, 0, false, lines);
        return lines;
    }

    public string Text(InvoiceFileRequest request) =>
        $"{Declaration}\n{new XComment($" {InvoicingTexts.Get("UiFileTest")} ")}\n{Declare(WithAddenda(request))}\n";

    public string ToSign(InvoiceFileRequest request) => request.Related is { FiscalId: null }
        ? throw new InvalidOperationException(InvoicingTexts.Get("ErrRelatedUnstamped"))
        : $"{Declaration}\n{Declare(Voucher(request))}";

    /// <summary>Le pone al archivo los esquemas que usa.</summary>
    private static XElement Declare(XElement root)
    {
        var places = $"{Cfdi} http://www.sat.gob.mx/sitio_internet/cfd/4/cfdv40.xsd";
        if (root.Descendants(Local + "ImpuestosLocales").Any())
        {
            root.Add(new XAttribute(XNamespace.Xmlns + "implocal", Local));
            places += $" {Local} http://www.sat.gob.mx/sitio_internet/cfd/implocal/implocal.xsd";
        }
        root.Add(new XAttribute(XNamespace.Xmlns + "cfdi", Cfdi), new XAttribute(XNamespace.Xmlns + "xsi", Schema), new XAttribute(Schema + "schemaLocation", places));
        return root;
    }

    /// <summary>Lo que recibe el cliente: el comprobante y, fuera de lo que se firma, lo que pide su empresa.</summary>
    private static XElement WithAddenda(InvoiceFileRequest request) => AddAddenda(Voucher(request), request.Extras);

    internal static XElement AddAddenda(XElement root, IReadOnlyList<InvoiceExtra> extras)
    {
        if (extras.Count > 0)
            root.Add(new XElement(Cfdi + "Addenda", extras.Select(x => new XElement("Dato", Value("nombre", x.Label), Value("valor", x.Value ?? InvoicingTexts.Get("UiAddendaAskedFile"), x.Value is null)))));
        return root;
    }

    private static XElement Voucher(InvoiceFileRequest request)
    {
        var (issuer, document, issuedAt) = request;
        var to = document.Recipient;
        var vat = document.Taxes.Where(t => t.Kind == TaxKind.Vat).ToList();
        var root = new XElement(Cfdi + "Comprobante",
            Value("Version", "4.0"),
            Value("Fecha", issuedAt.ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture)),
            document.Payment is { } form ? Value("FormaPago", form.Form) : null,
            Value("SubTotal", Money(document.Net)),
            Value("Moneda", request.Currency),
            Value("Total", Money(document.Total)),
            Value("TipoDeComprobante", request.Kind == InvoiceFileKind.CreditNote ? "E" : "I"),
            Value("Exportacion", "01"),
            document.Payment is { } method ? Value("MetodoPago", method.Method) : null,
            Value("LugarExpedicion", issuer.PostalCode),
            request.Period is { } period ? Global(period) : null,
            request.Related is { } related ? Relation(related) : null,
            new XElement(Cfdi + "Emisor", Value("Rfc", Rfc.Clean(issuer.TaxId)), Value("Nombre", FiscalData.CleanName(issuer.Name)), Value("RegimenFiscal", issuer.Regime)),
            new XElement(Cfdi + "Receptor", Value("Rfc", to.TaxId), Value("Nombre", to.Name), Value("DomicilioFiscalReceptor", to.PostalCode),
                to.ForeignCountry is { } country ? Value("ResidenciaFiscal", SatCountries.CodeOf(country)) : null,
                to.ForeignTaxId is { } foreign && SatCountries.AcceptsTaxId(to.ForeignCountry, foreign) ? Value("NumRegIdTrib", foreign) : null,
                Value("RegimenFiscalReceptor", to.Regime), Value("UsoCFDI", to.Use)),
            new XElement(Cfdi + "Conceptos", document.Lines.Select(line => Concept(line, request.Kind))));

        if (vat.Count > 0)
            root.Add(new XElement(Cfdi + "Impuestos", Value("TotalImpuestosTrasladados", Money(vat.Sum(t => t.Amount))), Transfers(vat)));
        if (document.Taxes.Where(t => t.Kind == TaxKind.LodgingTax).ToList() is { Count: > 0 } lodging)
            root.Add(new XElement(Cfdi + "Complemento", LocalTaxes(lodging)));
        return root;
    }

    private static XElement Relation(InvoiceRelation related) => new(Cfdi + "CfdiRelacionados",
        Value("TipoRelacion", related.Kind == RelationKind.Credit ? "01" : "04"),
        new XElement(Cfdi + "CfdiRelacionado", Value("UUID", related.FiscalId ?? InvoicingTexts.Get("UiRelatedPending"), related.FiscalId is null)));

    private static XElement Global(GlobalPeriod period) => new(Cfdi + "InformacionGlobal",
        Value("Periodicidad", period.Length switch { GlobalPeriodLength.Day => "01", GlobalPeriodLength.Week => "02", _ => "04" }),
        Value("Meses", period.From.ToString("MM", CultureInfo.InvariantCulture)), Value("Año", period.From.ToString("yyyy", CultureInfo.InvariantCulture)));

    private static XElement Concept(InvoiceLine line, InvoiceFileKind kind)
    {
        var isGlobal = kind == InvoiceFileKind.Global;
        var codes = Print.CodesOf(line.Kind, kind);
        var vat = line.Taxes.Where(t => t.Kind == TaxKind.Vat).ToList();
        return new XElement(Cfdi + "Concepto",
            Value("ClaveProdServ", codes.Product),
            isGlobal ? Value("NoIdentificacion", Reference(line.Description)) : null,
            Value("Cantidad", "1"), Value("ClaveUnidad", codes.Unit), Value("Descripcion", isGlobal ? "Venta" : line.Description),
            Value("ValorUnitario", Money(line.Net)), Value("Importe", Money(line.Net)), Value("ObjetoImp", vat.Count > 0 ? Taxed : NotTaxed),
            vat.Count > 0 ? new XElement(Cfdi + "Impuestos", Transfers(vat)) : null);
    }

    private static string Reference(string label) => label.Length > MaxReference ? label[..MaxReference] : label;

    private static XElement Transfers(IEnumerable<InvoiceTax> taxes) => new(Cfdi + "Traslados", taxes.Select(t => new XElement(Cfdi + "Traslado",
        Value("Base", Money(t.Base)), Value("Impuesto", VatCode), Value("TipoFactor", "Tasa"),
        Value("TasaOCuota", (t.Rate / 100m).ToString("0.000000", CultureInfo.InvariantCulture)), Value("Importe", Money(t.Amount)))));

    private static XElement LocalTaxes(IReadOnlyList<InvoiceTax> taxes) => new(Local + "ImpuestosLocales",
        Value("version", "1.0"), Value("TotaldeRetenciones", Money(0m)), Value("TotaldeTraslados", Money(taxes.Sum(t => t.Amount))),
        taxes.Select(t => new XElement(Local + "TrasladosLocales", Value("ImpLocTrasladado", "ISH"), Value("TasadeTraslado", Money(t.Rate)), Value("Importe", Money(t.Amount)))));

    private static void Flatten(XElement element, int depth, bool extra, List<InvoiceFileLine> lines)
    {
        var tag = element.Name.Namespace == Cfdi ? $"cfdi:{element.Name.LocalName}" : element.Name.Namespace == Local ? $"implocal:{element.Name.LocalName}"
            : element.Name.Namespace == MexicoStamp.Stamp ? $"tfd:{element.Name.LocalName}" : element.Name.LocalName;
        var isExtra = extra || element.Name == Cfdi + "Addenda";
        var values = element.Attributes().Where(a => !a.IsNamespaceDeclaration && a.Name.Namespace != Schema).Select(a => new InvoiceFileValue(a.Name.LocalName, a.ToString()[(a.Name.LocalName.Length + 1)..]) { IsAsked = a.Annotation<Asked>() is not null }).ToList();
        lines.Add(new InvoiceFileLine(depth, $"<{tag}", values, element.HasElements ? ">" : "/>") { IsExtra = isExtra });
        if (!element.HasElements)
            return;

        foreach (var child in element.Elements())
            Flatten(child, depth + 1, isExtra, lines);
        lines.Add(new InvoiceFileLine(depth, $"</{tag}", [], ">") { IsExtra = isExtra });
    }

    /// <summary>Un atributo sin los caracteres que un XML no admite ni la barra, que el SAT usa para separar los datos al firmar.</summary>
    private static XAttribute Value(string name, string? value, bool asked = false)
    {
        var attribute = new XAttribute(name, string.Concat((value ?? "").Replace('|', ' ').Where(XmlConvert.IsXmlChar)));
        if (asked)
            attribute.AddAnnotation(new Asked());
        return attribute;
    }

    private static string Money(decimal value) => value.ToString("0.00", CultureInfo.InvariantCulture);

    /// <summary>Marca un dato que se pregunta en cada factura.</summary>
    private sealed class Asked;
}
