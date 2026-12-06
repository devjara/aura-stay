namespace AuraStay.Web.Features.Configuration.Appearance.Models;

/// <summary>Ajustes de la versión inicial, editables solo en la vista actual.</summary>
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
    public string BusinessName { get; set; } = "Mi alojamiento";
    public string BusinessContact { get; set; } = "Dirección de la propiedad · Tel. 000 000 0000";
    public string TicketFooter { get; set; } = "Red Wi-Fi: Aura_Guest\n¡Gracias por su estancia!";
    public bool PrintLogo { get; set; } = true;
    public bool AutoMonochrome { get; set; } = true;
    public string? MonochromeLogo { get; set; }
    public int TicketWidth { get; set; } = 80;
    public string TitleFont => Typography == "editorial" ? "Georgia, 'Times New Roman', serif" : Typography == "geometric" ? "'Trebuchet MS', Arial, sans-serif" : "system-ui, sans-serif";
    public string BodyFont => Typography == "geometric" ? "'Trebuchet MS', Arial, sans-serif" : "system-ui, sans-serif";
}
