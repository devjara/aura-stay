using System.Collections;
using System.Globalization;
using AuraStay.Invoicing;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Countries;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using Xunit;

namespace AuraStay.Tests.Invoicing;

public sealed class MexicoInvoicingTests
{
    private static readonly InvoiceIssuer Issuer =
        new("EKU9003173C9", "Escuela Kemper Urgate", "601", "42501", new InvoiceRates(16m, 3m));

    private static readonly InvoiceCustomer Company = new()
    {
        Kind = PartyKind.Company, Residence = "MX", TaxId = "eku-900317 3c9", Name = " Escuela  Kemper Urgate ",
        Regime = "601", PostalCode = "42501"
    };

    private static readonly InvoiceSettlement Transferred = new([new(PaymentMeans.Transfer, 7006m)]);

    private static InvoicePlan Plan(InvoiceCustomer customer, params InvoiceCharge[] charges) =>
        new MexicoInvoicing().Invoices!.Plan(new InvoiceRequest(Issuer, customer,
            charges.Length > 0 ? charges : [new(ChargeKind.Lodging, "Hospedaje, 3 noches", 6426m), new(ChargeKind.Restaurant, "Restaurante", 580m)]) { Settlement = Transferred });

    private static InvoicePlan Pay(CardKind? card, decimal owed, params InvoicePayment[] payments) =>
        new MexicoInvoicing().Invoices!.Plan(new InvoiceRequest(Issuer, Company, [new(ChargeKind.Lodging, "Hospedaje", 1000m)])
        {
            Settlement = new(payments) { Card = card, Owed = owed }
        });

    /// <summary>La factura lleva la forma con la que se cobró más, sumando los cobros iguales. Con dos iguales, la primera.</summary>
    [Fact]
    public void Payment_form_is_the_one_that_paid_the_most()
    {
        Assert.Equal(new PaymentTerms("01", "PUE"), Pay(null, 0m, new InvoicePayment(PaymentMeans.Cash, 1000m)).Documents[0].Payment);
        Assert.Equal("03", Pay(null, 0m, new(PaymentMeans.Card, 400m), new(PaymentMeans.Transfer, 600m)).Documents[0].Payment!.Form);
        Assert.Equal("01", Pay(null, 0m, new(PaymentMeans.Cash, 300m), new(PaymentMeans.Transfer, 400m), new(PaymentMeans.Cash, 300m)).Documents[0].Payment!.Form);
        Assert.Equal("03", Pay(null, 0m, new(PaymentMeans.Transfer, 500m), new(PaymentMeans.Cash, 500m)).Documents[0].Payment!.Form);
    }

    /// <summary>La terminal no dice si la tarjeta era de crédito o de débito: sin contestarlo no hay factura.</summary>
    [Fact]
    public void A_card_needs_its_kind()
    {
        var card = new InvoicePayment(PaymentMeans.Card, 1000m);
        Assert.Equal(new InvoiceProblem(InvoiceField.Payment, "CardKindMissing"), Assert.Single(Pay(null, 0m, card).Problems));
        Assert.Equal("04", Pay(CardKind.Credit, 0m, card).Documents[0].Payment!.Form);
        Assert.Equal("28", Pay(CardKind.Debit, 0m, card).Documents[0].Payment!.Form);
        Assert.Equal("01", Pay(CardKind.Debit, 0m, new InvoicePayment(PaymentMeans.Cash, 1000m)).Documents[0].Payment!.Form);
    }

    /// <summary>Mientras falte dinero, la forma queda por definir. Pagada y sin cobros, no se inventa ninguna.</summary>
    [Fact]
    public void What_is_still_owed_goes_in_installments()
    {
        Assert.Equal(new PaymentTerms("99", "PPD"), Pay(null, 700m, new InvoicePayment(PaymentMeans.Card, 300m)).Documents[0].Payment);
        Assert.Equal(new PaymentTerms("99", "PPD"), Pay(null, 1000m).Documents[0].Payment);
        Assert.Equal("PaymentMissing", Assert.Single(Pay(null, 0m).Problems).Key);
    }

    [Theory]
    [InlineData("EKU9003173C9", TaxIdCheck.Valid)]
    [InlineData("eku 900317-3c9", TaxIdCheck.Valid)]
    [InlineData("XAXX010101000", TaxIdCheck.Valid)]
    [InlineData("EKU9003173C8", TaxIdCheck.Doubtful)]
    [InlineData("EKU9013173C9", TaxIdCheck.Invalid)]
    [InlineData("EKU900317", TaxIdCheck.Invalid)]
    [InlineData("", TaxIdCheck.Invalid)]
    [InlineData(null, TaxIdCheck.Invalid)]
    public void Rfc_is_checked_by_shape_date_and_digit(string? rfc, TaxIdCheck expected) =>
        Assert.Equal(expected, new MexicoInvoicing().TaxIds.Check(rfc));

    /// <summary>Un RFC que existe como tal ya está limpio; uno mal escrito no llega a existir.</summary>
    [Fact]
    public void Rfc_only_exists_when_it_is_well_written()
    {
        var rfc = Rfc.Parse(" eku-900317 3c9 ");
        Assert.Equal(("EKU9003173C9", PartyKind.Company, false, true), (rfc?.Value, rfc?.Kind, rfc?.IsGeneric, rfc?.HasMatchingDigit));
        Assert.Equal(rfc, Rfc.Parse("EKU9003173C9"));
        Assert.Equal((Rfc.Public, Rfc.Foreign), (Rfc.Parse("xaxx010101000"), Rfc.Parse("xexx010101000")));
        Assert.Null(Rfc.Parse("EKU9013173C9"));
    }

    /// <summary>Cualquier principio de un RFC bueno se puede escribir; un carácter fuera de lugar, no.</summary>
    [Theory]
    [InlineData("EKU9003173C9")]
    [InlineData("CUSC850516316")]
    [InlineData("Ñ&A000229AB0")]
    [InlineData("XAXX010101000")]
    [InlineData("XEXX010101000")]
    public void Every_beginning_of_a_good_rfc_can_be_typed(string rfc)
    {
        var typing = new MexicoInvoicing().TaxIds.Typing;

        Assert.NotNull(Rfc.Parse(rfc));
        Assert.All(Enumerable.Range(0, rfc.Length + 1), length => Assert.Matches(typing.Prefix, rfc[..length]));
        Assert.All(rfc, c => Assert.Matches(typing.Allowed, c.ToString()));
    }

    [Theory]
    [InlineData("9")]
    [InlineData("EK9")]
    [InlineData("EKUAB")]
    [InlineData("EKU9A")]
    [InlineData("EKU902")]
    [InlineData("EKU9013")]
    [InlineData("EKU90034")]
    [InlineData("EKU900332")]
    [InlineData("EKU900317*")]
    [InlineData("EKU9003173CB")]
    [InlineData("EKU9003173C99")]
    public void A_misplaced_character_cannot_be_typed(string text) =>
        Assert.DoesNotMatch(new MexicoInvoicing().TaxIds.Typing.Prefix, text);

    /// <summary>El aviso dice qué lleva el RFC de quien se eligió.</summary>
    [Theory]
    [InlineData(PartyKind.Company, "EKU900317", "RfcInvalidCompany")]
    [InlineData(PartyKind.Person, "CUSC8505", "RfcInvalidPerson")]
    [InlineData(PartyKind.Company, "EKU*900317#3C9", "RfcInvalidCompany")]
    [InlineData(PartyKind.Person, "XAXX010101000", "RfcGeneric")]
    [InlineData(PartyKind.Company, "CUSC850516316", "RfcIsPerson")]
    public void A_bad_rfc_says_what_is_missing(PartyKind kind, string rfc, string problem) =>
        Assert.Equal(problem, Plan(Company with { Kind = kind, TaxId = rfc }).Problems.First(p => p.Field == InvoiceField.TaxId).Key);

    /// <summary>La nota de crédito suma lo devuelto y no inventa impuestos que la factura no tenía.</summary>
    [Theory]
    [InlineData(16, 3, 1000.01)]
    [InlineData(0, 3, 333.33)]
    [InlineData(16, 0, 0.01)]
    public void Credit_note_adds_up_to_the_refund(int vat, int lodgingTax, double refund)
    {
        var rules = new MexicoInvoicing().Invoices!;
        var original = Assert.Single(rules.Plan(new InvoiceRequest(Issuer, Company, [new(ChargeKind.Lodging, "Hospedaje", 6426m) { Rates = new(vat, lodgingTax) }]) { Settlement = Transferred }).Documents);
        var credit = rules.CreditNote(original, (decimal)refund, "Devolución");

        Assert.Equal(((decimal)refund, "G02"), (credit.Total, credit.Recipient.Use));
        Assert.True(vat > 0 || credit.Vat == 0m);
        Assert.Equal(original.Payment, credit.Payment);
    }

    /// <summary>Cada impuesto lleva su base y su tasa, y el documento los suma sin mezclar tasas.</summary>
    [Fact]
    public void Each_tax_carries_its_base_and_rate()
    {
        var document = Assert.Single(Plan(Company, new(ChargeKind.Lodging, "Hospedaje", 6426m), new(ChargeKind.Restaurant, "Restaurante", 580m),
            new(ChargeKind.Other, "Libro", 108m) { Rates = new(8m, 3m) }).Documents);

        Assert.Equal([new(TaxKind.Vat, 5400m, 16m, 864m), new(TaxKind.LodgingTax, 5400m, 3m, 162m)], document.Lines[0].Taxes);
        Assert.Equal([new(TaxKind.Vat, 5900m, 16m, 944m), new(TaxKind.Vat, 100m, 8m, 8m), new(TaxKind.LodgingTax, 5400m, 3m, 162m)], document.Taxes);
    }

    /// <summary>A tasa 0 el impuesto queda escrito y vale 0: el redondeo no puede inventar un centavo de IVA.</summary>
    [Fact]
    public void A_zero_rate_never_charges_a_cent()
    {
        for (var cents = 1; cents <= 20_000; cents += 7)
        {
            var line = MexicoTaxes.Split(new InvoiceCharge(ChargeKind.Lodging, "Hospedaje", cents / 100m), new InvoiceRates(0m, 3m));
            Assert.Equal((cents / 100m, 0m, 0m), (line.Total, line.Vat, line.Taxes[0].Rate));
        }
    }

    /// <summary>Con dos tasas de IVA, la nota lleva un renglón de cada una y suma exactamente lo devuelto.</summary>
    [Fact]
    public void Credit_note_keeps_each_rate_apart()
    {
        var rules = new MexicoInvoicing().Invoices!;
        var original = Assert.Single(Plan(Company, new(ChargeKind.Lodging, "Hospedaje", 6426m), new(ChargeKind.Restaurant, "Restaurante", 580m),
            new(ChargeKind.Other, "Libro", 108m) { Rates = new(8m, 0m) }).Documents);

        for (var cents = 1; cents <= 711_400; cents += 997)
        {
            var credit = rules.CreditNote(original, cents / 100m, "Devolución");
            Assert.Equal(cents / 100m, credit.Total);
            Assert.All(credit.Lines, l => Assert.True(l.Net >= 0m && l.Taxes.Count(t => t.Kind == TaxKind.Vat) == 1 && l.Taxes.All(t => t.Amount >= 0m && t.Base >= 0m)));
        }

        Assert.Equal(original.Taxes, rules.CreditNote(original, original.Total, "Devolución").Taxes);
    }

    [Fact]
    public void Company_invoice_splits_what_was_paid()
    {
        var plan = Plan(Company);

        Assert.True(plan.IsReady);
        var document = Assert.Single(plan.Documents);
        Assert.Equal((5900m, 944m, 162m, 7006m), (document.Net, document.Vat, document.LodgingTax, document.Total));
        Assert.Equal(new InvoiceRecipient("EKU9003173C9", "ESCUELA KEMPER URGATE", "601", "G03", "42501"), document.Recipient);
        Assert.Equal(0m, document.Lines[1].LodgingTax);
    }

    /// <summary>La factura suma lo cobrado, y cada impuesto queda a un centavo de su tasa.</summary>
    [Fact]
    public void Total_always_matches_what_was_paid()
    {
        for (var cents = 1; cents <= 20_000; cents += 7)
        {
            var line = MexicoTaxes.Split(new InvoiceCharge(ChargeKind.Lodging, "Hospedaje", cents / 100m), Issuer.Rates);
            Assert.Equal(cents / 100m, line.Total);
            Assert.InRange(line.Vat - line.Net * 0.16m, -0.015m, 0.015m);
        }
    }

    /// <summary>Quien vive en Brasil o Argentina no necesita RFC y paga los mismos impuestos.</summary>
    [Theory]
    [InlineData("BR", PartyKind.Person, "X1234567")]
    [InlineData("AR", PartyKind.Company, "30-71234567-1")]
    public void Customer_living_abroad_uses_the_foreign_rfc(string country, PartyKind kind, string id)
    {
        var plan = Plan(new InvoiceCustomer { Kind = kind, Residence = country, TaxId = id, Name = "Cliente Ejemplo" });

        var document = Assert.Single(plan.Documents);
        Assert.Equal(new InvoiceRecipient(Rfc.Foreign.Value, "CLIENTE EJEMPLO", "616", "S01", "42501") { ForeignCountry = country, ForeignTaxId = id }, document.Recipient);
        Assert.Equal(7006m, document.Total);
        Assert.Equal(944m, document.Vat);
    }

    [Fact]
    public void Customer_living_abroad_needs_name_and_document()
    {
        var plan = Plan(new InvoiceCustomer { Residence = "BR" });
        Assert.Empty(plan.Documents);
        Assert.Equal([InvoiceField.Name, InvoiceField.TaxId], plan.Problems.Select(p => p.Field));
    }

    /// <summary>Con «Público en general» en una factura suelta, el SAT pediría los datos de la global.</summary>
    [Fact]
    public void Person_without_rfc_keeps_their_name()
    {
        var recipient = Assert.Single(Plan(new InvoiceCustomer { Residence = "MX", Name = " Laura  Soto " }).Documents).Recipient;
        Assert.Equal(new InvoiceRecipient(Rfc.Public.Value, "LAURA SOTO", "616", "S01", "42501"), recipient);
    }

    [Theory]
    [InlineData(null, "NameMissing")]
    [InlineData("Público en general", "NameIsPublic")]
    [InlineData("PUBLICO  EN GENERAL", "NameIsPublic")]
    public void Only_the_global_invoice_goes_to_the_general_public(string? name, string problem)
    {
        Assert.Equal(problem, Assert.Single(Plan(new InvoiceCustomer { Residence = "MX", Name = name }).Problems).Key);
        Assert.Equal("PUBLICO EN GENERAL", Assert.Single(Plan(new MexicoInvoicing().Global!.Customer).Documents).Recipient.Name);
    }

    [Fact]
    public void An_unknown_country_is_not_invoiced() =>
        Assert.Equal(InvoiceField.Residence, Assert.Single(Plan(new InvoiceCustomer { Residence = "??", Name = "Cliente", TaxId = "X1" }).Problems).Field);

    /// <summary>Hay RFC reales cuyo dígito no cuadra: se avisa y decide el SAT.</summary>
    [Fact]
    public void Doubtful_rfc_warns_without_blocking()
    {
        var plan = Plan(Company with { TaxId = "EKU9003173C8" });
        Assert.True(plan.IsReady);
        Assert.Equal("RfcDoubtful", Assert.Single(plan.Warnings).Key);
    }

    [Theory]
    [InlineData("Hotel Ejemplo S.A. de C.V.")]
    [InlineData("Hotel Ejemplo, SA DE CV")]
    [InlineData("Hotel Ejemplo S. de R.L. de C.V.")]
    [InlineData("Hotel Ejemplo S.C.")]
    public void Company_name_goes_without_its_legal_type(string name) =>
        Assert.Equal("NameHasSuffix", Assert.Single(Plan(Company with { Name = name }).Problems).Key);

    [Theory]
    [InlineData("Casa Lisa")]
    [InlineData("Grupo Basc")]
    [InlineData("Operadora SACV")]
    public void Name_that_only_looks_like_a_legal_type_is_accepted(string name) =>
        Assert.True(Plan(Company with { Name = name }).IsReady);

    [Fact]
    public void Missing_data_is_reported_field_by_field()
    {
        var plan = Plan(new InvoiceCustomer { Kind = PartyKind.Company, Residence = "MX", TaxId = "ABC", PostalCode = "123" });
        Assert.Equal([InvoiceField.TaxId, InvoiceField.Name, InvoiceField.Regime, InvoiceField.PostalCode], plan.Problems.Select(p => p.Field));
    }

    [Fact]
    public void Person_regime_does_not_fit_a_company() =>
        Assert.Equal("RegimeInvalid", Assert.Single(Plan(Company with { Regime = "612" }).Problems).Key);

    [Fact]
    public void Salaried_person_cannot_deduct_the_stay()
    {
        var person = new InvoiceCustomer { Residence = "MX", TaxId = "CUSC850516316", Name = "Cliente Ejemplo", Regime = "605", PostalCode = "10740" };
        Assert.Equal("S01", Assert.Single(Plan(person).Documents).Recipient.Use);
        Assert.Contains(Plan(person with { Use = "G03" }).Problems, p => p.Key == "UseInvalid");
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    [InlineData(10.005)]
    public void Charge_must_be_real_money(double paid) =>
        Assert.Contains(Plan(Company, new InvoiceCharge(ChargeKind.Other, "Extra", (decimal)paid)).Problems, p => p.Key == "ChargesInvalid");

    [Fact]
    public void Only_finished_countries_are_offered()
    {
        IInvoicingCountries countries = InvoicingCountries.BuiltIn;
        Assert.Equal("RFC", countries.Find("mx")?.TaxIds.Name);
        Assert.Equal("MX", countries.Default.Country);
        Assert.Null(countries.Find("BR"));
        Assert.Null(countries.Find(null));
    }
}

public sealed class InvoicingTextsTests
{
    private static Dictionary<string, string> Texts(string culture) =>
        InvoicingTexts.Resources.GetResourceSet(culture == "" ? CultureInfo.InvariantCulture : CultureInfo.GetCultureInfo(culture), true, false)!
            .Cast<DictionaryEntry>().ToDictionary(e => (string)e.Key, e => (string)e.Value!);

    /// <summary>Un idioma a medias mezclaría dos lenguas en la misma pantalla.</summary>
    [Fact]
    public void Every_language_has_the_same_texts()
    {
        var spanish = Texts("");
        var portuguese = Texts("pt");
        Assert.Equal(spanish.Keys.Order(), portuguese.Keys.Order());
        Assert.All(portuguese.Values.Concat(spanish.Values), text => Assert.False(string.IsNullOrWhiteSpace(text)));
    }

    [Fact]
    public void Problem_speaks_the_language_of_the_reader()
    {
        var before = CultureInfo.CurrentUICulture;
        try
        {
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("pt-BR");
            Assert.Equal("Escolha onde o cliente mora.", new InvoiceProblem(InvoiceField.Residence, "ResidenceMissing").Message);
            CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
            Assert.Equal("Elige dónde vive el cliente.", new InvoiceProblem(InvoiceField.Residence, "ResidenceMissing").Message);
        }
        finally { CultureInfo.CurrentUICulture = before; }
    }

    /// <summary>
    /// Un texto que falta solo se descubriría al abrir esa pantalla.
    /// </summary>
    [Fact]
    public void Every_text_used_by_the_screens_exists()
    {
        var root = AppContext.BaseDirectory;
        while (!File.Exists(Path.Combine(root, "AuraStay.sln")))
            root = Path.GetDirectoryName(root)!;

        var folder = Path.Combine(root, "src", "AuraStay.Web", "Features", "Invoicing");
        var used = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories).Where(f => f.EndsWith(".razor") || f.EndsWith(".cs"))
            .SelectMany(f => System.Text.RegularExpressions.Regex.Matches(File.ReadAllText(f), "\"((?:Ui|Err)[A-Z][A-Za-z]+)\"").Select(m => m.Groups[1].Value))
            .Distinct().ToList();

        Assert.True(used.Count > 50);
        Assert.Empty(used.Except(Texts("").Keys.Select(k => k.EndsWith("_MX") ? k[..^3] : k)));
    }

    /// <summary>Lo que dice un país lo tiene que decir cada uno: si falta, la pantalla se cae al abrirla ahí.</summary>
    [Fact]
    public void Every_country_has_its_own_texts()
    {
        var keys = Texts("").Keys.ToHashSet();
        var own = keys.Where(k => k.Contains('_')).Select(k => k[..^3]).Distinct().ToList();

        Assert.NotEmpty(own);
        foreach (var rules in InvoicingCountries.BuiltIn.All)
            Assert.Empty(own.Where(k => (rules.Seal is not null || !k.Contains("Seal")) && (rules.Global is not null || !k.Contains("Global")))
                .Select(k => $"{k}_{rules.Country}").Except(keys));
    }

    /// <summary>
    /// Mientras el RFC no esté completo se ofrecen todos los regímenes; después, solo los que le tocan.
    /// </summary>
    [Theory]
    [InlineData("", 19, true, true)]
    [InlineData("eku9003173", 19, true, true)]
    [InlineData("eku9003173c9", 8, true, false)]
    [InlineData("CUSC850516316", 13, false, true)]
    public void Regimes_follow_the_tax_id(string taxId, int count, bool company, bool person)
    {
        var rules = new MexicoInvoicing();
        var codes = rules.Catalog.RegimesFor(rules.TaxIds.KindOf(taxId)).Select(r => r.Code).ToList();
        Assert.Equal((count, company, person), (codes.Count, codes.Contains("601"), codes.Contains("612")));
    }

    [Fact]
    public void Every_regime_has_a_name() =>
        Assert.All(SatCatalog.Regimes, r => Assert.NotEqual("", r.Name));
}
