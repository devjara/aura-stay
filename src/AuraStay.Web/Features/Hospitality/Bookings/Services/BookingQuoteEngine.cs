using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Pricing.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// La tarifa de una noche tal como se cotizó: importe y regla que la fijó.
/// </summary>
public sealed record QuotedNight(DateOnly Date, decimal Rate, string RuleName);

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

    /// <summary>
    /// El desglose noche a noche que suma <see cref="RoomSubtotal"/>.
    /// </summary>
    public IReadOnlyList<QuotedNight> NightRates { get; init; } = [];

    /// <summary>El porcentaje por estancia larga que entró en <see cref="Discount"/>; 0 si no aplicó.</summary>
    public decimal LongStayPercent { get; init; }

    /// <summary>El impuesto de hospedaje que se suma al precio; 0 si no hay o ya va incluido.</summary>
    public decimal LodgingTax { get; init; }

    /// <summary>Los alimentos que ya van en la noche, sin IVA. No suman al total ni pagan impuesto de hospedaje.</summary>
    public decimal Meals { get; init; }
}

/// <summary>
/// El descuento por estancia larga de la propiedad: desde cuántas noches y cuánto.
/// </summary>
public sealed record LongStayPolicy(int MinNights, decimal Percent)
{
    /// <summary>Sin descuento.</summary>
    public static readonly LongStayPolicy None = new(0, 0m);

    /// <summary>Lo que el código cobraba antes de que fuera configurable: 8 % desde 7 noches.</summary>
    public static readonly LongStayPolicy Legacy = new(7, 8m);

    public decimal PercentFor(int nights) =>
        Percent > 0m && MinNights > 0 && nights >= MinNights ? Percent : 0m;
}

/// <summary>
/// Cotiza el alta de una reserva con las reglas de tarifa de la propiedad.
/// </summary>
public static class BookingQuoteEngine
{
    /// <summary>Lo que se anota en una noche que no cubre ninguna regla.</summary>
    public const string BaseRateName = "Tarifa Base";

    /// <summary>
    /// Las tarifas noche a noche de una estancia.
    /// </summary>
    public static IReadOnlyList<QuotedNight> NightsFor(
        IReadOnlyList<RateRule> rules,
        Unit unit,
        DateOnly checkIn,
        DateOnly checkOut) =>
        NightsFor(rules, unit.Name, unit.BaseRate, checkIn, checkOut);

    /// <summary>
    /// Las tarifas noche a noche, con la unidad dada por nombre y tarifa base.
    /// </summary>
    public static IReadOnlyList<QuotedNight> NightsFor(
        IReadOnlyList<RateRule> rules,
        string unitName,
        decimal baseRate,
        DateOnly checkIn,
        DateOnly checkOut)
    {
        var nights = checkOut.DayNumber - checkIn.DayNumber;
        if (nights <= 0)
            return [];

        var lines = new List<QuotedNight>(nights);
        for (var i = 0; i < nights; i++)
        {
            var night = checkIn.AddDays(i);
            var winner = PricingSimulator.Contenders(rules, unitName, night, nights).FirstOrDefault();
            lines.Add(winner is null
                ? new QuotedNight(night, baseRate, BaseRateName)
                : new QuotedNight(night, winner.RatePerNight, winner.Name));
        }

        return lines;
    }

    /// <summary>Los alimentos incluidos en toda la estancia.</summary>
    public static decimal MealsFor(decimal? perGuestNight, int guests, int nights) =>
        Math.Round((perGuestNight ?? 0m) * Math.Max(0, guests) * Math.Max(0, nights), 2);

    public static PricingQuote Quote(
        IReadOnlyList<RateRule> rules,
        Unit? unit,
        DateOnly? checkIn,
        DateOnly? checkOut,
        IReadOnlyList<BookingAddon> addons,
        decimal couponPercent,
        decimal taxRate,
        LongStayPolicy longStay,
        decimal lodgingTaxRate = 0m,
        decimal meals = 0m) =>
        unit is null
            ? PricingQuote.Empty
            : Quote(rules, unit.Name, unit.BaseRate, checkIn, checkOut, addons, couponPercent, taxRate, longStay, lodgingTaxRate, meals);

    /// <summary>
    /// La cotización, con la unidad dada por nombre y tarifa base.
    /// </summary>
    public static PricingQuote Quote(
        IReadOnlyList<RateRule> rules,
        string? unitName,
        decimal baseRate,
        DateOnly? checkIn,
        DateOnly? checkOut,
        IReadOnlyList<BookingAddon> addons,
        decimal couponPercent,
        decimal taxRate,
        LongStayPolicy longStay,
        decimal lodgingTaxRate = 0m,
        decimal meals = 0m)
    {
        if (string.IsNullOrWhiteSpace(unitName) || checkIn is null || checkOut is null)
            return PricingQuote.Empty;

        var lines = NightsFor(rules, unitName, baseRate, checkIn.Value, checkOut.Value);
        if (lines.Count == 0)
            return PricingQuote.Empty;

        var roomSubtotal = Math.Round(lines.Sum(l => l.Rate), 2);
        var ratePerNight = Math.Round(roomSubtotal / lines.Count, 2);

        var longStayPercent = longStay.PercentFor(lines.Count);
        var discount = Math.Round(roomSubtotal * ((longStayPercent + couponPercent) / 100m), 2);

        var addonsTotal = addons.Sum(a => a.Total);
        var taxableBase = roomSubtotal - discount + addonsTotal;
        var taxes = Math.Round(taxableBase * taxRate, 2);
        var included = Math.Min(meals, roomSubtotal - discount);
        var lodgingTax = Math.Round((roomSubtotal - discount - included) * lodgingTaxRate, 2);

        return new PricingQuote(
            lines.Count,
            ratePerNight,
            roomSubtotal,
            addonsTotal,
            discount,
            taxes,
            taxableBase + taxes + lodgingTax)
        {
            LodgingTax = lodgingTax,
            Meals = included,
            NightRates = lines,
            LongStayPercent = longStayPercent
        };
    }
}
