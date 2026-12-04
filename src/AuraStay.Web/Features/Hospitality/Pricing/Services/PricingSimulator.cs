using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.Pricing.Models;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.Pricing.Services;

/// <summary>
/// Arma la cotización noche a noche a partir de las reglas de tarifa.
/// </summary>
/// <remarks>
/// <para>
/// Estático y puro: recibe las reglas ya resueltas y devuelve el desglose. No
/// habla con ningún servicio, así que la página puede pedirle una simulación
/// en cada tecla sin pensárselo, y una prueba puede llamarlo sin montar nada.
/// </para>
/// <para>
/// <b>Cotiza igual que el alta.</b> Las noches las resuelve
/// <see cref="Contenders"/>, que también usa <c>BookingQuoteEngine</c>, y el
/// dinero —descuentos, impuesto y total— lo cuenta ese mismo motor. Extras y
/// cupones salen de la base, no de un catálogo de diseño. Lo que añade el
/// simulador es la explicación, no otra cuenta.
/// </para>
/// </remarks>
public static class PricingSimulator
{
    /// <summary>
    /// Qué reglas compiten por una noche, en el orden en que se resuelven.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Mismo orden que <c>RateRuleMockService.Resolve</c>: mayor prioridad y,
    /// a igual prioridad, la más reciente. Se duplica el criterio aquí para
    /// poder quedarse también con la <b>segunda</b>, que es la que permite
    /// explicar «ganó P10 sobre P5» en vez de solo enseñar el resultado.
    /// </para>
    /// <para>
    /// Y se añade una condición que <c>Resolve</c> no está en posición de
    /// comprobar: el mínimo de noches. Aquel resuelve una noche suelta y no
    /// sabe cuánto dura la estancia, así que le pondría una tarifa de
    /// temporada alta de tres noches mínimo a quien se queda una. El simulador
    /// sí tiene la estancia entera, de modo que una regla que pide más noches
    /// de las que hay queda fuera y gana la siguiente.
    /// </para>
    /// </remarks>
    /// <param name="nights">Noches de la estancia completa, no de esta noche.</param>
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
    /// <param name="rules">Todas las reglas del catálogo; aquí se filtran.</param>
    /// <param name="unitName">Unidad a simular.</param>
    /// <param name="baseRate">Tarifa base de esa unidad, para las noches sin regla.</param>
    /// <param name="checkIn">Día de entrada.</param>
    /// <param name="checkOut">Día de salida, <b>exclusivo</b>: quien se va el 12 no durmió el 12.</param>
    /// <param name="guests">Adultos más niños; multiplica los extras por huésped.</param>
    /// <param name="addons">Extras contratados.</param>
    /// <param name="couponCode">Cupón tal y como se escribió.</param>
    /// <param name="coupons">Los cupones de la propiedad, de <c>core.PromoCodes</c>.</param>
    /// <param name="today">Fecha contra la que se juzga la vigencia del cupón.</param>
    /// <param name="settings">Impuesto y anticipo vigentes.</param>
    /// <param name="longStay">El descuento por estancia larga de la propiedad.</param>
    /// <remarks>
    /// <b>El dinero lo cuenta <see cref="BookingQuoteEngine.Quote(IReadOnlyList{RateRule}, string?, decimal, DateOnly?, DateOnly?, IReadOnlyList{BookingAddon}, decimal, decimal, LongStayPolicy)"/></b>,
    /// el mismo motor que el alta. El simulador solo añade lo que la
    /// auditoría necesita: la regla que perdió cada noche, los mínimos no
    /// alcanzados y por qué no aplicó un cupón.
    /// </remarks>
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

        // Cada extra ya multiplicado va al motor como cantidad: es como el
        // alta los recibe (precio por cantidad).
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
            longStay);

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
    /// <remarks>
    /// Devuelve el cupón aunque no se aplique: el aviso necesita poder decir
    /// «VERANO15 pide 3 noches» y no un genérico «no válido», que obliga a
    /// adivinar qué cambiar.
    /// </remarks>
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

        // Sin distinguir mayúsculas ni espacios de más, como el modal de alta.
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
    /// <remarks>
    /// Son exactamente las que <see cref="Contenders"/> acaba de descartar, y
    /// por eso hay que nombrarlas: explican por qué una temporada alta que
    /// gerencia esperaba ver no aparece en ninguna fila de la tabla. Sin el
    /// aviso, esa ausencia parece un fallo del motor y no una condición de la
    /// propia regla.
    /// </remarks>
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
