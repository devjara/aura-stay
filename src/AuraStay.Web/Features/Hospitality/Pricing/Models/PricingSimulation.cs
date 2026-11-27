using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.Pricing.Models;

/// <summary>
/// Parámetros globales con los que el motor calcula: lo que no depende de la
/// estancia que se esté simulando.
/// </summary>
/// <remarks>
/// Hoy son constantes de la propiedad. Cuando exista la pantalla de
/// configuración saldrán de <c>core.Properties</c> —el impuesto y el anticipo
/// ya están ahí— y esto será lo que esa pantalla edite.
/// </remarks>
/// <param name="TaxPercent">Impuesto sobre la base gravable, en porcentaje.</param>
/// <param name="DepositPercent">Anticipo que se pide al reservar, en porcentaje del total.</param>
/// <param name="Currency">Moneda base en la que se cotiza.</param>
public sealed record EngineSettings(
    decimal TaxPercent,
    decimal DepositPercent,
    string Currency)
{
    /// <summary>Lo que hace la propiedad hoy: 16 % de IVA, 30 % de anticipo, pesos.</summary>
    public static readonly EngineSettings Current = new(16m, 30m, "MXN");

    public decimal TaxRate => TaxPercent / 100m;

    public decimal DepositRate => DepositPercent / 100m;

    /// <summary>El resto que se cobra al llegar.</summary>
    public decimal BalancePercent => 100m - DepositPercent;
}

/// <summary>Cómo se multiplica el precio de un servicio premium.</summary>
/// <remarks>
/// Es la diferencia entre cobrar un desayuno una vez o cobrarlo por persona y
/// noche, que en una estancia larga es un factor de veinte. Un extra sin tipo
/// de cobro declarado es una cotización que se equivoca en silencio.
/// </remarks>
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

/// <summary>Un cupón del catálogo, con su vigencia y su mínimo de noches.</summary>
/// <param name="ExpiresOn">Último día en que sirve, incluido.</param>
public sealed record PromoCoupon(
    string Code,
    decimal Percent,
    int MinNights,
    DateOnly ExpiresOn)
{
    public bool IsExpired(DateOnly today) => today > ExpiresOn;

    public bool CoversStay(int nights) => nights >= MinNights;
}

/// <summary>Por qué un cupón escrito no se aplicó, o que sí se aplicó.</summary>
public enum CouponVerdict
{
    /// <summary>No se escribió ninguno.</summary>
    None,

    Applied,
    Unknown,
    Expired,

    /// <summary>Existe y está vigente, pero la estancia es demasiado corta.</summary>
    TooFewNights
}

/// <summary>
/// Una noche de la estancia y qué regla fijó su precio.
/// </summary>
/// <remarks>
/// Es la fila que da sentido a la pantalla. Enseñar solo el total obliga a
/// confiar en el motor; enseñar la noche con su regla permite auditarlo, que
/// es justo lo que hace falta cuando dos temporadas se traslapan.
/// </remarks>
/// <param name="Rule">La regla que ganó, o <c>null</c> si se cobró la tarifa base.</param>
/// <param name="RunnerUp">
/// La regla que perdió el traslape, si hubo alguna. No cambia el precio: está
/// para poder explicar por qué esa noche cuesta lo que cuesta.
/// </param>
public sealed record NightLine(
    DateOnly Night,
    decimal BaseRate,
    RateRule? Rule,
    RateRule? RunnerUp)
{
    public decimal FinalRate => Rule?.RatePerNight ?? BaseRate;

    public bool IsBaseRate => Rule is null;

    /// <summary>Fin de semana tal y como lo entienden las reglas: viernes a domingo.</summary>
    /// <remarks>
    /// Mismo corte que <c>RuleDays.FridayToSunday</c>, y no el viernes-sabado
    /// de andar por casa. Si la insignia dijera una cosa y la regla de al lado
    /// otra, la tabla se leeria como si el motor se hubiera equivocado.
    /// </remarks>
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

    /// <summary>El descuento solo baja el hospedaje, nunca los extras.</summary>
    public decimal Discount => Verdict == CouponVerdict.Applied && Coupon is { } coupon
        ? Math.Round(Lodging * (coupon.Percent / 100m), 2)
        : 0m;

    public decimal TaxableBase => Lodging - Discount + AddonsTotal;

    public decimal Taxes { get; init; }

    public decimal Total => TaxableBase + Taxes;

    public decimal Deposit { get; init; }

    public decimal Balance => Total - Deposit;

    /// <summary>La tarifa media por noche, para el encabezado del ticket.</summary>
    public decimal AverageRate => NightCount == 0
        ? 0m
        : Math.Round(Lodging / NightCount, 2);
}
