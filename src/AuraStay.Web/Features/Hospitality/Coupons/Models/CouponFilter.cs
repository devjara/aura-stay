using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Coupons.Models;

/// <summary>Qué subconjunto de cupones se está mirando.</summary>
/// <remarks>
/// Seis estados y no un par de casillas, porque las preguntas que trae quien
/// abre esta pantalla son distintas entre sí: «qué estoy ofreciendo ahora
/// mismo» no es «qué tengo encendido», y un cupón encendido puede estar
/// agotado, caducado o aún sin empezar.
/// </remarks>
public enum CouponScope
{
    /// <summary>Encendidos, dentro de vigencia y con usos libres: lo que de verdad se puede canjear hoy.</summary>
    Active,

    /// <summary>Hoy cae en su vigencia, encendidos o no.</summary>
    CurrentToday,

    /// <summary>Su vigencia empieza más adelante.</summary>
    Scheduled,

    /// <summary>Se quedaron sin usos.</summary>
    Exhausted,

    /// <summary>Su último día ya pasó.</summary>
    Expired,

    /// <summary>Apagados a mano.</summary>
    Inactive,

    /// <summary>Sin filtro de estado.</summary>
    All
}

/// <summary>Filtro por tipo de descuento.</summary>
public enum CouponTypeFilter
{
    All,
    Percentage,
    Fixed
}

/// <summary>
/// Lo que la barra de filtros deja elegir.
/// </summary>
/// <remarks>
/// Un <c>record</c> inmutable, como los filtros de las otras vistas: la barra
/// no guarda estado propio, emite uno nuevo y la página decide. Así no hay dos
/// copias del filtro que puedan desincronizarse.
/// </remarks>
public sealed record CouponFilter
{
    public string? Search { get; init; }

    public CouponScope Scope { get; init; } = CouponScope.Active;

    public CouponTypeFilter Type { get; init; } = CouponTypeFilter.All;

    /// <summary>Hay algo que limpiar. <c>Active</c> es el estado por defecto, no un filtro puesto.</summary>
    public bool HasAnyFilter =>
        !string.IsNullOrWhiteSpace(Search)
        || Scope != CouponScope.Active
        || Type != CouponTypeFilter.All;

    /// <summary>
    /// El cupón entra en el filtro.
    /// </summary>
    /// <remarks>
    /// Vive en el filtro y no en el servicio para que la página pueda
    /// preguntarlo sin ir a la base: al apagar un cupón desde su fila hace
    /// falta saber si con eso se sale de la lista, y avisar, porque una fila
    /// que desaparece sin explicación parece un borrado.
    /// </remarks>
    public bool Matches(PromoCode coupon, DateOnly today)
    {
        if (!MatchesSearch(coupon) || !MatchesType(coupon))
            return false;

        return Scope switch
        {
            CouponScope.Active => coupon.IsRedeemable(today),
            CouponScope.CurrentToday => coupon.Phase(today) == CouponPhase.Current,
            CouponScope.Scheduled => coupon.Phase(today) == CouponPhase.Scheduled,
            CouponScope.Exhausted => coupon.IsExhausted,
            CouponScope.Expired => coupon.Phase(today) == CouponPhase.Expired,
            CouponScope.Inactive => !coupon.IsActive,
            _ => true
        };
    }

    private bool MatchesSearch(PromoCode coupon) =>
        string.IsNullOrWhiteSpace(Search)
        || coupon.Code.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase);

    private bool MatchesType(PromoCode coupon) => Type switch
    {
        CouponTypeFilter.Percentage => coupon.Type == DiscountType.Percentage,
        CouponTypeFilter.Fixed => coupon.Type == DiscountType.Fixed,
        _ => true
    };
}

public static class CouponFilterText
{
    public static string Label(this CouponScope scope) => scope switch
    {
        CouponScope.Active => "Activos",
        CouponScope.CurrentToday => "Vigentes hoy",
        CouponScope.Scheduled => "Programados",
        CouponScope.Exhausted => "Agotados",
        CouponScope.Expired => "Expirados",
        CouponScope.Inactive => "Inactivos",
        _ => "Todos los estados"
    };

    public static string Label(this CouponTypeFilter type) => type switch
    {
        CouponTypeFilter.Percentage => "Porcentaje (%)",
        CouponTypeFilter.Fixed => "Monto fijo ($)",
        _ => "Todos los tipos"
    };
}

/// <summary>
/// Los cuatro números de la tira superior.
/// </summary>
/// <remarks>
/// <para>
/// Hablan del catálogo entero y no de lo que el filtro deja ver, igual que en
/// Reglas de tarifa: un KPI que cambiara al teclear en el buscador no sería un
/// indicador, sería un recuento de la tabla.
/// </para>
/// <para>
/// <b>Lleva <c>Equals</c> escrito a mano</b> por lo que ya pasó con
/// <c>RateRuleKpis</c>: un <c>record</c> con un miembro de referencia compara
/// ese miembro por referencia, y dos cálculos del mismo estado salían
/// distintos. Aquí todos los miembros son de valor, así que el generado basta
/// —pero conviene recordar por qué hay que mirarlo si algún día se añade una
/// lista.
/// </para>
/// </remarks>
/// <param name="ActiveCount">Canjeables hoy.</param>
/// <param name="Redemptions">Canjes acumulados de los cupones activos.</param>
/// <param name="AtRisk">Por agotarse o por vencer en menos de una semana.</param>
/// <param name="SavingsThisMonth">Descuento concedido en el mes, en dinero.</param>
public readonly record struct CouponKpis(
    int ActiveCount,
    int Redemptions,
    int AtRisk,
    decimal SavingsThisMonth)
{
    public static readonly CouponKpis Empty = new(0, 0, 0, 0m);
}
