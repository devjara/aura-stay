using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;

namespace AuraStay.Web.Features.Configuration.Appearance.Services;

/// <summary>
/// Los QR del panel con la marca de la propiedad de la sesión: lo que llaman
/// la carta, las placas, las etiquetas y los tickets.
/// </summary>
/// <remarks>
/// <para>
/// Lee la marca de <see cref="BrandingCache"/>, así que no consulta la base por
/// cada QR. Los ajustes son los del bloque «Códigos QR» de Apariencia: color
/// sí o no y logo sí o no.
/// </para>
/// <para>
/// <b>Qué logo va en el centro:</b> en pantalla, el cuadrado. En térmica y
/// grabado, el monocromático propio si el negocio lo eligió; si no, el
/// cuadrado pasado a una tinta. <b>Nunca el horizontal</b>: deformado en un
/// cuadrado deja de leerse. Sin logo cuadrado, el QR sale sin logo.
/// </para>
/// <para>
/// Sin propiedad, o si la marca no se puede leer, el QR sale igual, negro y
/// sin logo: un comprobante no se queda sin código por la marca.
/// </para>
/// </remarks>
public sealed class BrandQrService(ITenantContext tenant, BrandingCache cache)
{
    /// <summary>El QR en SVG con la marca, listo para ponerlo en la página con <c>MarkupString</c>.</summary>
    /// <param name="payload">Lo que se lee al escanear: una dirección o un folio.</param>
    /// <param name="ariaLabel">Lo que oye un lector de pantalla, en castellano.</param>
    /// <param name="sizeMm">Tamaño físico, para el archivo que se descarga.</param>
    /// <exception cref="ArgumentException">Vacío, o demasiado largo para un QR.</exception>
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
