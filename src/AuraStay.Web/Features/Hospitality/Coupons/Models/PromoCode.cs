using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Coupons.Models;

/// <summary>
/// Un cupón tal y como lo necesita la pantalla.
/// </summary>
/// <remarks>
/// <para>
/// No se reutiliza <c>Bookings.Models.Coupon</c> y es deliberado: aquel es lo
/// que la cotización necesita saber de un cupón <b>ya filtrado</b> —código,
/// porcentaje y mínimo de noches— y por eso ni siquiera tiene fechas. Esta
/// pantalla administra el cupón entero, incluido lo que lo deja fuera de aquel
/// catálogo: la vigencia, el límite de usos y el interruptor.
/// </para>
/// <para>
/// Darle los dos papeles a un solo tipo obligaría a que la cotización cargara
/// con campos que no debe mirar, y el día que uno los mirara estaría cobrando
/// con un cupón caducado.
/// </para>
/// </remarks>
public sealed record PromoCode
{
    public required Guid Id { get; init; }

    public required string Code { get; init; }

    public required DiscountType Type { get; init; }

    /// <summary>Porcentaje (0–100) o importe, según <see cref="Type"/>.</summary>
    public required decimal Value { get; init; }

    public int MinNights { get; init; } = 1;

    public required DateOnly ValidFrom { get; init; }

    /// <summary>Último día de vigencia, <b>incluido</b>.</summary>
    public required DateOnly ValidTo { get; init; }

    /// <summary><c>null</c> es ilimitado, que no es lo mismo que cero.</summary>
    public int? MaxUses { get; init; }

    public int CurrentUses { get; init; }

    public bool IsActive { get; init; } = true;

    // ───────────────────────── Derivados ─────────────────────────

    public bool IsPercentage => Type == DiscountType.Percentage;

    /// <summary>«15% OFF» o «$500 MXN», que es como se dice en voz alta.</summary>
    public string DiscountLabel => IsPercentage
        ? $"{Value.ToString("0.#", Money.Culture)}% OFF"
        : Money.Format(Value);

    public string TypeLabel => IsPercentage ? "Porcentaje" : "Monto fijo";

    public string MinNightsLabel => MinNights <= 1
        ? "Sin mínimo"
        : $"Mín. {MinNights} noches";

    public bool IsUnlimited => MaxUses is null;

    /// <summary>
    /// Se acabaron los usos.
    /// </summary>
    /// <remarks>
    /// Con <c>&gt;=</c> y no <c>==</c>: la restricción de la base impide pasarse,
    /// pero un contador que se arreglara a mano por SQL podría quedar por
    /// encima, y entonces un cupón agotado se enseñaría como disponible.
    /// </remarks>
    public bool IsExhausted => MaxUses is { } max && CurrentUses >= max;

    public int UsagePercent => MaxUses is { } max && max > 0
        ? Math.Clamp((int)Math.Round(CurrentUses * 100m / max), 0, 100)
        : 0;

    /// <summary>Desde el 80 % conviene mirarlo antes de anunciarlo otra vez.</summary>
    public bool IsRunningOut => !IsExhausted && MaxUses is not null && UsagePercent >= 80;

    public CouponPhase Phase(DateOnly today) =>
        ValidTo < today ? CouponPhase.Expired
      : ValidFrom > today ? CouponPhase.Scheduled
      : CouponPhase.Current;

    /// <summary>Días que faltan para que caduque. Negativo si ya caducó.</summary>
    public int DaysToExpiry(DateOnly today) => ValidTo.DayNumber - today.DayNumber;

    /// <summary>Caduca dentro de una semana y todavía sirve.</summary>
    public bool IsExpiringSoon(DateOnly today) =>
        Phase(today) == CouponPhase.Current && DaysToExpiry(today) < 7;

    /// <summary>
    /// Hoy alguien podría canjearlo.
    /// </summary>
    /// <remarks>
    /// Las cuatro condiciones a la vez. Es el mismo criterio con el que
    /// <c>BookingService.GetCouponsAsync</c> arma el catálogo del alta, y por
    /// eso un cupón que aquí no se ve canjeable tampoco aparece allí.
    /// </remarks>
    public bool IsRedeemable(DateOnly today) =>
        IsActive && Phase(today) == CouponPhase.Current && !IsExhausted;

    /// <summary>
    /// Se puede borrar.
    /// </summary>
    /// <remarks>
    /// Un cupón redimido está citado por reservas que ya se cobraron: borrarlo
    /// dejaría un descuento sin nada a lo que apuntar, que es justo el fallo
    /// que el alta tuvo con <c>PromoCodeId</c> en <c>null</c>. Para retirarlo
    /// de circulación está el interruptor.
    /// </remarks>
    public bool CanDelete => CurrentUses == 0;
}

/// <summary>En qué punto de su vigencia está un cupón.</summary>
public enum CouponPhase
{
    /// <summary>Todavía no empieza.</summary>
    Scheduled,

    /// <summary>Hoy cae dentro de la vigencia.</summary>
    Current,

    /// <summary>Ya pasó su último día.</summary>
    Expired
}

public static class CouponPhaseText
{
    public static string Label(this CouponPhase phase) => phase switch
    {
        CouponPhase.Scheduled => "Programado",
        CouponPhase.Expired => "Expirado",
        _ => "Vigente"
    };

    public static string BadgeClass(this CouponPhase phase) => phase switch
    {
        CouponPhase.Scheduled => "bg-info-transparent",
        CouponPhase.Expired => "bg-light text-muted",
        _ => "bg-success-transparent"
    };
}
