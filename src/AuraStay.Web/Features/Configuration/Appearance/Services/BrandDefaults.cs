using AuraStay.Web.Features.Configuration.Appearance.Models;

namespace AuraStay.Web.Features.Configuration.Appearance.Services;

/// <summary>
/// La marca de AuraStay, que es la que tiene una propiedad hasta que guarda la
/// suya, y las listas cerradas del Centro de Marca.
/// </summary>
public static class BrandDefaults
{
    public const int TitleMax = 120;
    public const int SubtitleMax = 180;
    public const int PortalWelcomeMax = 220;
    public const int BusinessNameMax = 80;
    public const int ContactMax = 140;
    public const int FooterMax = 240;
    public const int QrFrameTextMax = 40;
    public const int MenuPhraseMax = 120;
    public const int WifiNameMax = 32;
    public const int WifiPasswordMax = 63;
    public const int QuickMessageMax = 30;
    public const int MaxQuickMessages = 8;
    public const int PhoneAreaMax = 30;
    public const int PhoneNumberMax = 20;
    public const int MaxPhones = 5;

    /// <summary>4 MB: la portada es una foto a pantalla completa.</summary>
    public const int MaxCoverBytes = 4 * 1_048_576;

    public const string CustomCover = "custom";

    public static readonly IReadOnlyList<int> TicketWidths = [58, 80];

    /// <summary>Las portadas preinstaladas, por clave. Nunca una ruta que mande el navegador.</summary>
    public static readonly IReadOnlyDictionary<string, string> Covers = new Dictionary<string, string>
    {
        ["resort"] = "/assets/images/aurastay/auth-resort.webp",
        ["forest"] = "/assets/images/aurastay/brand-forest.svg",
        ["boutique"] = "/assets/images/aurastay/brand-boutique.svg"
    };

    /// <summary>
    /// Lo que se ve sin haber guardado nada. Los textos son los del login y el
    /// portal de hoy; el ticket no lleva datos de ejemplo («Mi alojamiento», un
    /// teléfono de ceros), porque saldrían impresos.
    /// </summary>
    public static readonly BrandStudioSettings Settings = new(
        LoginCover: "resort",
        LoginTitle: "Operación hotelera clara, directa y en tiempo real.",
        LoginSubtitle: "Cada estancia, cada detalle, en un solo lugar.",
        PortalWelcome: "Ingresa el PIN entregado en recepción para solicitar servicios y chatear con nosotros.",
        WifiName: "",
        WifiPassword: "",
        QuickMessages: ["Toallas extra", "Limpieza", "Hielo / Agua", "Reportar falla", "Extender estancia", "Pedir cuenta"],
        Phones: [new("Emergencias", "911")],
        TicketBusinessName: "",
        TicketContact: "",
        TicketFooter: "¡Gracias por su estancia!",
        TicketWidthMm: 80,
        QrFrameText: "",
        MenuPhrase: "Una buena mesa. Un momento para disfrutar.");

    /// <summary>La portada que toca; <c>custom</c> sin imagen subida cae en la de AuraStay.</summary>
    public static string CoverUrl(string key, string? customUrl) =>
        key == CustomCover
            ? customUrl ?? Covers["resort"]
            : Covers.TryGetValue(key, out var url) ? url : Covers["resort"];

    /// <summary>
    /// Revisa los ajustes antes de guardarlos y los devuelve recortados.
    /// </summary>
    public static string? Validate(BrandStudioSettings input, bool hasCover, out BrandStudioSettings clean)
    {
        clean = input with
        {
            LoginTitle = Text(input.LoginTitle),
            LoginSubtitle = Text(input.LoginSubtitle),
            PortalWelcome = Text(input.PortalWelcome),
            TicketBusinessName = Text(input.TicketBusinessName),
            TicketContact = Text(input.TicketContact),
            TicketFooter = Text(input.TicketFooter),
            QrFrameText = Text(input.QrFrameText),
            MenuPhrase = Text(input.MenuPhrase),
            WifiName = Text(input.WifiName),
            WifiPassword = Text(input.WifiPassword),
            QuickMessages = [.. input.QuickMessages.Select(Text).Where(m => m.Length > 0).Distinct(StringComparer.CurrentCultureIgnoreCase)],
            Phones = [.. input.Phones.Select(p => new PortalPhone(Text(p.Area), Text(p.Number))).Where(p => p.Area.Length + p.Number.Length > 0)]
        };

        if (clean.LoginCover != CustomCover && !Covers.ContainsKey(clean.LoginCover))
            return "Elige una de las portadas o sube una propia.";

        if (clean.LoginCover == CustomCover && !hasCover)
            return "Sube primero la portada propia.";

        if (!TicketWidths.Contains(clean.TicketWidthMm))
            return "El ancho del ticket tiene que ser 58 u 80 mm.";

        if (clean.WifiName.Length == 0 && clean.WifiPassword.Length > 0)
            return "Escribe el nombre de la red Wi-Fi, o borra la clave.";

        if (clean.Phones.Any(p => p.Area.Length == 0 || p.Number.Length == 0))
            return "Cada teléfono útil necesita su área y su número.";

        if (clean.QuickMessages.Count > MaxQuickMessages)
            return $"Caben hasta {MaxQuickMessages} mensajes rápidos.";

        if (clean.Phones.Count > MaxPhones)
            return $"Caben hasta {MaxPhones} teléfonos útiles.";

        return TooLong(clean.LoginTitle, TitleMax, "El titular del login")
            ?? TooLong(clean.LoginSubtitle, SubtitleMax, "El subtítulo del login")
            ?? TooLong(clean.PortalWelcome, PortalWelcomeMax, "La bienvenida del portal")
            ?? TooLong(clean.TicketBusinessName, BusinessNameMax, "El nombre del ticket")
            ?? TooLong(clean.TicketContact, ContactMax, "El contacto del ticket")
            ?? TooLong(clean.TicketFooter, FooterMax, "El pie del ticket")
            ?? TooLong(clean.QrFrameText, QrFrameTextMax, "El texto del marco del QR")
            ?? TooLong(clean.MenuPhrase, MenuPhraseMax, "La frase de la carta")
            ?? TooLong(clean.WifiName, WifiNameMax, "El nombre de la red Wi-Fi")
            ?? TooLong(clean.WifiPassword, WifiPasswordMax, "La clave del Wi-Fi")
            ?? clean.QuickMessages.Select(m => TooLong(m, QuickMessageMax, "Cada mensaje rápido")).FirstOrDefault(e => e is not null)
            ?? clean.Phones.Select(p => TooLong(p.Area, PhoneAreaMax, "El área de un teléfono") ?? TooLong(p.Number, PhoneNumberMax, "Un número de teléfono")).FirstOrDefault(e => e is not null)
            ?? Unprintable(clean);
    }

    /// <summary>
    /// Recorta y unifica los saltos de línea: <c>\r\n</c> cuenta dos caracteres
    /// en el navegador y uno en la base.
    /// </summary>
    private static string Text(string? value) => (value ?? "").Replace("\r\n", "\n").Replace('\r', '\n').Trim();

    private static string? TooLong(string value, int max, string label) =>
        value.Length > max ? $"{label} admite hasta {max} caracteres." : null;

    /// <summary>
    /// Ni caracteres de control (salvo el salto de línea, que el pie del
    /// ticket usa) ni saltos de línea donde no caben.
    /// </summary>
    private static string? Unprintable(BrandStudioSettings s)
    {
        string[] singleLine = [s.LoginTitle, s.LoginSubtitle, s.TicketBusinessName, s.QrFrameText, s.MenuPhrase, s.WifiName, s.WifiPassword,
            .. s.QuickMessages, .. s.Phones.SelectMany(p => new[] { p.Area, p.Number })];
        string[] multiLine = [s.PortalWelcome, s.TicketContact, s.TicketFooter];

        if (singleLine.Any(t => t.Any(char.IsControl)) || multiLine.Any(t => t.Any(c => char.IsControl(c) && c != '\n')))
            return "Hay un carácter que no se puede imprimir. Revisa los textos.";

        return null;
    }
}
