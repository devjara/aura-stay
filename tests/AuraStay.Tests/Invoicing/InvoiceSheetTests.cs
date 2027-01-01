using AuraStay.Invoicing;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Documents;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>El diseño de la factura: nada se encima ni se sale de la hoja.</summary>
public sealed class InvoiceSheetTests
{
    private const double FiscalTop = 592;

    private static InvoicePrint Print(int lines, int extras = 0, string word = "Venta") => new("Cabañas del Mar", new InvoiceIssuer("EKU9003173C9", "ESCUELA KEMPER URGATE", "601", "42501", new InvoiceRates(0m, 0m)),
        new InvoiceDocument("CFDI 4.0", new InvoiceRecipient("URE180429TM6", "UNIVERSIDAD EJEMPLO", "601", "G03", "86991"),
            [.. Enumerable.Range(1, lines).Select(i => new InvoiceLine(ChargeKind.Lodging, $"{word} {i}", 100m, [new InvoiceTax(TaxKind.Vat, 100m, 16m, 16m), new InvoiceTax(TaxKind.LodgingTax, 100m, 3.5m, 3.5m)]))])
        { Payment = new PaymentTerms("01", "PUE") }, "MX", "MXN", new DateTime(2026, 12, 31, 18, 0, 0))
    {
        Rules = new MexicoInvoicing().Print, Account = "Restaurante · CHK-0002",
        Extras = [.. Enumerable.Range(1, extras).Select(i => new InvoiceExtra(string.Concat(Enumerable.Repeat("Dato ", 10)) + i, string.Concat(Enumerable.Repeat("valor ", 20))))]
    };

    private static List<SheetText> Texts(SheetPage page) => [.. page.Items.OfType<SheetText>()];

    public static TheoryData<int, int> Sizes()
    {
        var sizes = new TheoryData<int, int>();
        foreach (var lines in Enumerable.Range(1, 16).Append(60))
            foreach (var extras in new[] { 0, 1, 10 })
                sizes.Add(lines, extras);
        return sizes;
    }

    /// <summary>Con pocos o muchos conceptos, el total y lo que pide la empresa quedan arriba del recuadro de los sellos.</summary>
    [Theory]
    [MemberData(nameof(Sizes))]
    public void Nothing_overlaps_the_fiscal_block(int lines, int extras)
    {
        var sheet = InvoiceSheet.Draw(Print(lines, extras));
        var last = Texts(sheet.Last);
        var closing = last.Where(t => t.Text == InvoicingTexts.Get("UiTotal") || t.Text.StartsWith("Dato ") || t.Text.StartsWith("valor ") || t.Text.StartsWith("Venta "));

        Assert.All(closing, t => Assert.True(t.Y < FiscalTop, $"{t.Text} en {t.Y}"));
        Assert.Single(sheet.Pages.SelectMany(Texts), t => t.Text == InvoicingTexts.Get("UiTotal"));
        Assert.Equal(lines, sheet.Pages.SelectMany(Texts).Count(t => t.Text.StartsWith("Venta ")));
        Assert.All(sheet.Pages, page => Assert.All(Texts(page), t => Assert.InRange(t.Y, 0, Sheet.Height)));
    }

    /// <summary>Con el timbre más largo, el folio, los sellos y la cadena caben arriba del pie.</summary>
    [Fact]
    public void The_stamp_fits_above_the_footer()
    {
        var facts = new MexicoInvoicing().Stamp!.Read(SatSchema.RealStamped());
        var texts = Texts(InvoiceSheet.Draw(Print(3) with { Stamp = facts }).Last);
        var fiscal = texts.Where(t => t.Y > FiscalTop && t.Size < 9 && t.X < 200).ToList();

        Assert.Contains(texts, t => t.Text.Contains(facts.FiscalId));
        Assert.Contains(texts, t => t.Text == InvoicingTexts.Get("UiFileTest"));
        Assert.InRange(fiscal.Where(t => t.X > 100).Max(t => t.Y), FiscalTop + 60, 716);
        Assert.DoesNotContain(Texts(InvoiceSheet.Draw(Print(40) with { Stamp = facts, IsTest = false }).Pages[0]), t => t.Text == InvoicingTexts.Get("UiFileTest"));
    }

    /// <summary>Cada hoja dice que es de prueba y qué número es.</summary>
    [Fact]
    public void Every_page_is_marked_and_numbered()
    {
        var sheet = InvoiceSheet.Draw(Print(40));

        Assert.True(sheet.Pages.Count > 2);
        Assert.All(sheet.Pages.Select((page, i) => (Texts: Texts(page), i)), x =>
        {
            Assert.Single(x.Texts, t => t.Text == InvoicingTexts.Get("UiFileTest"));
            Assert.Single(x.Texts, t => t.Text == InvoicingTexts.Get("UiPdfPage", x.i + 1, sheet.Pages.Count));
        });
    }

    [Fact]
    public void A_long_description_stays_out_of_the_codes_column()
    {
        var sheet = InvoiceSheet.Draw(Print(3, word: string.Concat(Enumerable.Repeat("Hospedaje en cabaña frente al mar ", 6))));

        Assert.All(Texts(sheet.Pages[0]).Where(t => t is { X: 40, Size: 10.5 }), t => Assert.True(40 + Helvetica.Measure(t.Text, t.Size, t.Bold) < 300));
    }

    /// <summary>Un país que todavía no dice qué claves lleva imprime la hoja sin ellas.</summary>
    [Fact]
    public void A_country_without_print_rules_still_gets_its_sheet()
    {
        var texts = Texts(InvoiceSheet.Draw(Print(1) with { Rules = null }).Last).Select(t => t.Text).ToList();

        Assert.DoesNotContain(InvoicingTexts.Get("UiPdfCodes"), texts);
        Assert.DoesNotContain(InvoicingTexts.Get("UiPdfWords"), texts);
        Assert.Contains("$119.50", texts);
    }

    [Theory]
    [InlineData("3600", "MXN", "Tres mil seiscientos pesos 00/100 M.N.")]
    [InlineData("1", "MXN", "Un peso 00/100 M.N.")]
    [InlineData("0.5", "MXN", "Cero pesos 50/100 M.N.")]
    [InlineData("100", "MXN", "Cien pesos 00/100 M.N.")]
    [InlineData("1101.01", "MXN", "Mil ciento un pesos 01/100 M.N.")]
    [InlineData("21031.99", "MXN", "Veintiún mil treinta y un pesos 99/100 M.N.")]
    [InlineData("54230", "MXN", "Cincuenta y cuatro mil doscientos treinta pesos 00/100 M.N.")]
    [InlineData("1000000", "MXN", "Un millón de pesos 00/100 M.N.")]
    [InlineData("2500016.1", "MXN", "Dos millones quinientos mil dieciséis pesos 10/100 M.N.")]
    [InlineData("250", "USD", "Doscientos cincuenta 00/100 USD")]
    public void The_amount_is_written_in_words(string amount, string currency, string words) =>
        Assert.Equal(words, new MexicoInvoicing().Print!.InWords(decimal.Parse(amount, System.Globalization.CultureInfo.InvariantCulture), currency));
}
