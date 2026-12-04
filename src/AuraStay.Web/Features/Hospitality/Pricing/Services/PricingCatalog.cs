using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Pricing.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Pricing.Services;

/// <summary>
/// Los extras y los cupones con los que simula Tarifas, leídos de la base.
/// </summary>
/// <remarks>
/// <para>
/// Sustituye al catálogo estático de diseño que vivía en este fichero: cinco
/// extras y cuatro cupones escritos a mano. Con él, un extra dado de alta en
/// Servicios premium o un cupón nuevo no existían para el simulador, y la
/// cotización de Tarifas y la del alta podían dar importes distintos.
/// </para>
/// <para>
/// Lee lo mismo que el alta (<c>core.Addons</c> y <c>core.PromoCodes</c>) pero
/// <b>trae también los cupones que el alta no ofrece</b> —caducados, que aún
/// no empiezan o sin usos—, para poder decir por qué no aplican en vez de un
/// genérico «no reconocido». Que aplique o no lo decide
/// <see cref="PricingSimulator.JudgeCoupon"/> con el mismo criterio del alta.
/// </para>
/// <para>
/// El filtro de propiedad lo pone la consulta global del contexto.
/// </para>
/// </remarks>
public sealed class PricingCatalog(AppDbContext db)
{
    /// <summary>Los extras activos, con su forma de cobro.</summary>
    public async Task<IReadOnlyList<PremiumAddon>> GetAddonsAsync(CancellationToken ct = default)
    {
        var rows = await db.Addons
            .AsNoTracking()
            .Where(a => a.IsActive && !a.IsDeleted)
            .OrderBy(a => a.Name)
            .Select(a => new { a.Name, a.Price, a.PricingType })
            .ToListAsync(ct);

        return [.. rows.Select(a => new PremiumAddon(a.Name, a.Price, ToCharge(a.PricingType)))];
    }

    /// <summary>
    /// Los cupones de porcentaje que no están apagados ni borrados, vigentes o no.
    /// </summary>
    /// <remarks>
    /// Los de importe fijo quedan fuera porque el alta tampoco los acepta: un
    /// cupón que aquí descuenta y allí no es una cotización que no se puede
    /// cobrar.
    /// </remarks>
    public async Task<IReadOnlyList<PromoCoupon>> GetCouponsAsync(CancellationToken ct = default) =>
        await db.PromoCodes
            .AsNoTracking()
            .Where(p => p.IsActive && !p.IsDeleted && p.DiscountType == D.DiscountType.Percentage)
            .OrderBy(p => p.Code)
            .Select(p => new PromoCoupon(
                p.Code,
                p.DiscountValue,
                p.MinNights,
                p.ValidFrom,
                p.ValidTo,
                p.MaxUses != null && p.CurrentUses >= p.MaxUses))
            .ToListAsync(ct);

    public static AddonCharge ToCharge(D.AddonPricingType type) => type switch
    {
        D.AddonPricingType.PerNight => AddonCharge.PerNight,
        D.AddonPricingType.PerGuest => AddonCharge.PerGuest,
        _ => AddonCharge.PerStay
    };
}
