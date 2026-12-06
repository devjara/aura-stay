using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;
using Xunit;

namespace AuraStay.Tests.Bookings;

/// <summary>
/// Que el alta cotice con las reglas de tarifa, y que la reserva que se guarda
/// valga lo mismo que la cotización que se aceptó.
/// </summary>
/// <remarks>
/// <para>
/// Son dos cuentas distintas y tienen que dar lo mismo: <c>BookingQuoteEngine</c>
/// cotiza noche a noche para el modal, y el modelo <see cref="Booking"/>
/// recalcula el folio a partir de subtotal, noches y porcentajes. Desde que
/// <c>BookingService</c> escribe esos importes en <c>core.Bookings</c>, la
/// diferencia se convierte en lo que se le cobra al huésped.
/// </para>
/// <para>
/// Esto ya cazó un fallo real: el borrador llevaba el porcentaje del cupón pero
/// no el de estancia larga. Y antes el motor era un <c>PricingEngineMock</c> con
/// un +25 % fijo de fin de semana que no miraba las reglas.
/// </para>
/// </remarks>
public class BookingQuoteTests
{
    private static readonly Unit Loft = new("Loft Salina", "Loft", 1_700m, MaxAdults: 2);

    /// <summary>Lunes, para que el fin de semana caiga dentro de las estancias largas.</summary>
    private static readonly DateOnly Monday = new(2026, 3, 9);

    /// <summary>
    /// Una temporada de fin de semana, como las que gerencia da de alta en
    /// Reglas de tarifa.
    /// </summary>
    private static readonly RateRule Weekend = Rule("Fin de semana", 2_125m, RuleDays.Friday | RuleDays.Saturday);

    private static readonly IReadOnlyList<RateRule> Rules = [Weekend];

    private static readonly Dictionary<string, Coupon> Coupons = new()
    {
        ["AURA10"] = new Coupon("AURA10", 10m),
        ["VERANO15"] = new Coupon("VERANO15", 15m),
        ["RESIDENTE20"] = new Coupon("RESIDENTE20", 20m)
    };

    private static RateRule Rule(
        string name,
        decimal rate,
        RuleDays days = RuleDays.All,
        int priority = 1,
        int minNights = 1,
        bool active = true,
        DateOnly? created = null) => new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            UnitName = Loft.Name,
            From = new DateOnly(2026, 1, 1),
            Through = new DateOnly(2026, 12, 31),
            Days = days,
            RatePerNight = rate,
            Priority = priority,
            MinNights = minNights,
            IsActive = active,
            CreatedOn = created ?? new DateOnly(2026, 1, 1)
        };

    private static PricingQuote Quote(IReadOnlyList<RateRule> rules, int nights, decimal couponPercent = 0m,
        IReadOnlyList<BookingAddon>? addons = null, decimal taxRate = 0.16m, LongStayPolicy? longStay = null) =>
        BookingQuoteEngine.Quote(rules, Loft, Monday, Monday.AddDays(nights), addons ?? [], couponPercent, taxRate,
            longStay ?? LongStayPolicy.Legacy);

    // ─────────────────────────────── las reglas ───────────────────────────────

    /// <summary>Sin reglas, todas las noches a tarifa base y así anotadas.</summary>
    [Fact]
    public void Without_rules_every_night_is_the_base_rate()
    {
        var quote = Quote([], 3);

        Assert.All(quote.NightRates, n =>
        {
            Assert.Equal(1_700m, n.Rate);
            Assert.Equal(BookingQuoteEngine.BaseRateName, n.RuleName);
        });
        Assert.Equal(5_100m, quote.RoomSubtotal);
    }

    /// <summary>
    /// La regla fija el precio de sus noches y queda nombrada en cada una.
    /// El viejo +25 % fijo daba aquí lo mismo por casualidad; con otra tarifa
    /// en la regla, lo cobrado sigue a la regla.
    /// </summary>
    [Fact]
    public void A_rule_sets_the_price_of_its_nights()
    {
        var rules = new[] { Rule("Fin de semana", 2_400m, RuleDays.Friday | RuleDays.Saturday) };

        var quote = Quote(rules, 7);

        var friday = Assert.Single(quote.NightRates, n => n.Date.DayOfWeek == DayOfWeek.Friday);
        Assert.Equal(2_400m, friday.Rate);
        Assert.Equal("Fin de semana", friday.RuleName);
        Assert.Equal(5 * 1_700m + 2 * 2_400m, quote.RoomSubtotal);
    }

    /// <summary>
    /// Una regla que pide más noches de las que tiene la estancia no cobra: el
    /// mismo criterio que el simulador de tarifas.
    /// </summary>
    [Fact]
    public void A_rule_whose_minimum_is_not_met_does_not_apply()
    {
        var rules = new[] { Rule("Temporada alta 3 noches", 3_000m, minNights: 3) };

        Assert.All(Quote(rules, 2).NightRates, n => Assert.Equal(1_700m, n.Rate));
        Assert.All(Quote(rules, 3).NightRates, n => Assert.Equal(3_000m, n.Rate));
    }

    [Fact]
    public void The_higher_priority_wins_and_ties_go_to_the_newest()
    {
        var rules = new[]
        {
            Rule("Base alta", 2_000m, priority: 1),
            Rule("Puente", 2_600m, priority: 5, created: new DateOnly(2026, 1, 1)),
            Rule("Puente corregido", 2_500m, priority: 5, created: new DateOnly(2026, 2, 1))
        };

        var night = Assert.Single(Quote(rules, 1).NightRates);

        Assert.Equal("Puente corregido", night.RuleName);
        Assert.Equal(2_500m, night.Rate);
    }

    [Fact]
    public void A_switched_off_rule_charges_nothing()
    {
        var rules = new[] { Rule("Apagada", 9_999m, active: false) };

        Assert.All(Quote(rules, 2).NightRates, n => Assert.Equal(BookingQuoteEngine.BaseRateName, n.RuleName));
    }

    // ─────────────────────── la reserva vale lo cotizado ──────────────────────

    [Theory]
    [InlineData(2, null)]
    [InlineData(6, null)]
    [InlineData(7, null)]
    [InlineData(14, null)]
    [InlineData(3, "AURA10")]
    [InlineData(7, "RESIDENTE20")]
    [InlineData(10, "VERANO15")]
    public void The_draft_is_worth_the_same_as_the_quote(int nights, string? coupon)
    {
        IReadOnlyList<BookingAddon> addons =
        [
            new("Desayuno buffet", 320m, 2),
            new("Masaje en suite", 1_200m, 1)
        ];

        var selectedCoupon = coupon is null ? null : Coupons[coupon];
        var quote = Quote(Rules, nights, selectedCoupon?.Percent ?? 0m, addons);

        var draft = CreateDraft(nights, addons, selectedCoupon, quote);

        Assert.Equal(quote.Nights, draft.Nights);
        Assert.Equal(quote.RoomSubtotal, draft.RoomSubtotal);
        Assert.Equal(quote.AddonsTotal, draft.AddonsTotal);
        Assert.Equal(quote.Discount, draft.DiscountAmount);
        Assert.Equal(quote.Taxes, draft.Taxes);
        Assert.Equal(quote.Total, draft.Total);
        Assert.Equal(quote.NightRates, draft.NightRates);
    }

    /// <summary>
    /// Una propiedad con otro impuesto: la reserva se guarda con el de la
    /// cotización y no con el 16 % por defecto del modelo.
    /// </summary>
    [Fact]
    public void The_property_tax_rate_travels_with_the_quote()
    {
        var quote = Quote(Rules, 3, taxRate: 0.08m);
        var draft = CreateDraft(3, [], null, quote, taxRate: 0.08m);

        Assert.Equal(0.08m, draft.TaxRate);
        Assert.Equal(quote.Taxes, draft.Taxes);
        Assert.Equal(quote.Total, draft.Total);
    }

    /// <summary>
    /// El caso concreto que estaba roto: siete noches sin cupón sí tienen
    /// descuento, y el borrador tiene que llevarlo.
    /// </summary>
    [Fact]
    public void Seven_nights_without_a_coupon_get_the_long_stay_discount()
    {
        var quote = Quote(Rules, 7);
        var draft = CreateDraft(7, [], null, quote);

        Assert.Equal(8m, LongStayPolicy.Legacy.PercentFor(7));
        Assert.Equal(8m, draft.LongStayPercent);
        Assert.True(draft.DiscountAmount > 0m);
        Assert.Equal(quote.Total, draft.Total);
    }

    [Fact]
    public void Six_nights_get_no_long_stay_discount()
    {
        Assert.Equal(0m, LongStayPolicy.Legacy.PercentFor(6));

        var draft = CreateDraft(6, [], null, Quote(Rules, 6));

        Assert.Equal(0m, draft.LongStayPercent);
        Assert.False(draft.HasNonCouponDiscount);
        Assert.Equal(0m, draft.DiscountAmount);
    }

    /// <summary>
    /// El descuento lo fija quien opera: otro porcentaje y otro umbral cotizan distinto.
    /// </summary>
    [Fact]
    public void The_property_policy_sets_the_long_stay_discount()
    {
        var policy = new LongStayPolicy(MinNights: 4, Percent: 10m);

        var four = Quote(Rules, 4, longStay: policy);
        var three = Quote(Rules, 3, longStay: policy);

        Assert.Equal(10m, four.LongStayPercent);
        Assert.Equal(Math.Round(four.RoomSubtotal * 0.10m, 2), four.Discount);
        Assert.Equal(0m, three.LongStayPercent);
        Assert.Equal(10m, CreateDraft(4, [], null, four).LongStayPercent);
    }

    /// <summary>Con porcentaje 0 el descuento queda apagado, por largas que sean las noches.</summary>
    [Fact]
    public void A_zero_percent_policy_turns_the_discount_off()
    {
        var quote = Quote(Rules, 30, longStay: new LongStayPolicy(7, 0m));

        Assert.Equal(0m, quote.LongStayPercent);
        Assert.Equal(0m, quote.Discount);
    }

    /// <summary>
    /// El borrador tal y como lo compone <c>NewBookingModal.SubmitAsync</c>.
    /// </summary>
    /// <remarks>
    /// Los importes los pone <see cref="BookingPricing.WithQuote"/>, que es
    /// <b>la misma llamada que hace el modal</b>. Con una copia del constructor
    /// del modal, el día que allí se olvidara un campo esto seguiría en verde.
    /// </remarks>
    private static Booking CreateDraft(
        int nights,
        IReadOnlyList<BookingAddon> addons,
        Coupon? coupon,
        PricingQuote quote,
        decimal taxRate = 0.16m) => new Booking
        {
            Id = Guid.Empty,
            Code = "",
            Status = BookingStatus.Pending,
            Source = BookingSource.Manual,
            GuestName = "Prueba",
            GuestEmail = "prueba@example.test",
            GuestPhone = "5512345678",
            Adults = 2,
            UnitName = Loft.Name,
            UnitCategory = Loft.Category,
            CheckIn = Monday,
            CheckOut = Monday.AddDays(nights),
            Addons = addons
        }
        .WithQuote(quote, coupon, taxRate);
}
