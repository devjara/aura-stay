using System.Text.Json;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Configuration.Appearance.Services;

namespace AuraStay.Web.Features.Configuration.Appearance.Models;

/// <summary>Un logo subido: dónde se sirve y qué es.</summary>
public sealed record LogoInfo(LogoVariant Variant, string Url, string ContentType, int SizeBytes, DateTime UploadedAtUtc);

/// <summary>Un teléfono útil del portal del huésped.</summary>
public sealed record PortalPhone(string Area, string Number);

/// <summary>Lo que el negocio personaliza, aparte del color y las imágenes.</summary>
public sealed record BrandStudioSettings(
    string LoginCover,
    string LoginTitle,
    string LoginSubtitle,
    string PortalWelcome,
    string WifiName,
    string WifiPassword,
    IReadOnlyList<string> QuickMessages,
    IReadOnlyList<PortalPhone> Phones,
    string TicketBusinessName,
    string TicketContact,
    string TicketFooter,
    int TicketWidthMm,
    string QrFrameText,
    string MenuPhrase)
{
    private string Content => JsonSerializer.Serialize(this);

    /// <summary>Compara también lo que hay dentro de las listas.</summary>
    public bool Equals(BrandStudioSettings? other) => other is not null && Content == other.Content;

    public override int GetHashCode() => Content.GetHashCode();
}

/// <summary>La marca del negocio completa, para la pantalla de Apariencia.</summary>
public sealed record BrandStudio(
    BrandStudioSettings Settings,
    string PropertyName,
    string? Color,
    LogoInfo? Wide,
    LogoInfo? Square,
    LogoInfo? Cover,
    DateTime? UpdatedAtUtc,
    bool CanEdit)
{
    /// <summary>El color que se ve: el del negocio o el de AuraStay.</summary>
    public string EffectiveColor => Color ?? BrandRules.AuraStayColor;
}

/// <summary>
/// Lo que necesita cada página para pintarse con la marca. Lo da
/// <see cref="BrandingCache"/>, sin consulta por petición.
/// </summary>
public sealed record BrandSnapshot(string? PrimaryRgb, string? WideLogoUrl, string? SquareLogoUrl)
{
    public static readonly BrandSnapshot None = new(null, null, null);

    /// <summary><c>#RRGGBB</c>, o <c>null</c> sin color propio.</summary>
    public string? Color { get; init; }

    /// <summary>El nombre de la propiedad. Vacío sin propiedad.</summary>
    public string PropertyName { get; init; } = "";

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
}
