using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// El único sitio donde una cotización se convierte en el dinero de una
/// reserva.
/// </summary>
public static class BookingPricing
{
    /// <summary>
    /// Copia a la reserva lo que la cotización acaba de decidir.
    /// </summary>
    public static Booking WithQuote(
        this Booking draft,
        PricingQuote quote,
        Coupon? coupon,
        decimal taxRate,
        decimal lodgingTaxRate = 0m) =>
        draft with
        {
            RatePerNight = quote.RatePerNight,

            RoomSubtotal = quote.RoomSubtotal,

            CouponCode = coupon is null ? null : InputSanitizer.Code(coupon.Code, 24),

            CouponPercent = coupon?.Percent ?? 0m,

            LongStayPercent = quote.LongStayPercent,

            NightRates = quote.NightRates,

            TaxRate = taxRate,

            LodgingTaxRate = lodgingTaxRate,

            MealsAmount = quote.Meals
        };
}
