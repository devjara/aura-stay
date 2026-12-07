using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;

namespace AuraStay.Web.Features.Configuration.Appearance.Services;

/// <summary>
/// Los QR del panel con la marca de la propiedad de la sesión: lo que llaman
/// la carta, las placas, las etiquetas y los tickets.
/// </summary>
public sealed class BrandQrService(ITenantContext tenant, BrandingCache cache)
{
    /// <summary>El QR en SVG con la marca, listo para ponerlo en la página con <c>MarkupString</c>.</summary>
    public async Task<string> SvgAsync(string payload, QrMedium medium, string ariaLabel,
        double? sizeMm = null, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId)
            return BrandQr.Svg(payload, "#000000", null, false, ariaLabel, sizeMm);

        var brand = await cache.ForAsync(propertyId, ct);
        var settings = brand.Settings;
        var color = BrandQr.ModuleColor(brand.Color, settings.QrUseBrandColor, medium);

        BrandImage? logo = null;
        var monochrome = false;

        if (settings.QrShowLogo)
        {
            if (medium != QrMedium.Screen && !settings.AutoMonochrome && brand.MonochromeLogoUrl is not null)
            {
                logo = await cache.ImageAsync(propertyId, LogoVariant.Monochrome, ct);
            }

            if (logo is null && brand.SquareLogoUrl is not null)
            {
                logo = await cache.ImageAsync(propertyId, LogoVariant.Square, ct);
                monochrome = medium != QrMedium.Screen;
            }
        }

        return BrandQr.Svg(payload, color, logo, monochrome, ariaLabel, sizeMm);
    }

    /// <summary>
    /// El nombre del negocio para lo que va impreso junto al QR: el nombre
    /// comercial del ticket, o el de la propiedad. Sin propiedad, «AuraStay».
    /// </summary>
    public async Task<string> BusinessNameAsync(CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId)
            return "AuraStay";

        var name = (await cache.ForAsync(propertyId, ct)).TicketBusinessName;

        return string.IsNullOrWhiteSpace(name) ? "AuraStay" : name;
    }

    /// <summary>
    /// ¿Cabe en un QR? Para validar un destino antes de guardarlo, sin dibujar
    /// nada. Devuelve el error en castellano, o <c>null</c>.
    /// </summary>
    public static string? Check(string payload)
    {
        try
        {
            BrandQr.Layout(payload, withLogo: true);
            return null;
        }
        catch (ArgumentException ex)
        {
            return ex.Message;
        }
    }
}
