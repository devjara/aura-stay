using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Services;

namespace AuraStay.Web.Features.Invoicing.Settings.Models;

/// <summary>Una cuenta de ejemplo separada en sus impuestos, con las mismas reglas que una reserva y su factura.</summary>
public sealed record TaxExample(decimal Lodging, decimal Meals, decimal Restaurant, decimal Vat, decimal LodgingTax, decimal Total, decimal Deposit)
{
    public const int Guests = 2;

    public decimal Balance => Total - Deposit;

    public static TaxExample Create(TaxProfile taxes, decimal night, decimal restaurant)
    {
        var day = new DateOnly(2030, 1, 1);
        var vat = taxes.Vat / 100m;
        var stay = !taxes.HasLodging ? PricingQuote.Empty : BookingQuoteEngine.Quote([], "Noche de ejemplo", night, day, day.AddDays(1), [], 0m, vat, LongStayPolicy.None,
            taxes.LodgingTaxMode == LodgingTaxMode.Added ? taxes.LodgingTaxPercent / 100m : 0m, BookingQuoteEngine.MealsFor(taxes.MealsPerGuestNight, Guests, 1));
        var rate = taxes.ChargesLodgingTax ? taxes.LodgingTaxPercent / 100m : 0m;

        var lodging = Money(stay.Total - Money(stay.Meals * (1m + vat))) is var paid ? Money(paid / (1m + vat + rate)) : 0m;
        var lodgingTax = Money(lodging * rate);
        var table = taxes.HasRestaurant ? restaurant : 0m;
        var food = Money(table / (1m + vat));
        var total = stay.Total + table;

        return new(lodging, stay.Meals, food, total - lodging - stay.Meals - food - lodgingTax, lodgingTax, total, Money(stay.Total * taxes.DepositPercent / 100m));
    }

    private static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}
