using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Pricing.Models;
using Microsoft.EntityFrameworkCore;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Hospitality.Pricing.Services;

/// <summary>
/// Los extras y los cupones con los que simula Tarifas, leídos de la base.
/// </summary>
public sealed class PricingCatalog(IDbContextFactory<AppDbContext> dbFactory)
{
    /// <summary>Los extras activos, con su forma de cobro.</summary>
    public async Task<IReadOnlyList<PremiumAddon>> GetAddonsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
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
    public async Task<IReadOnlyList<PromoCoupon>> GetCouponsAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.PromoCodes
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
    }

    public static AddonCharge ToCharge(D.AddonPricingType type) => type switch
    {
        D.AddonPricingType.PerNight => AddonCharge.PerNight,
        D.AddonPricingType.PerGuest => AddonCharge.PerGuest,
        _ => AddonCharge.PerStay
    };
}
