using System.Globalization;
using System.Xml.Linq;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>El archivo de la factura visto antes de emitirla.</summary>
public sealed class InvoiceFileTests
{
    private static readonly XNamespace Cfdi = "http://www.sat.gob.mx/cfd/4";
    private static readonly XNamespace Local = "http://www.sat.gob.mx/implocal";
    private static readonly InvoiceIssuer Issuer = new("EKU9003173C9", "Escuela Kemper Urgate", "601", "42501", new InvoiceRates(16m, 3m));
    private static readonly DateTime At = new(2026, 12, 31, 14, 20, 0);

    private static IReadOnlyList<InvoiceFileLine> Write(string taxId, string name, params InvoiceExtra[] extras)
    {
        var rules = new MexicoInvoicing().File!;
        return rules.Write(Issuer, rules.Sample(Issuer, taxId, name), extras, At);
    }

    /// <summary>Los renglones que se enseñan forman un XML que se puede leer, sin importar lo que se escriba.</summary>
    private static XElement Read(IEnumerable<InvoiceFileLine> lines) =>
        XElement.Parse(string.Join("\n", lines).Replace("<cfdi:Comprobante ", $"<cfdi:Comprobante xmlns:cfdi=\"{Cfdi}\" xmlns:implocal=\"{Local}\" "));

    [Fact]
    public void The_file_is_valid_xml_even_with_symbols()
    {
        var file = Read(Write("URE180429TM6", "Pérez & <Hijos> \"SA\"\u0001", new InvoiceExtra("Área & obra", "<1>\u0002")));

        Assert.Equal("PÉREZ & <HIJOS> \"SA\"", (string?)file.Element(Cfdi + "Receptor")!.Attribute("Nombre"));
        var extra = file.Element(Cfdi + "Addenda")!.Element("Dato")!;
        Assert.Equal(("Área & obra", "<1>"), ((string)extra.Attribute("nombre")!, (string)extra.Attribute("valor")!));
    }

    /// <summary>El total es la suma del subtotal y de los dos impuestos, y cada uno va donde lo pide el SAT.</summary>
    [Fact]
    public void Amounts_add_up_and_the_lodging_tax_goes_apart()
    {
        var file = Read(Write("URE180429TM6", "Universidad"));
        var vat = file.Element(Cfdi + "Impuestos")!;
        var lodging = file.Element(Cfdi + "Complemento")!.Element(Local + "ImpuestosLocales")!;

        Assert.Equal(Number(file, "Total"), Number(file, "SubTotal") + Number(vat, "TotalImpuestosTrasladados") + Number(lodging, "TotaldeTraslados"));
        Assert.Equal("0.160000", (string?)vat.Element(Cfdi + "Traslados")!.Element(Cfdi + "Traslado")!.Attribute("TasaOCuota"));
        Assert.Equal("2026-12-31T14:20:00", (string?)file.Attribute("Fecha"));
    }

    /// <summary>Lo que pide la empresa se distingue del resto, y lo que falta por preguntar también.</summary>
    [Fact]
    public void Only_the_addenda_is_marked_as_extra()
    {
        var lines = Write("URE180429TM6", "Universidad", new("Orden de compra", null), new("Proveedor", "00871"));
        var extras = lines.Where(l => l.IsExtra).ToList();

        Assert.Equal(["<cfdi:Addenda", "<Dato", "<Dato", "</cfdi:Addenda"], extras.Select(l => l.Open));
        Assert.Equal([true, false], extras.Where(l => l.Open == "<Dato").Select(l => l.Values[1].IsAsked));
        Assert.DoesNotContain(lines.Where(l => !l.IsExtra), l => l.Values.Any(v => v.IsAsked));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("URE1", "Uni")]
    public void Half_written_data_can_be_previewed(string taxId, string name)
    {
        var lines = Write(taxId, name);

        Assert.Equal(taxId, (string?)Read(lines).Element(Cfdi + "Receptor")!.Attribute("Rfc"));
        Assert.DoesNotContain(lines, l => l.IsExtra);
    }

    private static decimal Number(XElement element, string name) => decimal.Parse(element.Attribute(name)!.Value, CultureInfo.InvariantCulture);
}
