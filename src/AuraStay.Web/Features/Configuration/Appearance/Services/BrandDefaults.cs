using AuraStay.Web.Features.Configuration.Appearance.Models;

namespace AuraStay.Web.Features.Configuration.Appearance.Services;

/// <summary>
/// La marca de AuraStay, que es la que tiene una propiedad hasta que guarda la
/// suya, y las listas cerradas del Centro de Marca.
/// </summary>
/// <remarks>
/// Las listas están también en los CHECK de <c>core.PropertyBrandSettings</c>.
/// Si se añade una opción, van las dos cosas y una migración.
/// </remarks>
public static class BrandDefaults
{
    public const int TitleMax = 120;
    public const int SubtitleMax = 180;
    public const int PortalWelcomeMax = 220;
    public const int BusinessNameMax = 80;
    public const int ContactMax = 140;
    public const int FooterMax = 240;
    public const int QrFrameTextMax = 40;

    /// <summary>4 MB: la portada es una foto a pantalla completa.</summary>
    public const int MaxCoverBytes = 4 * 1_048_576;

    public const string CustomCover = "custom";

    public static readonly IReadOnlyList<int> Radii = [2, 8, 14];
    public static readonly IReadOnlyList<string> Typographies = ["modern", "editorial", "geometric"];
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
        Radius: 8,
        Typography: "modern",
        LoginCover: "resort",
        LoginTitle: "Operación hotelera clara, directa y en tiempo real.",
        LoginSubtitle: "Cada estancia, cada detalle, en un solo lugar.",
        LoginShowSignature: true,
        PortalWelcome: "Ingresa el PIN entregado en recepción para solicitar servicios y chatear con nosotros.",
        PortalNeutralBubbles: false,
        PortalShowDirectory: true,
        TicketBusinessName: "",
        TicketContact: "",
        TicketFooter: "¡Gracias por su estancia!",
        TicketPrintLogo: true,
        TicketWidthMm: 80,
        AutoMonochrome: true,
        QrUseBrandColor: true,
        QrShowLogo: true,
        QrFrameText: "");

    /// <summary>La portada que toca; <c>custom</c> sin imagen subida cae en la de AuraStay.</summary>
    public static string CoverUrl(string key, string? customUrl) =>
        key == CustomCover
            ? customUrl ?? Covers["resort"]
            : Covers.TryGetValue(key, out var url) ? url : Covers["resort"];

    /// <summary>Fuentes del sistema: ninguna se descarga de fuera.</summary>
    public static string HeadingFont(string typography) => typography switch
    {
        "editorial" => "Georgia, 'Times New Roman', serif",
        "geometric" => "'Trebuchet MS', Arial, sans-serif",
        _ => "system-ui, sans-serif"
    };

    public static string BodyFont(string typography) => typography switch
    {
        "geometric" => "'Trebuchet MS', Arial, sans-serif",
        _ => "system-ui, sans-serif"
    };

    /// <summary>
    /// Revisa los ajustes antes de guardarlos y los devuelve recortados.
    /// </summary>
    /// <param name="hasCover">Si la propiedad ya tiene portada propia subida.</param>
    /// <param name="hasMonochrome">Si ya tiene PNG monocromático subido.</param>
    /// <returns>El error en castellano, o <c>null</c> y los ajustes limpios.</returns>
    public static string? Validate(BrandStudioSettings input, bool hasCover, bool hasMonochrome, out BrandStudioSettings clean)
    {
        clean = input with
        {
            LoginTitle = Text(input.LoginTitle),
            LoginSubtitle = Text(input.LoginSubtitle),
            PortalWelcome = Text(input.PortalWelcome),
            TicketBusinessName = Text(input.TicketBusinessName),
            TicketContact = Text(input.TicketContact),
            TicketFooter = Text(input.TicketFooter),
            QrFrameText = Text(input.QrFrameText)
        };

        if (!Radii.Contains(clean.Radius))
            return "El radio de las esquinas tiene que ser 2, 8 o 14 px.";

        if (!Typographies.Contains(clean.Typography))
            return "Elige una de las tres tipografías.";

        if (clean.LoginCover != CustomCover && !Covers.ContainsKey(clean.LoginCover))
            return "Elige una de las portadas o sube una propia.";

        if (clean.LoginCover == CustomCover && !hasCover)
            return "Sube primero la portada propia.";

        if (!TicketWidths.Contains(clean.TicketWidthMm))
            return "El ancho del ticket tiene que ser 58 u 80 mm.";

        if (!clean.AutoMonochrome && !hasMonochrome)
            return "Sube primero la versión monocromática en PNG, o deja la automática.";

        return TooLong(clean.LoginTitle, TitleMax, "El titular del login")
            ?? TooLong(clean.LoginSubtitle, SubtitleMax, "El subtítulo del login")
            ?? TooLong(clean.PortalWelcome, PortalWelcomeMax, "La bienvenida del portal")
            ?? TooLong(clean.TicketBusinessName, BusinessNameMax, "El nombre del ticket")
            ?? TooLong(clean.TicketContact, ContactMax, "El contacto del ticket")
            ?? TooLong(clean.TicketFooter, FooterMax, "El pie del ticket")
            ?? TooLong(clean.QrFrameText, QrFrameTextMax, "El texto del marco del QR")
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
        string[] singleLine = [s.LoginTitle, s.LoginSubtitle, s.TicketBusinessName, s.QrFrameText];
        string[] multiLine = [s.PortalWelcome, s.TicketContact, s.TicketFooter];

        if (singleLine.Any(t => t.Any(char.IsControl)) || multiLine.Any(t => t.Any(c => char.IsControl(c) && c != '\n')))
            return "Hay un carácter que no se puede imprimir. Revisa los textos.";

        return null;
    }
}
