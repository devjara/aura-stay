using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Configuration.Appearance.Models;

/// <summary>Un logo subido: dónde se sirve y qué es.</summary>
/// <param name="Url">
/// Ruta con la hora de subida en <c>?v=</c>: al cambiar el logo, cambia la
/// dirección y ningún navegador enseña el viejo de su caché.
/// </param>
public sealed record LogoInfo(LogoVariant Variant, string Url, string ContentType, int SizeBytes, DateTime UploadedAtUtc);

/// <summary>La marca del negocio, para la pantalla de Apariencia.</summary>
/// <param name="Color"><c>#RRGGBB</c>, o <c>null</c> si usa el de AuraStay.</param>
/// <param name="CanEdit">Si quien mira puede cambiarla.</param>
public sealed record Branding(string? Color, LogoInfo? Wide, LogoInfo? Square, bool CanEdit)
{
    /// <summary>El color que se ve: el del negocio o el de AuraStay.</summary>
    public string EffectiveColor => Color ?? Services.BrandRules.AuraStayColor;
}

/// <summary>
/// Lo que necesita cada página para pintarse con la marca: el
/// <c>--primary-rgb</c> y las rutas de los logos. Lo da
/// <see cref="Services.BrandingCache"/>.
/// </summary>
/// <param name="PrimaryRgb"><c>"15, 118, 110"</c>, o <c>null</c> sin color propio.</param>
public sealed record BrandSnapshot(string? PrimaryRgb, string? WideLogoUrl, string? SquareLogoUrl)
{
    public static readonly BrandSnapshot None = new(null, null, null);
}
