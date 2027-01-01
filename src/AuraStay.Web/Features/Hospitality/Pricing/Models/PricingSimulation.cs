using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.Pricing.Models;

/// <summary>
/// Parámetros globales con los que el motor calcula: lo que no depende de la
/// estancia que se esté simulando.
/// </summary>
public sealed record EngineSettings(
    decimal TaxPercent,
    decimal DepositPercent,
    string Currency)
{
    /// <summary>Respaldo si no se pueden leer los de la propiedad: 16 % de IVA, 30 % de anticipo, pesos.</summary>
    public static readonly EngineSettings Current = new(16m, 30m, "MXN");

    public decimal TaxRate => TaxPercent / 100m;

    /// <summary>El impuesto de hospedaje que se suma al precio; 0 si no hay o ya va incluido.</summary>
    public decimal LodgingTaxPercent { get; init; }

    /// <summary>Los alimentos incluidos en la noche, por persona y sin IVA.</summary>
    public decimal? MealsPerGuestNight { get; init; }

    public decimal DepositRate => DepositPercent / 100m;

    /// <summary>El resto que se cobra al llegar.</summary>
    public decimal BalancePercent => 100m - DepositPercent;
}

/// <summary>Cómo se multiplica el precio de un servicio premium.</summary>
public enum AddonCharge
{
    /// <summary>Una vez por reserva, dure lo que dure.</summary>
    PerStay,

    /// <summary>Una vez por cada noche.</summary>
    PerNight,

    /// <summary>Una vez por cada huésped, adultos y niños.</summary>
    PerGuest
}

/// <summary>Un servicio premium del catálogo, con su forma de cobro.</summary>
public sealed record PremiumAddon(string Name, decimal Price, AddonCharge Charge)
{
    public decimal TotalFor(int nights, int guests) => Charge switch
    {
        AddonCharge.PerNight => Price * Math.Max(0, nights),
        AddonCharge.PerGuest => Price * Math.Max(0, guests),
        _ => Price
    };

    public string ChargeLabel => Charge switch
    {
        AddonCharge.PerNight => "por noche",
        AddonCharge.PerGuest => "por huésped",
        _ => "por estancia"
    };

    /// <summary>Id estable para el <c>for</c> de la etiqueta.</summary>
    public string Slug => Name.Replace(' ', '-').ToLowerInvariant();
}

/// <summary>
/// Un cupón de <c>core.PromoCodes</c>, con lo necesario para decir por qué no aplica.
/// </summary>
public sealed record PromoCoupon(
    string Code,
    decimal Percent,
    int MinNights,
    DateOnly ValidFrom,
    DateOnly ExpiresOn,
    bool IsExhausted = false)
{
    public bool IsExpired(DateOnly today) => today > ExpiresOn;

    public bool IsNotYetValid(DateOnly today) => today < ValidFrom;

    public bool CoversStay(int nights) => nights >= MinNights;
}

/// <summary>Por qué un cupón escrito no se aplicó, o que sí se aplicó.</summary>
public enum CouponVerdict
{
    /// <summary>No se escribió ninguno.</summary>
    None,

    Applied,

    /// <summary>No existe, está apagado o no es de porcentaje.</summary>
    Unknown,

    Expired,

    /// <summary>Existe, pero su vigencia todavía no empieza.</summary>
    NotYetValid,

    /// <summary>Existe y está vigente, pero ya no le quedan usos.</summary>
    Exhausted,

    /// <summary>Existe y está vigente, pero la estancia es demasiado corta.</summary>
    TooFewNights
}

/// <summary>
/// Una noche de la estancia y qué regla fijó su precio.
/// </summary>
public sealed record NightLine(
    DateOnly Night,
    decimal BaseRate,
    RateRule? Rule,
    RateRule? RunnerUp)
{
    public decimal FinalRate => Rule?.RatePerNight ?? BaseRate;

    public bool IsBaseRate => Rule is null;

    /// <summary>Fin de semana tal y como lo entienden las reglas: viernes a domingo.</summary>
    public bool IsWeekend =>
        Night.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday or DayOfWeek.Sunday;

    /// <summary>Diferencia con la tarifa base, en porcentaje. <c>null</c> si no hay base contra la que comparar.</summary>
    public int? PercentVsBase => BaseRate <= 0m
        ? null
        : (int)Math.Round((FinalRate - BaseRate) / BaseRate * 100m);
}

/// <summary>Un extra contratado en la simulación, ya multiplicado.</summary>
public sealed record AddonLine(PremiumAddon Addon, decimal Total);

/// <summary>
/// El resultado completo de una simulación: lo que se enseña a la derecha.
/// </summary>
public sealed record QuoteBreakdown
{
    public static readonly QuoteBreakdown Empty = new()
    {
        Nights = [],
        Addons = []
    };

    public required IReadOnlyList<NightLine> Nights { get; init; }

    public required IReadOnlyList<AddonLine> Addons { get; init; }

    /// <summary>Reglas vigentes en esas fechas cuyo mínimo de noches no se alcanza.</summary>
    public IReadOnlyList<RateRule> UnmetMinimums { get; init; } = [];

    public CouponVerdict Verdict { get; init; } = CouponVerdict.None;

    public PromoCoupon? Coupon { get; init; }

    public bool IsValid => Nights.Count > 0;

    public int NightCount => Nights.Count;

    public decimal Lodging => Nights.Sum(n => n.FinalRate);

    public decimal AddonsTotal => Addons.Sum(a => a.Total);

    /// <summary>
    /// Estancia larga más cupón, sobre el hospedaje y nunca sobre los extras.
    /// </summary>
    public decimal Discount { get; init; }

    /// <summary>El porcentaje por estancia larga que entró en <see cref="Discount"/>; 0 si no aplicó.</summary>
    public decimal LongStayPercent { get; init; }

    /// <summary>El porcentaje del cupón que entró en <see cref="Discount"/>; 0 si no aplicó.</summary>
    public decimal CouponPercent => Verdict == CouponVerdict.Applied && Coupon is { } coupon ? coupon.Percent : 0m;

    public decimal TaxableBase => Lodging - Discount + AddonsTotal;

    public decimal Taxes { get; init; }

    public decimal LodgingTax { get; init; }

    public decimal Total => TaxableBase + Taxes + LodgingTax;

    public decimal Deposit { get; init; }

    public decimal Balance => Total - Deposit;

    /// <summary>La tarifa media por noche, para el encabezado del ticket.</summary>
    public decimal AverageRate => NightCount == 0
        ? 0m
        : Math.Round(Lodging / NightCount, 2);
}
