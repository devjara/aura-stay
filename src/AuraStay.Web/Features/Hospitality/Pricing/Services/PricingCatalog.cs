using AuraStay.Web.Features.Hospitality.Pricing.Models;

namespace AuraStay.Web.Features.Hospitality.Pricing.Services;

/// <summary>
/// Los extras y los cupones con los que se simula, mientras no existan sus
/// pantallas.
/// </summary>
/// <remarks>
/// <para>
/// <b>Son datos de diseño, no una fuente de verdad.</b> Los cinco extras son
/// los mismos que siembra <c>BookingMockService</c> y los tres cupones los
/// mismos de <c>core.PromoCodes</c>; lo que se añade aquí —el tipo de cobro de
/// cada extra y la vigencia de cada cupón— es lo que esas tablas todavía no
/// guardan y la simulación necesita para no mentir.
/// </para>
/// <para>
/// Cuando existan <c>/hospitality/addons</c> y <c>/hospitality/promo-codes</c>,
/// esto se sustituye por sus servicios. Está en un solo fichero para que ese
/// día no haya que ir a buscarlo por la vista.
/// </para>
/// </remarks>
public static class PricingCatalog
{
    /// <summary>
    /// Los cinco extras de la semilla, con el tipo de cobro que les
    /// corresponde.
    /// </summary>
    /// <remarks>
    /// El tipo no es decorativo: el desayuno se cobra por huésped y noche en
    /// medio sector, y la cuna una sola vez. Mientras <c>core.Addons</c> no
    /// tenga la columna, el reparto de aquí es el que hace que la simulación
    /// se parezca a la factura.
    /// </remarks>
    public static readonly IReadOnlyList<PremiumAddon> Addons =
    [
        new("Desayuno buffet", 320m, AddonCharge.PerGuest),
        new("Traslado aeropuerto", 850m, AddonCharge.PerStay),
        new("Masaje en suite", 1_200m, AddonCharge.PerStay),
        new("Cena romántica", 1_800m, AddonCharge.PerStay),
        new("Limpieza diaria", 180m, AddonCharge.PerNight)
    ];

    /// <summary>
    /// Los tres cupones sembrados más uno caducado.
    /// </summary>
    /// <remarks>
    /// El caducado está a propósito: una pantalla que solo sabe enseñar el
    /// caso bueno no deja ver cómo avisa del malo, y «cupón expirado» es la
    /// respuesta que recepción más necesita entender.
    /// </remarks>
    public static readonly IReadOnlyList<PromoCoupon> Coupons =
    [
        new("AURA10", 10m, MinNights: 1, ExpiresOn: new DateOnly(2027, 12, 31)),
        new("VERANO15", 15m, MinNights: 3, ExpiresOn: new DateOnly(2027, 9, 30)),
        new("RESIDENTE20", 20m, MinNights: 2, ExpiresOn: new DateOnly(2027, 12, 31)),
        new("INVIERNO25", 25m, MinNights: 2, ExpiresOn: new DateOnly(2026, 3, 31))
    ];

    /// <summary>Busca por código sin distinguir mayúsculas ni espacios de más.</summary>
    public static PromoCoupon? Find(string? code) =>
        string.IsNullOrWhiteSpace(code)
            ? null
            : Coupons.FirstOrDefault(c =>
                string.Equals(c.Code, code.Trim(), StringComparison.OrdinalIgnoreCase));
}
