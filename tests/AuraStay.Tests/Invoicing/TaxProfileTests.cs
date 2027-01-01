using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>Lo que un negocio puede elegir en Impuestos y la cuenta de ejemplo.</summary>
public sealed class TaxProfileTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);
    private static readonly TaxProfile Mexico = new("MX", "06700", 16m) { Rules = new MexicoInvoicing().Rates, PostalCodeLength = 5, DepositPercent = 30m };
    private static readonly TaxProfile Taxed = Mexico with { LodgingTaxMode = LodgingTaxMode.Added, LodgingTaxPercent = 3.5m, LodgingTaxLaw = "Artículo 162" };

    /// <summary>La tasa de 8 % pide código postal de la franja, aviso presentado y que el estímulo siga vigente.</summary>
    [Theory]
    [InlineData("06700", 16, false, 2026, true)]
    [InlineData("06700", 8, true, 2026, false)]
    [InlineData("22000", 8, false, 2026, false)]
    [InlineData("22000", 8, true, 2026, true)]
    [InlineData("22000", 16, false, 2026, true)]
    [InlineData("77000", 8, true, 2027, true)]
    [InlineData("77500", 8, true, 2026, false)]
    [InlineData("22000", 8, true, 2028, false)]
    [InlineData("22000", 10, true, 2026, false)]
    [InlineData("220", 16, false, 2026, false)]
    public void The_vat_is_one_the_law_allows(string postalCode, int vat, bool notice, int year, bool valid) =>
        Assert.Equal(valid, (Mexico with { PostalCode = postalCode, Vat = vat, BorderNotice = notice }).ProblemsOn(new DateOnly(year, 6, 1)).Count == 0);

    [Theory]
    [InlineData("06700", "Ciudad de México")]
    [InlineData("22000", "Baja California")]
    [InlineData("77500", "Quintana Roo")]
    [InlineData("00000", null)]
    [InlineData("77", null)]
    public void The_state_comes_from_the_postal_code(string postalCode, string? state) => Assert.Equal(state, (Mexico with { PostalCode = postalCode }).State);

    [Fact]
    public void The_lodging_tax_needs_a_rate_and_its_law_only_when_it_is_charged()
    {
        Assert.Empty(Mexico.ProblemsOn(Today));
        Assert.Empty(Taxed.ProblemsOn(Today));
        Assert.Equal([TaxField.LodgingTax, TaxField.Law], (Taxed with { LodgingTaxPercent = 0m, LodgingTaxLaw = " " }).ProblemsOn(Today).Select(p => p.Field));
        Assert.Empty((Taxed with { LodgingTaxPercent = 0m, LodgingTaxLaw = "", Sells = BusinessSales.Restaurant }).ProblemsOn(Today));
        Assert.Equal([TaxField.Meals], (Taxed with { MealsPerGuestNight = 0m }).ProblemsOn(Today).Select(p => p.Field));
    }

    /// <summary>En un país sin reglas el IVA se escribe y no se pide código postal ni ley.</summary>
    [Fact]
    public void A_country_without_rules_takes_a_written_rate()
    {
        var abroad = new TaxProfile("UY", "", 22m) { LodgingTaxMode = LodgingTaxMode.Included, LodgingTaxPercent = 2m };

        Assert.Empty(abroad.ProblemsOn(Today));
        Assert.NotEmpty((abroad with { Vat = 101m }).ProblemsOn(Today));
    }

    [Fact]
    public void The_example_splits_a_night_and_a_table()
    {
        var example = TaxExample.Create(Taxed, 1000m, 464m);

        Assert.Equal((1000m, 400m, 224m, 35m, 1659m), (example.Lodging, example.Restaurant, example.Vat, example.LodgingTax, example.Total));
        Assert.Equal((358.50m, 1300.50m), (example.Deposit, example.Balance));
    }

    [Fact]
    public void The_example_follows_what_the_business_sells()
    {
        var meals = TaxExample.Create(Taxed with { MealsPerGuestNight = 150m }, 1000m, 0m);
        Assert.Equal((700m, 300m, 160m, 24.50m, 1184.50m), (meals.Lodging, meals.Meals, meals.Vat, meals.LodgingTax, meals.Total));

        var table = TaxExample.Create(Taxed with { Sells = BusinessSales.Restaurant }, 1000m, 464m);
        Assert.Equal((0m, 400m, 64m, 0m, 464m), (table.Lodging, table.Restaurant, table.Vat, table.LodgingTax, table.Total));

        var included = TaxExample.Create(Taxed with { LodgingTaxMode = LodgingTaxMode.Included }, 1000m, 0m);
        Assert.Equal((1160m, 1160m), (included.Total, included.Lodging + included.Vat + included.LodgingTax));
    }
}
