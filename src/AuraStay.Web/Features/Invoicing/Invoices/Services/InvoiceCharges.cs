using AuraStay.Invoicing;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;

namespace AuraStay.Web.Features.Invoicing.Invoices.Services;

/// <summary>Convierte lo que se cobró en una estancia en los cargos de su factura.</summary>
public static class InvoiceCharges
{
    /// <summary>
    /// Los cargos suman el total de la reserva, y el hospedaje lleva las tasas con las que se cobró. Con <paramref name="resold"/>, la noche la factura la plataforma y solo queda lo que vendió el hotel.
    /// </summary>
    public static IReadOnlyList<InvoiceCharge> ForStay(Booking booking, decimal restaurant, InvoiceRates today, decimal includedLodgingTax, bool resold = false)
    {
        var room = booking.SubtotalAmount - booking.DiscountAmount;
        var taxable = room + booking.AddonsAmount;
        var vat = booking.TaxRatePercent ?? (taxable > 0m ? Percent(booking.TaxAmount, taxable) : today.Vat);
        var lodgingTax = booking.LodgingTaxAmount > 0m && room > booking.MealsAmount ? booking.LodgingTaxPercent ?? Percent(booking.LodgingTaxAmount, room - booking.MealsAmount) : includedLodgingTax;
        var addons = booking.AddonsAmount > 0m ? Math.Round(booking.AddonsAmount * (1m + vat / 100m), 2) : 0m;
        var nights = booking.CheckOut.DayNumber - booking.CheckIn.DayNumber;
        var included = Math.Round(booking.MealsAmount * (1m + vat / 100m), 2);
        var lodging = booking.TotalAmount - booking.ServicesAmount - addons - included;
        var meals = Math.Min(restaurant, booking.ServicesAmount);
        var charged = new InvoiceRates(vat, lodgingTax);

        InvoiceCharge[] charges =
        [
            new(ChargeKind.Lodging, nights == 1 ? InvoicingTexts.Get("UiChargeLodgingOne") : InvoicingTexts.Get("UiChargeLodging", nights), lodging) { Rates = charged },
            new(ChargeKind.Restaurant, InvoicingTexts.Get("UiChargeMeals"), included) { Rates = charged },
            new(ChargeKind.Other, InvoicingTexts.Get("UiChargeAddons"), addons) { Rates = charged },
            new(ChargeKind.Restaurant, InvoicingTexts.Get("UiChargeRestaurant"), meals),
            new(ChargeKind.Other, InvoicingTexts.Get("UiChargeServices"), booking.ServicesAmount - meals)
        ];

        return [.. charges.Skip(resold ? 2 : 0).Where(c => c.Paid != 0m)];
    }

    /// <summary>
    /// Lo cobrado de un evento, repartido entre hospedaje y renta del lugar. Sin impuesto propio, el precio ya lo incluye.
    /// </summary>
    public static IReadOnlyList<InvoiceCharge> ForEvent(decimal amount, decimal net, decimal lodging, decimal taxPercent, BillingProfile billing)
    {
        var rates = taxPercent > 0m ? new InvoiceRates(taxPercent, 0m) : billing.Rates with { LodgingTax = billing.LodgingTaxIncluded ? billing.Rates.LodgingTax : 0m };
        var stay = net > 0m ? Math.Round(amount * lodging / net, 2) : 0m;

        InvoiceCharge[] charges =
        [
            new(ChargeKind.Lodging, InvoicingTexts.Get("UiChargeEventLodging"), stay) { Rates = rates },
            new(ChargeKind.Event, InvoicingTexts.Get("UiChargeEvent"), amount - stay) { Rates = rates }
        ];

        return [.. charges.Where(c => c.Paid != 0m)];
    }

    private static decimal Percent(decimal amount, decimal taxed) => Math.Round(amount / taxed * 100m, 2);
}
