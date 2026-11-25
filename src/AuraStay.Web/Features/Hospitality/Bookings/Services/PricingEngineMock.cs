using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>Cotización calculada. La UI la muestra; nunca la edita a mano.</summary>
public sealed record PricingQuote(
    int Nights,
    decimal RatePerNight,
    decimal RoomSubtotal,
    decimal AddonsTotal,
    decimal Discount,
    decimal Taxes,
    decimal Total)
{
    public static readonly PricingQuote Empty = new(0, 0m, 0m, 0m, 0m, 0m, 0m);

    public bool IsValid => Nights > 0;
}

/// <summary>
/// Stand-in de <c>PricingEngine</c> (Features/Hospitality/Pricing).
/// Reglas de juguete, suficientes para que el modal de alta se comporte como
/// el real: temporada alta en fin de semana, descuento por estancia larga y
/// cupones de porcentaje fijo.
///
/// Sin estado, por eso se registra como singleton.
/// </summary>
public sealed class PricingEngineMock
{
    private static readonly Dictionary<string, decimal> Coupons = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AURA10"] = 10m,
        ["VERANO15"] = 15m,
        ["RESIDENTE20"] = 20m
    };

    public static IReadOnlyCollection<string> KnownCoupons => Coupons.Keys;

    public bool IsKnownCoupon(string? code) =>
        !string.IsNullOrWhiteSpace(code) && Coupons.ContainsKey(code);

    public decimal DiscountPercentFor(string? code) =>
        !string.IsNullOrWhiteSpace(code) && Coupons.TryGetValue(code, out var pct) ? pct : 0m;

    public PricingQuote Quote(
        Unit? unit,
        DateOnly? checkIn,
        DateOnly? checkOut,
        IReadOnlyList<BookingAddon> addons,
        string? couponCode,
        decimal taxRate = 0.16m)
    {
        if (unit is null || checkIn is null || checkOut is null)
            return PricingQuote.Empty;

        var nights = checkOut.Value.DayNumber - checkIn.Value.DayNumber;
        if (nights <= 0)
            return PricingQuote.Empty;

        // Media noche a noche: +25% viernes y sábado.
        decimal accumulated = 0m;
        for (var i = 0; i < nights; i++)
        {
            var night = checkIn.Value.AddDays(i);
            var isWeekend = night.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday;
            accumulated += isWeekend ? unit.BaseRate * 1.25m : unit.BaseRate;
        }

        var ratePerNight = Math.Round(accumulated / nights, 2);
        var roomSubtotal = Math.Round(accumulated, 2);

        // Estancia larga: 7+ noches, 8% sobre alojamiento.
        var longStayPercent = nights >= 7 ? 8m : 0m;
        var couponPercent = DiscountPercentFor(couponCode);
        var discount = Math.Round(roomSubtotal * ((longStayPercent + couponPercent) / 100m), 2);

        var addonsTotal = addons.Sum(a => a.Total);
        var taxableBase = roomSubtotal - discount + addonsTotal;
        var taxes = Math.Round(taxableBase * taxRate, 2);

        return new PricingQuote(
            nights,
            ratePerNight,
            roomSubtotal,
            addonsTotal,
            discount,
            taxes,
            taxableBase + taxes);
    }
}
