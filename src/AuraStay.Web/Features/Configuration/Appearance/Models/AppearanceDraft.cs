using AuraStay.Web.Features.Configuration.Appearance.Services;

namespace AuraStay.Web.Features.Configuration.Appearance.Models;

/// <summary>Un teléfono mientras se escribe.</summary>
public sealed class PhoneDraft
{
    public string Area { get; set; } = "";
    public string Number { get; set; } = "";
}

/// <summary>Una imagen elegida que todavía no se guarda.</summary>
public sealed record PendingImage(byte[] Bytes, string ContentType, string PreviewUrl);

/// <summary>Lo que se está escribiendo en Apariencia, antes de guardarlo.</summary>
public sealed class AppearanceDraft
{
    public string Color { get; set; } = BrandRules.AuraStayColor;
    public string Cover { get; set; } = "resort";
    public string Title { get; set; } = "";
    public string Subtitle { get; set; } = "";
    public string Welcome { get; set; } = "";
    public string WifiName { get; set; } = "";
    public string WifiPassword { get; set; } = "";
    public List<string> QuickMessages { get; set; } = [];
    public List<PhoneDraft> Phones { get; set; } = [];
    public string TicketName { get; set; } = "";
    public string TicketContact { get; set; } = "";
    public string TicketFooter { get; set; } = "";
    public int TicketWidth { get; set; } = 80;
    public string QrText { get; set; } = "";
    public string MenuPhrase { get; set; } = "";

    /// <summary>El color normalizado, o <c>null</c> si lo escrito no es un color.</summary>
    public string? ValidColor =>
        !string.IsNullOrWhiteSpace(Color) && BrandRules.TryNormalizeColor(Color, out var color) ? color : null;

    /// <summary>El de AuraStay se guarda vacío, que es como se distingue de uno propio.</summary>
    public string ColorToSave => ValidColor is { } color && color != BrandRules.AuraStayColor ? color : ValidColor is null ? Color : "";

    public BrandStudioSettings ToSettings() => new(
        Cover, Title, Subtitle, Welcome, WifiName, WifiPassword, [.. QuickMessages],
        [.. Phones.Select(p => new PortalPhone(p.Area, p.Number))],
        TicketName, TicketContact, TicketFooter, TicketWidth, QrText, MenuPhrase);

    public static AppearanceDraft From(BrandStudio studio) => new()
    {
        Color = studio.EffectiveColor,
        Cover = studio.Settings.LoginCover,
        Title = studio.Settings.LoginTitle,
        Subtitle = studio.Settings.LoginSubtitle,
        Welcome = studio.Settings.PortalWelcome,
        WifiName = studio.Settings.WifiName,
        WifiPassword = studio.Settings.WifiPassword,
        QuickMessages = [.. studio.Settings.QuickMessages],
        Phones = [.. studio.Settings.Phones.Select(p => new PhoneDraft { Area = p.Area, Number = p.Number })],
        TicketName = studio.Settings.TicketBusinessName,
        TicketContact = studio.Settings.TicketContact,
        TicketFooter = studio.Settings.TicketFooter,
        TicketWidth = studio.Settings.TicketWidthMm,
        QrText = studio.Settings.QrFrameText,
        MenuPhrase = studio.Settings.MenuPhrase
    };

    /// <summary>Agrega un mensaje rápido si no está repetido y todavía cabe.</summary>
    public bool AddQuickMessage(string text)
    {
        var message = text.Trim();

        if (message.Length == 0 || QuickMessages.Count >= BrandDefaults.MaxQuickMessages
            || QuickMessages.Contains(message, StringComparer.CurrentCultureIgnoreCase))
            return false;

        QuickMessages.Add(message);
        return true;
    }
}
