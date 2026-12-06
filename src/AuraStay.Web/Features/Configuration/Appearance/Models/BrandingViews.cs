using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Configuration.Appearance.Services;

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
    public string EffectiveColor => Color ?? BrandRules.AuraStayColor;
}

/// <summary>
/// Los ajustes del Centro de Marca que no son el color ni los logos: lo que
/// se lee y se guarda de una vez con
/// <see cref="BrandingService.SaveStudioAsync"/>.
/// </summary>
/// <remarks>
/// Los textos van tal cual se escriben. Vacío es «sin texto», salvo
/// <see cref="TicketBusinessName"/>, que vacío toma el nombre de la propiedad:
/// un ticket sin nombre no sirve.
/// </remarks>
/// <param name="Radius">2, 8 o 14 px.</param>
/// <param name="Typography"><c>modern</c>, <c>editorial</c> o <c>geometric</c>.</param>
/// <param name="LoginCover">
/// <c>resort</c>, <c>forest</c>, <c>boutique</c> o <c>custom</c>. <c>custom</c>
/// pide que antes se haya subido la portada propia.
/// </param>
/// <param name="TicketWidthMm">58 u 80.</param>
/// <param name="AutoMonochrome">
/// <c>false</c> pide que antes se haya subido el PNG monocromático.
/// </param>
public sealed record BrandStudioSettings(
    int Radius,
    string Typography,
    string LoginCover,
    string LoginTitle,
    string LoginSubtitle,
    bool LoginShowSignature,
    string PortalWelcome,
    bool PortalNeutralBubbles,
    bool PortalShowDirectory,
    string TicketBusinessName,
    string TicketContact,
    string TicketFooter,
    bool TicketPrintLogo,
    int TicketWidthMm,
    bool AutoMonochrome,
    bool QrUseBrandColor,
    bool QrShowLogo,
    string QrFrameText);

/// <summary>
/// El Centro de Marca completo para la pantalla: los ajustes, las dos imágenes
/// que no son logos y si quien mira puede cambiarlos.
/// </summary>
/// <param name="PropertyName">Lo que sale en el ticket si el nombre comercial va vacío.</param>
/// <param name="Monochrome">El PNG a una tinta propio, si se subió.</param>
/// <param name="Cover">La portada propia del login, si se subió.</param>
/// <param name="UpdatedAtUtc"><c>null</c> si nunca se ha guardado: son los de AuraStay.</param>
public sealed record BrandStudio(
    BrandStudioSettings Settings,
    string PropertyName,
    LogoInfo? Monochrome,
    LogoInfo? Cover,
    DateTime? UpdatedAtUtc,
    bool CanEdit);

/// <summary>
/// Lo que necesita cada página para pintarse con la marca. Lo da
/// <see cref="BrandingCache"/>, sin consulta por petición.
/// </summary>
/// <param name="PrimaryRgb"><c>"15, 118, 110"</c>, o <c>null</c> sin color propio.</param>
public sealed record BrandSnapshot(string? PrimaryRgb, string? WideLogoUrl, string? SquareLogoUrl)
{
    public static readonly BrandSnapshot None = new(null, null, null);

    /// <summary><c>#RRGGBB</c>, o <c>null</c> sin color propio.</summary>
    public string? Color { get; init; }

    /// <summary>El nombre de la propiedad. Vacío sin propiedad.</summary>
    public string PropertyName { get; init; } = "";

    /// <summary>El PNG monocromático propio, si se subió.</summary>
    public string? MonochromeLogoUrl { get; init; }

    /// <summary>La portada propia, si se subió.</summary>
    public string? CustomCoverUrl { get; init; }

    public BrandStudioSettings Settings { get; init; } = BrandDefaults.Settings;

    /// <summary>La portada que toca: la propia o una de las preinstaladas.</summary>
    public string LoginCoverUrl => BrandDefaults.CoverUrl(Settings.LoginCover, CustomCoverUrl);

    /// <summary>El nombre que va en el ticket.</summary>
    public string TicketBusinessName =>
        string.IsNullOrWhiteSpace(Settings.TicketBusinessName) ? PropertyName : Settings.TicketBusinessName;

    /// <summary>
    /// El icono de la pestaña: el logo cuadrado, o <c>null</c> para el de
    /// AuraStay.
    /// </summary>
    public string? FaviconUrl => SquareLogoUrl;

    /// <summary>
    /// El logo a una tinta para la térmica: el PNG propio si el negocio lo
    /// eligió; si no, el cuadrado, que se pasa a una tinta al pintarlo.
    /// </summary>
    public string? ThermalLogoUrl => !Settings.AutoMonochrome && MonochromeLogoUrl is not null
        ? MonochromeLogoUrl
        : SquareLogoUrl;

    /// <summary>¿Hay que pasar <see cref="ThermalLogoUrl"/> a una tinta al pintarlo?</summary>
    public bool ThermalLogoNeedsFilter => Settings.AutoMonochrome || MonochromeLogoUrl is null;

    /// <summary>
    /// Las variables CSS de la marca, para el <c>style</c> del
    /// <c>&lt;html&gt;</c>: radio y las dos fuentes. El color va aparte, en
    /// <c>--primary-rgb</c>.
    /// </summary>
    public string CssVariables =>
        $"--brand-radius: {Settings.Radius}px; " +
        $"--brand-font-heading: {BrandDefaults.HeadingFont(Settings.Typography)}; " +
        $"--brand-font-body: {BrandDefaults.BodyFont(Settings.Typography)};";
}
