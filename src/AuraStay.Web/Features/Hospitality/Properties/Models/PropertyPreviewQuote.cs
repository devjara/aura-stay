using AuraStay.Web.Features.Hospitality.Bookings.Services;

namespace AuraStay.Web.Features.Hospitality.Properties.Models;

/// <summary>Ejemplo de cobro calculado con las mismas reglas que una reserva.</summary>
public sealed record PropertyPreviewQuote(PricingQuote Breakdown, decimal Deposit, decimal Balance)
{
    public const decimal NightlyRate = 2_000m;
    public const int Guests = 2;

    public static PropertyPreviewQuote Create(PropertySettings settings, bool longStay)
    {
        var nights = longStay ? Math.Clamp(settings.LongStayMinNights, 2, 365) : 3;
        var start = new DateOnly(2030, 1, 1);
        var quote = BookingQuoteEngine.Quote(
            [], "Alojamiento de ejemplo", NightlyRate, start, start.AddDays(nights), [],
            0m, settings.TaxRate, new LongStayPolicy(settings.LongStayMinNights, settings.LongStayPercent),
            settings.AddedLodgingTaxRate, BookingQuoteEngine.MealsFor(settings.MealsPerGuestNight, Guests, nights));
        var deposit = settings.DepositFor(quote.Total);
        return new(quote, deposit, quote.Total - deposit);
    }
}
