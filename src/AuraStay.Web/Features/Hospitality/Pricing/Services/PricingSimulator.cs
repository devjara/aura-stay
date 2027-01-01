using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.Pricing.Models;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.Pricing.Services;

/// <summary>
/// Arma la cotización noche a noche a partir de las reglas de tarifa.
/// </summary>
public static class PricingSimulator
{
    /// <summary>
    /// Qué reglas compiten por una noche, en el orden en que se resuelven.
    /// </summary>
    public static IReadOnlyList<RateRule> Contenders(
        IEnumerable<RateRule> rules,
        string unitName,
        DateOnly night,
        int nights) =>
        [.. rules
            .Where(r => r.UnitName == unitName && r.AppliesOn(night) && r.MinNights <= nights)
            .OrderByDescending(r => r.Priority)
            .ThenByDescending(r => r.CreatedOn)];

    /// <summary>
    /// La simulación completa.
    /// </summary>
    public static QuoteBreakdown Simulate(
        IReadOnlyList<RateRule> rules,
        string? unitName,
        decimal baseRate,
        DateOnly? checkIn,
        DateOnly? checkOut,
        int guests,
        IReadOnlyList<PremiumAddon> addons,
        string? couponCode,
        IReadOnlyList<PromoCoupon> coupons,
        DateOnly today,
        EngineSettings settings,
        LongStayPolicy longStay)
    {
        if (string.IsNullOrWhiteSpace(unitName) || checkIn is not { } from || checkOut is not { } to)
        {
            return QuoteBreakdown.Empty;
        }

        var nightCount = to.DayNumber - from.DayNumber;

        if (nightCount <= 0)
        {
            return QuoteBreakdown.Empty;
        }

        var lines = new List<NightLine>(nightCount);

        for (var i = 0; i < nightCount; i++)
        {
            var night = from.AddDays(i);
            var contenders = Contenders(rules, unitName, night, nightCount);

            lines.Add(new NightLine(
                night,
                baseRate,
                contenders.Count > 0 ? contenders[0] : null,
                contenders.Count > 1 ? contenders[1] : null));
        }

        var addonLines = addons
            .Select(a => new AddonLine(a, a.TotalFor(nightCount, guests)))
            .ToList();

        var (verdict, coupon) = JudgeCoupon(couponCode, coupons, nightCount, today);

        var engineAddons = addonLines
            .Select(a => new BookingAddon(a.Addon.Name, a.Addon.Price, Multiplier(a.Addon.Charge, nightCount, guests)))
            .ToList();

        var quote = BookingQuoteEngine.Quote(
            rules,
            unitName,
            baseRate,
            from,
            to,
            engineAddons,
            verdict == CouponVerdict.Applied && coupon is not null ? coupon.Percent : 0m,
            settings.TaxRate,
            longStay,
            settings.LodgingTaxPercent / 100m,
            BookingQuoteEngine.MealsFor(settings.MealsPerGuestNight, guests, nightCount));

        return new QuoteBreakdown
        {
            Nights = lines,
            Addons = addonLines,
            UnmetMinimums = UnmetMinimums(rules, unitName, from, to, nightCount),
            Verdict = verdict,
            Coupon = coupon,
            Discount = quote.Discount,
            LongStayPercent = quote.LongStayPercent,
            Taxes = quote.Taxes,
            LodgingTax = quote.LodgingTax,
            Deposit = Math.Round(quote.Total * settings.DepositRate, 2)
        };
    }

    /// <summary>Cuántas veces se cobra un extra: lo mismo que <see cref="PremiumAddon.TotalFor"/>.</summary>
    private static int Multiplier(AddonCharge charge, int nights, int guests) => charge switch
    {
        AddonCharge.PerNight => Math.Max(0, nights),
        AddonCharge.PerGuest => Math.Max(0, guests),
        _ => 1
    };

    /// <summary>
    /// Qué pasó con el cupón escrito.
    /// </summary>
    public static (CouponVerdict Verdict, PromoCoupon? Coupon) JudgeCoupon(
        string? code,
        IReadOnlyList<PromoCoupon> coupons,
        int nights,
        DateOnly today)
    {
        if (string.IsNullOrWhiteSpace(code))
        {
            return (CouponVerdict.None, null);
        }

        var coupon = coupons.FirstOrDefault(c =>
            string.Equals(c.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));

        if (coupon is null)
        {
            return (CouponVerdict.Unknown, null);
        }

        if (coupon.IsExpired(today))
        {
            return (CouponVerdict.Expired, coupon);
        }

        if (coupon.IsNotYetValid(today))
        {
            return (CouponVerdict.NotYetValid, coupon);
        }

        if (coupon.IsExhausted)
        {
            return (CouponVerdict.Exhausted, coupon);
        }

        return coupon.CoversStay(nights)
            ? (CouponVerdict.Applied, coupon)
            : (CouponVerdict.TooFewNights, coupon);
    }

    /// <summary>
    /// Reglas que tocan la estancia pero exigen más noches de las que tiene.
    /// </summary>
    private static IReadOnlyList<RateRule> UnmetMinimums(
        IEnumerable<RateRule> rules,
        string unitName,
        DateOnly from,
        DateOnly to,
        int nights) =>
        [.. rules
            .Where(r => r.UnitName == unitName
                     && r.IsActive
                     && r.MinNights > nights
                     && r.From < to
                     && from <= r.Through)
            .OrderByDescending(r => r.Priority)];
}
