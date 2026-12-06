namespace AuraStay.Web.Features.Configuration.Appearance.Models;

/// <summary>Borrador editable de los ajustes del negocio, antes de guardarlos.</summary>
public sealed class BrandStudioDraft
{
    public int Radius { get; set; } = 8;
    public string Typography { get; set; } = "modern";
    public string Cover { get; set; } = "/assets/images/aurastay/auth-resort.webp";
    public string WelcomeTitle { get; set; } = "Operación hotelera clara, directa y en tiempo real.";
    public string WelcomeSubtitle { get; set; } = "Cada estancia, cada detalle, en un solo lugar.";
    public bool ShowSignature { get; set; } = true;
    public string PortalWelcome { get; set; } = "Ingresa el PIN entregado en recepción para solicitar servicios y chatear con nosotros.";
    public bool NeutralBubbles { get; set; }
    public bool ShowExtensions { get; set; } = true;
    public string BusinessName { get; set; } = "";
    public string BusinessContact { get; set; } = "";
    public string TicketFooter { get; set; } = "¡Gracias por su estancia!";
    public bool PrintLogo { get; set; } = true;
    public bool AutoMonochrome { get; set; } = true;
    public string? MonochromeLogo { get; set; }
    public int TicketWidth { get; set; } = 80;
    public string CoverKey { get; set; } = "resort";
    public bool QrUseBrandColor { get; set; } = true;
    public bool QrShowLogo { get; set; } = true;
    public string QrFrameText { get; set; } = "";
    public string PropertyName { get; set; } = "";
    public string EffectiveBusinessName => string.IsNullOrWhiteSpace(BusinessName) ? PropertyName : BusinessName;

    public BrandStudioSettings ToSettings() => new(Radius, Typography, CoverKey,
        WelcomeTitle, WelcomeSubtitle, ShowSignature, PortalWelcome, NeutralBubbles,
        ShowExtensions, BusinessName, BusinessContact, TicketFooter, PrintLogo,
        TicketWidth, AutoMonochrome, QrUseBrandColor, QrShowLogo, QrFrameText);

    public static BrandStudioDraft FromStudio(BrandStudio studio) => new()
    {
        PropertyName = studio.PropertyName,
        Radius = studio.Settings.Radius, Typography = studio.Settings.Typography,
        CoverKey = studio.Settings.LoginCover,
        Cover = Services.BrandDefaults.CoverUrl(studio.Settings.LoginCover, studio.Cover?.Url),
        WelcomeTitle = studio.Settings.LoginTitle, WelcomeSubtitle = studio.Settings.LoginSubtitle,
        ShowSignature = studio.Settings.LoginShowSignature, PortalWelcome = studio.Settings.PortalWelcome,
        NeutralBubbles = studio.Settings.PortalNeutralBubbles, ShowExtensions = studio.Settings.PortalShowDirectory,
        BusinessName = studio.Settings.TicketBusinessName, BusinessContact = studio.Settings.TicketContact,
        TicketFooter = studio.Settings.TicketFooter, PrintLogo = studio.Settings.TicketPrintLogo,
        TicketWidth = studio.Settings.TicketWidthMm, AutoMonochrome = studio.Settings.AutoMonochrome,
        MonochromeLogo = studio.Monochrome?.Url, QrUseBrandColor = studio.Settings.QrUseBrandColor,
        QrShowLogo = studio.Settings.QrShowLogo, QrFrameText = studio.Settings.QrFrameText
    };
    public string TitleFont => Typography == "editorial" ? "Georgia, 'Times New Roman', serif" : Typography == "geometric" ? "'Trebuchet MS', Arial, sans-serif" : "system-ui, sans-serif";
    public string BodyFont => Typography == "geometric" ? "'Trebuchet MS', Arial, sans-serif" : "system-ui, sans-serif";
}
