using System.Text;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Invoices.Services;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>Los archivos que se descargan de una factura preparada.</summary>
public sealed class InvoiceFilesTests
{
    private static InvoiceView Invoice(int lines, params InvoiceExtra[] extras)
    {
        var document = new InvoiceDocument("CFDI 4.0", new InvoiceRecipient("URE180429TM6", "UNIVERSIDAD EJEMPLO", "601", "G03", "86991"),
            [.. Enumerable.Range(1, lines).Select(i => new InvoiceLine(ChargeKind.Restaurant, $"Venta {i}", 100m, [new InvoiceTax(TaxKind.Vat, 100m, 16m, 16m)]))])
        { Payment = new PaymentTerms("01", "PUE") };
        return new InvoiceView(Guid.CreateVersion7(), InvoiceStatus.Prepared, "General", "Restaurante · CHK-0002", "MXN", new DateTime(2026, 12, 31, 18, 0, 0), null, document)
        {
            Country = "MX", Extras = extras, Issuer = new InvoiceIssuer("EKU9003173C9", "ESCUELA KEMPER URGATE", "601", "42501", new InvoiceRates(0m, 0m))
        };
    }

    private static string Pdf(InvoiceView invoice) => Encoding.ASCII.GetString(InvoiceFiles.Pdf(invoice, InvoiceFiles.PrintOf(invoice, "Cabañas") with { Rules = new MexicoInvoicing().Print }));

    private static string Hex(string text) => Convert.ToHexString(Encoding.Latin1.GetBytes(text));

    [Fact]
    public void The_pdf_has_the_total_the_customer_and_the_test_mark()
    {
        var file = Pdf(Invoice(1, new InvoiceExtra("Orden", "OC-77")));

        Assert.All(["$116.00", "UNIVERSIDAD EJEMPLO", "Orden: OC-77", AuraStay.Invoicing.InvoicingTexts.Get("UiFileTest")], text => Assert.Contains(Hex(text), file));
        Assert.Contains("/Count 1", file);
    }

    /// <summary>Una global larga pasa de hoja, y cada hoja dice que es de prueba.</summary>
    [Fact]
    public void A_long_invoice_continues_on_marked_pages()
    {
        var file = Pdf(Invoice(80));
        var pages = file.Split("/Type /Page ").Length - 1;

        Assert.True(pages > 1);
        Assert.Equal(pages, file.Split(Hex(AuraStay.Invoicing.InvoicingTexts.Get("UiFileTest"))).Length - 1);
        Assert.Contains(Hex("Venta 80"), file);
    }

    /// <summary>El nombre del archivo no lleva datos del cliente.</summary>
    [Fact]
    public void The_file_name_says_it_is_a_test_and_not_whose()
    {
        var name = InvoiceFiles.NameOf(Invoice(1), "xml");

        Assert.Matches("^factura-prueba-20261231-[0-9a-f]{8}\\.xml$", name);
        Assert.Contains("URE180429TM6", Encoding.UTF8.GetString(InvoiceFiles.Xml(Invoice(1), new MexicoInvoicing().File!)));
    }
}
