using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Properties.Models;
using AuraStay.Web.Features.Hospitality.Properties.Services;
using Xunit;

namespace AuraStay.Tests.Properties;

/// <summary>Comprueba los importes que muestra el simulador antes de guardar.</summary>
public class PropertyPreviewQuoteTests
{
    private static PropertySettings Settings => new()
    {
        Id = Guid.NewGuid(), Name = "Alojamiento", Slug = "alojamiento", ThemeKey = "aura-cabanas",
        Currency = "MXN", Language = "es", CheckInTime = new(15, 0), CheckOutTime = new(12, 0),
        TaxRatePercent = 16m, DepositPercent = 30m, LongStayMinNights = 7, LongStayPercent = 8m
    };

    [Fact]
    public void A_short_stay_uses_three_nights_and_splits_the_total()
    {
        var result = PropertyPreviewQuote.Create(Settings, false);
        Assert.Equal(3, result.Breakdown.Nights);
        Assert.Equal(6000m, result.Breakdown.RoomSubtotal);
        Assert.Equal(0m, result.Breakdown.Discount);
        Assert.Equal(960m, result.Breakdown.Taxes);
        Assert.Equal(6960m, result.Breakdown.Total);
        Assert.Equal(2088m, result.Deposit);
        Assert.Equal(4872m, result.Balance);
    }

    [Fact]
    public void A_long_stay_discounts_lodging_before_tax_and_deposit()
    {
        var result = PropertyPreviewQuote.Create(Settings, true);
        Assert.Equal(7, result.Breakdown.Nights);
        Assert.Equal(14000m, result.Breakdown.RoomSubtotal);
        Assert.Equal(1120m, result.Breakdown.Discount);
        Assert.Equal(2060.80m, result.Breakdown.Taxes);
        Assert.Equal(14940.80m, result.Breakdown.Total);
        Assert.Equal(4482.24m, result.Deposit);
        Assert.Equal(10458.56m, result.Balance);
    }

    /// <summary>El incluido no cambia lo que paga el huésped; el que se suma va solo sobre el hospedaje ya descontado.</summary>
    [Theory]
    [InlineData(LodgingTaxMode.None, 0, 0, 14940.80)]
    [InlineData(LodgingTaxMode.Included, 3, 0, 14940.80)]
    [InlineData(LodgingTaxMode.Added, 3, 386.40, 15327.20)]
    public void The_lodging_tax_only_raises_the_price_when_it_is_added(LodgingTaxMode mode, double percent, double tax, double total)
    {
        var result = PropertyPreviewQuote.Create(Settings with { LodgingTaxMode = mode, LodgingTaxPercent = (decimal)percent }, true);
        Assert.Equal((decimal)tax, result.Breakdown.LodgingTax);
        Assert.Equal((decimal)total, result.Breakdown.Total);
        Assert.Equal(result.Breakdown.Total, result.Deposit + result.Balance);
    }

    [Theory]
    [InlineData(LodgingTaxMode.None, 0, true)]
    [InlineData(LodgingTaxMode.None, 3, false)]
    [InlineData(LodgingTaxMode.Included, 0, false)]
    [InlineData(LodgingTaxMode.Added, 3, true)]
    [InlineData(LodgingTaxMode.Added, 101, false)]
    public void The_lodging_tax_needs_a_rate_only_when_it_is_charged(LodgingTaxMode mode, double percent, bool valid) =>
        Assert.Equal(valid, PropertyService.LodgingTaxProblem(mode, (decimal)percent) is null);

    [Fact]
    public void Disabling_the_discount_preserves_the_selected_duration()
    {
        var result = PropertyPreviewQuote.Create(Settings with { LongStayPercent = 0 }, true);
        Assert.Equal(7, result.Breakdown.Nights);
        Assert.Equal(0, result.Breakdown.Discount);
        Assert.Equal(16240m, result.Breakdown.Total);
    }

    [Fact]
    public void A_short_stay_gets_the_real_discount_when_it_meets_the_configured_minimum()
    {
        var result = PropertyPreviewQuote.Create(Settings with { LongStayMinNights = 2 }, false);
        Assert.Equal(480m, result.Breakdown.Discount);
        Assert.Equal(6403.20m, result.Breakdown.Total);
    }

    [Theory]
    [InlineData(0, 0, 14940.80)]
    [InlineData(100, 14940.80, 0)]
    [InlineData(33.33, 4979.77, 9961.03)]
    public void Payment_parts_cover_the_total_without_losing_cents(decimal percent, decimal deposit, decimal balance)
    {
        var result = PropertyPreviewQuote.Create(Settings with { DepositPercent = percent }, true);
        Assert.Equal(deposit, result.Deposit);
        Assert.Equal(balance, result.Balance);
        Assert.Equal(result.Breakdown.Total, result.Deposit + result.Balance);
    }

    [Fact]
    public void Maximum_duration_and_discount_remain_consistent()
    {
        var result = PropertyPreviewQuote.Create(Settings with
        {
            LongStayMinNights = 365, LongStayPercent = 50, TaxRatePercent = 100, DepositPercent = 100
        }, true);
        Assert.Equal(365, result.Breakdown.Nights);
        Assert.Equal(730000m, result.Breakdown.Total);
        Assert.Equal(0, result.Balance);
    }

    [Theory]
    [InlineData("MXN")]
    [InlineData("USD")]
    [InlineData("EUR")]
    public void Currency_selection_does_not_invent_an_exchange_rate(string currency)
    {
        var result = PropertyPreviewQuote.Create(Settings with { Currency = currency }, true);
        Assert.Equal(14940.80m, result.Breakdown.Total);
    }
}
