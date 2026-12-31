using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Features.Invoicing.Invoices.Services;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Invoicing;

public sealed class InvoiceChargesTests
{
    private static readonly InvoiceRates Today = new(21m, 0m);

    private static E.Booking Stay(decimal lodgingTax = 0m) => new()
    {
        CheckIn = new DateOnly(2026, 3, 10), CheckOut = new DateOnly(2026, 3, 13), SubtotalAmount = 6000m, DiscountAmount = 600m, AddonsAmount = 500m,
        TaxAmount = 944m, LodgingTaxAmount = lodgingTax, ServicesAmount = 696m, TotalAmount = 7540m + lodgingTax
    };

    /// <summary>
    /// El hospedaje se separa con el 16 % de cuando se cobró, no con el 21 % de hoy.
    /// </summary>
    [Fact]
    public void A_stay_splits_into_charges_that_add_up_to_its_total()
    {
        var charges = InvoiceCharges.ForStay(Stay(162m), restaurant: 580m, Today, includedLodgingTax: 0m);

        Assert.Equal([(ChargeKind.Lodging, 6426m), (ChargeKind.Other, 580m), (ChargeKind.Restaurant, 580m), (ChargeKind.Other, 116m)],
            charges.Select(c => (c.Kind, c.Paid)));

        var lodging = MexicoTaxes.Split(charges[0], charges[0].Rates!);
        Assert.Equal((5400m, 864m, 162m), (lodging.Net, lodging.Vat, lodging.LodgingTax));
    }

    /// <summary>En una cuenta pequeña el redondeo engaña: $1.60 de $10.03 parece 15.95 %. Vale la tasa guardada.</summary>
    [Fact]
    public void The_stored_rate_wins_over_the_rounded_amount()
    {
        var booking = new E.Booking { CheckIn = new DateOnly(2026, 3, 10), CheckOut = new DateOnly(2026, 3, 11), SubtotalAmount = 10.03m, TaxAmount = 1.60m, TotalAmount = 11.63m };
        Assert.Equal(15.95m, InvoiceCharges.ForStay(booking, 0m, Today, 0m)[0].Rates!.Vat);

        booking.TaxRatePercent = 16m;
        Assert.Equal(16m, InvoiceCharges.ForStay(booking, 0m, Today, 0m)[0].Rates!.Vat);
    }

    /// <summary>El incluido no está en la reserva, pero la factura lo separa sin cambiar el total.</summary>
    [Fact]
    public void An_included_lodging_tax_is_split_from_the_price()
    {
        var lodging = InvoiceCharges.ForStay(Stay(), 0m, Today, includedLodgingTax: 3m)[0];

        var line = MexicoTaxes.Split(lodging, lodging.Rates!);

        Assert.True(line.LodgingTax > 0m);
        Assert.Equal(6264m, line.Total);
    }

    /// <summary>Un consumo mayor que lo cargado a la estancia no deja un renglón negativo.</summary>
    [Fact]
    public void Meals_never_exceed_what_was_charged_to_the_stay()
    {
        var charges = InvoiceCharges.ForStay(Stay(), restaurant: 9000m, Today, 0m);

        Assert.All(charges, c => Assert.True(c.Paid > 0m));
        Assert.Equal(7540m, charges.Sum(c => c.Paid));
    }
}
