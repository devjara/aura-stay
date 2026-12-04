using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.Pricing.Models;
using AuraStay.Web.Features.Hospitality.Pricing.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;
using Xunit;

namespace AuraStay.Tests.Pricing;

/// <summary>
/// Que el simulador de Tarifas y el alta de Reservaciones den el mismo importe
/// para la misma estancia.
/// </summary>
/// <remarks>
/// Antes no lo daban: el simulador no aplicaba el descuento por estancia larga
/// de la propiedad y sacaba extras y cupones de un catálogo escrito a mano.
/// Una cotización mandada al huésped desde Tarifas podía no ser la que luego
/// cobraba el alta.
/// </remarks>
public class PricingSimulatorTests
{
    private const string UnitName = "Loft Salina";
    private const decimal BaseRate = 1_700m;

    /// <summary>Lunes, para que el fin de semana caiga dentro de las estancias largas.</summary>
    private static readonly DateOnly Monday = new(2026, 3, 9);

    private static readonly DateOnly Today = new(2026, 3, 1);

    private static readonly IReadOnlyList<RateRule> Rules =
    [
        new()
        {
            Id = Guid.NewGuid(),
            Name = "Fin de semana",
            UnitName = UnitName,
            From = new DateOnly(2026, 1, 1),
            Through = new DateOnly(2026, 12, 31),
            Days = RuleDays.Friday | RuleDays.Saturday,
            RatePerNight = 2_125m,
            Priority = 1,
            MinNights = 1,
            IsActive = true,
            CreatedOn = new DateOnly(2026, 1, 1)
        }
    ];

    private static readonly IReadOnlyList<PromoCoupon> Coupons =
    [
        new("AURA10", 10m, 1, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31)),
        new("VIEJO", 25m, 1, new DateOnly(2025, 1, 1), new DateOnly(2025, 12, 31)),
        new("FUTURO", 15m, 1, new DateOnly(2026, 6, 1), new DateOnly(2026, 12, 31)),
        new("AGOTADO", 20m, 1, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31), IsExhausted: true),
        new("LARGO", 12m, 5, new DateOnly(2026, 1, 1), new DateOnly(2026, 12, 31))
    ];

    private static readonly EngineSettings Settings = new(16m, 30m, "MXN");

    private static readonly LongStayPolicy LongStay = new(7, 8m);

    private static QuoteBreakdown Simulate(int nights, string? coupon = null,
        IReadOnlyList<PremiumAddon>? addons = null, int guests = 2) =>
        PricingSimulator.Simulate(Rules, UnitName, BaseRate, Monday, Monday.AddDays(nights), guests,
            addons ?? [], coupon, Coupons, Today, Settings, LongStay);

    /// <summary>
    /// La estancia larga con cupón y extras: el total, el descuento y el
    /// impuesto son los del motor del alta, al centavo.
    /// </summary>
    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    [InlineData(10)]
    public void The_simulator_charges_what_the_booking_charges(int nights)
    {
        PremiumAddon breakfast = new("Desayuno buffet", 320m, AddonCharge.PerGuest);
        PremiumAddon cleaning = new("Limpieza diaria", 180m, AddonCharge.PerNight);

        var simulated = Simulate(nights, "aura10 ", [breakfast, cleaning], guests: 3);

        // Como los recibe el alta: precio por cantidad.
        var booked = BookingQuoteEngine.Quote(Rules, UnitName, BaseRate, Monday, Monday.AddDays(nights),
            [new BookingAddon(breakfast.Name, 320m, 3), new BookingAddon(cleaning.Name, 180m, nights)],
            10m, Settings.TaxRate, LongStay);

        Assert.Equal(booked.RoomSubtotal, simulated.Lodging);
        Assert.Equal(booked.AddonsTotal, simulated.AddonsTotal);
        Assert.Equal(booked.Discount, simulated.Discount);
        Assert.Equal(booked.Taxes, simulated.Taxes);
        Assert.Equal(booked.Total, simulated.Total);
        Assert.Equal(booked.LongStayPercent, simulated.LongStayPercent);
    }

    /// <summary>
    /// Desde siete noches entra el descuento de la propiedad, aunque no haya cupón.
    /// </summary>
    [Fact]
    public void A_long_stay_is_discounted_without_a_coupon()
    {
        var quote = Simulate(7);

        Assert.Equal(8m, quote.LongStayPercent);
        Assert.Equal(Math.Round(quote.Lodging * 0.08m, 2), quote.Discount);
        Assert.Equal(0m, Simulate(6).Discount);
    }

    /// <summary>
    /// Cada cupón que el alta no aceptaría dice por qué, y no descuenta nada.
    /// </summary>
    [Theory]
    [InlineData("AURA10", CouponVerdict.Applied)]
    [InlineData("NOEXISTE", CouponVerdict.Unknown)]
    [InlineData("VIEJO", CouponVerdict.Expired)]
    [InlineData("FUTURO", CouponVerdict.NotYetValid)]
    [InlineData("AGOTADO", CouponVerdict.Exhausted)]
    [InlineData("LARGO", CouponVerdict.TooFewNights)]
    public void Each_coupon_gets_its_verdict(string code, CouponVerdict expected)
    {
        var quote = Simulate(3, code);

        Assert.Equal(expected, quote.Verdict);
        Assert.Equal(expected == CouponVerdict.Applied ? Math.Round(quote.Lodging * 0.10m, 2) : 0m, quote.Discount);
    }

    /// <summary>El tipo de cobro de la base se traduce al del simulador sin perder ninguno.</summary>
    [Theory]
    [InlineData(AuraStay.Web.Common.Domain.AddonPricingType.PerStay, AddonCharge.PerStay)]
    [InlineData(AuraStay.Web.Common.Domain.AddonPricingType.PerNight, AddonCharge.PerNight)]
    [InlineData(AuraStay.Web.Common.Domain.AddonPricingType.PerGuest, AddonCharge.PerGuest)]
    public void Every_addon_charge_type_is_translated(
        AuraStay.Web.Common.Domain.AddonPricingType stored, AddonCharge expected) =>
        Assert.Equal(expected, PricingCatalog.ToCharge(stored));
}
