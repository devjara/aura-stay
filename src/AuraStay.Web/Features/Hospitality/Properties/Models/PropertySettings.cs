using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Properties.Models;

/// <summary>
/// Los datos maestros de la propiedad, tal y como los edita la pantalla.
/// </summary>
public sealed record PropertySettings
{
    public required Guid Id { get; init; }

    public required string Name { get; init; }

    /// <summary>Identificador en URL. Único en la base.</summary>
    public required string Slug { get; init; }

    /// <summary>Piel pública: una de las cuatro del SPEC.</summary>
    public required string ThemeKey { get; init; }

    /// <summary>El negocio tiene su propia web y el CMS queda apagado.</summary>
    public bool OwnWebsite { get; init; }

    /// <summary>La dirección de esa web, si la dieron.</summary>
    public string? WebsiteUrl { get; init; }

    /// <summary>Si AuraStay activó el sitio web de la propiedad.</summary>
    public bool WebsiteContracted { get; init; }

    /// <summary>Código ISO de 3 letras. La columna es <c>CHAR(3)</c>.</summary>
    public required string Currency { get; init; }

    /// <summary>Código ISO de 2 letras. La columna es <c>CHAR(2)</c>.</summary>
    public required string Language { get; init; }

    /// <summary>Cómo se numeran las reservas nuevas.</summary>
    public BookingCodeFormat BookingCodes { get; init; } = BookingCodeFormat.Default;

    /// <summary>Hora de entrada de la casa. La reserva puede pactar otra.</summary>
    public required TimeOnly CheckInTime { get; init; }

    /// <summary>Hora de salida de la casa. La reserva puede pactar otra.</summary>
    public required TimeOnly CheckOutTime { get; init; }

    /// <summary>Impuesto en por ciento, ej. <c>16.00</c>.</summary>
    public required decimal TaxRatePercent { get; init; }

    public AuraStay.Web.Common.Domain.LodgingTaxMode LodgingTaxMode { get; init; }

    /// <summary>Impuesto de hospedaje en por ciento. 0 si el negocio no lo cobra.</summary>
    public decimal LodgingTaxPercent { get; init; }

    /// <summary>Los alimentos que ya van en la noche, por persona y sin IVA. <c>null</c> si no los incluye.</summary>
    public decimal? MealsPerGuestNight { get; init; }

    /// <summary>La parte que se suma al precio, como factor.</summary>
    public decimal AddedLodgingTaxRate =>
        LodgingTaxMode == AuraStay.Web.Common.Domain.LodgingTaxMode.Added ? LodgingTaxPercent / 100m : 0m;

    /// <summary>Anticipo sugerido en por ciento, ej. <c>30.00</c>.</summary>
    public required decimal DepositPercent { get; init; }

    /// <summary>Desde cuántas noches aplica el descuento por estancia larga.</summary>
    public int LongStayMinNights { get; init; } = 7;

    /// <summary>Descuento por estancia larga en por ciento. 0 = apagado.</summary>
    public decimal LongStayPercent { get; init; } = 8m;

    public bool WhatsAppEnabled { get; init; }

    /// <summary>Número en formato internacional sin signos, ej. <c>5215512345678</c>.</summary>
    public string? WhatsAppNumber { get; init; }

    public bool IsActive { get; init; } = true;

    /// <summary>El impuesto como factor: <c>16.00</c> → <c>0.16</c>.</summary>
    public decimal TaxRate => TaxRatePercent / 100m;

    /// <summary>El anticipo como factor: <c>30.00</c> → <c>0.30</c>.</summary>
    public decimal DepositRate => DepositPercent / 100m;

    /// <summary>«15:00», como se lee en el detalle de una reserva.</summary>
    public string CheckInLabel => CheckInTime.ToString("HH:mm");

    public string CheckOutLabel => CheckOutTime.ToString("HH:mm");

    /// <summary>
    /// Queda hueco entre que uno sale y entra el siguiente.
    /// </summary>
    public bool HasTurnoverWindow => CheckOutTime < CheckInTime;

    /// <summary>
    /// Minutos entre la salida y la entrada. Negativo si se solapan.
    /// </summary>
    public int TurnoverMinutes =>
        (int)(CheckInTime.ToTimeSpan() - CheckOutTime.ToTimeSpan()).TotalMinutes;

    /// <summary>El número listo para un enlace <c>wa.me</c>, o <c>null</c>.</summary>
    public string? WhatsAppLink =>
        WhatsAppEnabled && WhatsAppNumber is { Length: >= 8 } number
            ? $"https://wa.me/{number}"
            : null;

    /// <summary>El anticipo que correspondería a un total dado.</summary>
    public decimal DepositFor(decimal total) => Math.Round(total * DepositRate, 2);
}

/// <summary>
/// Qué ajustes de la propiedad consume hoy la aplicación de verdad.
/// </summary>
public static class AppliedFields
{
    /// <summary>Lo consume el panel hoy y un cambio se nota.</summary>
    public const string Live = "live";

    /// <summary>Se guarda, pero todavía no lo lee nadie.</summary>
    public const string Stored = "stored";

    /// <summary>Se guarda y se usa a medias, con una salvedad que hay que decir.</summary>
    public const string Partial = "partial";

    /// <summary>El impuesto de cada cotización y de cada reserva nueva.</summary>
    public const string TaxState = Live;

    /// <summary>El anticipo sugerido del alta de reservas.</summary>
    public const string DepositState = Live;

    /// <summary>
    /// El descuento por estancia larga del alta de reservas. El servidor lo
    /// vuelve a comprobar al guardar.
    /// </summary>
    public const string LongStayState = Live;

    /// <summary>El horario de la casa, que resuelve las reservas sin hora pactada.</summary>
    public const string TimesState = Live;

    /// <summary>El botón de WhatsApp del panel de detalle.</summary>
    public const string WhatsAppState = Live;

    /// <summary>
    /// Viaja en el modelo de la reserva, pero <b>no</b> cambia el formato.
    /// </summary>
    public const string CurrencyState = Partial;

    /// <summary>El idioma de los correos al huésped. El panel sigue solo en español.</summary>
    public const string LanguageState = Partial;

    /// <summary>Las cuatro pieles públicas todavía no existen.</summary>
    public const string ThemeState = Stored;

    /// <summary>El nombre y el slug los consumirán las pieles públicas.</summary>
    public const string IdentityState = Stored;

    public static string Label(string state) => state switch
    {
        Live => "En uso",
        Partial => "Parcial",
        _ => "Se guarda, aún sin efecto"
    };

    public static string BadgeClass(string state) => state switch
    {
        Live => "bg-success-transparent",
        Partial => "bg-warning-transparent",
        _ => "bg-light text-muted"
    };
}

/// <summary>Las cuatro pieles públicas del SPEC.</summary>
public static class PropertyThemes
{
    public static readonly IReadOnlyList<(string Key, string Label)> All =
    [
        ("aura-cabanas", "Aura Cabañas"),
        ("auralps-beach", "AurAlps Beach"),
        ("aurea", "Aurea"),
        ("coastal-almanac", "Coastal Almanac")
    ];

    public static string LabelFor(string? key) =>
        All.FirstOrDefault(t => t.Key == key).Label ?? key ?? "—";

    public static bool IsKnown(string? key) => All.Any(t => t.Key == key);
}

/// <summary>Monedas que el negocio usa hoy.</summary>
public static class PropertyCurrencies
{
    public static readonly IReadOnlyList<(string Code, string Label)> All =
    [
        ("MXN", "Peso mexicano (MXN)"),
        ("USD", "Dólar estadounidense (USD)"),
        ("EUR", "Euro (EUR)")
    ];

    public static bool IsKnown(string? code) => All.Any(c => c.Code == code);
}

/// <summary>Los idiomas en que AuraStay escribe al huésped.</summary>
public static class PropertyLanguages
{
    public static readonly IReadOnlyList<(string Code, string Label)> All =
    [
        ("es", "Español"),
        ("en", "Inglés"),
        ("fr", "Francés"),
        ("de", "Alemán")
    ];

    public static string LabelFor(string? code) => All.FirstOrDefault(l => l.Code == code).Label ?? All[0].Label;

    public static bool IsKnown(string? code) => All.Any(l => l.Code == code);
}
