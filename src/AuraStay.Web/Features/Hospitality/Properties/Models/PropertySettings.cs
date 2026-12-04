namespace AuraStay.Web.Features.Hospitality.Properties.Models;

/// <summary>
/// Los datos maestros de la propiedad, tal y como los edita la pantalla.
/// </summary>
/// <remarks>
/// <para>
/// Una sola fila de <c>core.Properties</c>: la de la sesión. No hay lista ni
/// alta ni borrado, porque dar de alta una propiedad no es configurarla —es
/// montar un hotel nuevo, con su semilla, sus usuarios y su piel pública— y
/// mezclarlo aquí convertiría la pantalla de ajustes en el sitio desde el que
/// se puede borrar el negocio.
/// </para>
/// <para>
/// <b>No todos estos campos hacen algo todavía</b>, y la pantalla lo dice en
/// voz alta en vez de fingir. Un ajuste que se guarda y no cambia nada es peor
/// que un ajuste que no existe: el día que alguien suba el impuesto y no pase
/// nada, dejará de confiar en los que sí funcionan. Qué está conectado y qué
/// no lo contesta <see cref="AppliedFields"/>.
/// </para>
/// </remarks>
public sealed record PropertySettings
{
    public required Guid Id { get; init; }

    // ───────────────────────── Identidad ─────────────────────────

    public required string Name { get; init; }

    /// <summary>Identificador en URL. Único en la base.</summary>
    public required string Slug { get; init; }

    /// <summary>Piel pública: una de las cuatro del SPEC.</summary>
    public required string ThemeKey { get; init; }

    /// <summary>Código ISO de 3 letras. La columna es <c>CHAR(3)</c>.</summary>
    public required string Currency { get; init; }

    /// <summary>Código ISO de 2 letras. La columna es <c>CHAR(2)</c>.</summary>
    public required string Language { get; init; }

    // ───────────────────────── Operación ─────────────────────────

    /// <summary>Hora de entrada de la casa. La reserva puede pactar otra.</summary>
    public required TimeOnly CheckInTime { get; init; }

    /// <summary>Hora de salida de la casa. La reserva puede pactar otra.</summary>
    public required TimeOnly CheckOutTime { get; init; }

    /// <summary>Impuesto en por ciento, ej. <c>16.00</c>.</summary>
    public required decimal TaxRatePercent { get; init; }

    /// <summary>Anticipo sugerido en por ciento, ej. <c>30.00</c>.</summary>
    public required decimal DepositPercent { get; init; }

    /// <summary>Desde cuántas noches aplica el descuento por estancia larga.</summary>
    public int LongStayMinNights { get; init; } = 7;

    /// <summary>Descuento por estancia larga en por ciento. 0 = apagado.</summary>
    public decimal LongStayPercent { get; init; } = 8m;

    // ───────────────────────── Contacto ─────────────────────────

    public bool WhatsAppEnabled { get; init; }

    /// <summary>Número en formato internacional sin signos, ej. <c>5215512345678</c>.</summary>
    public string? WhatsAppNumber { get; init; }

    public bool IsActive { get; init; } = true;

    // ───────────────────────── Derivados ─────────────────────────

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
    /// <remarks>
    /// Con el horario normal —salida 12:00, entrada 15:00— hay tres horas para
    /// limpiar. Si la entrada se adelanta por delante de la salida, quien
    /// llega se cruza con quien se va: el inventario sigue cuadrando, porque
    /// las medias celdas del tape chart cuentan noches y no horas, pero
    /// recepción se queda sin ventana. La pantalla lo avisa y <b>no</b> lo
    /// impide: es una decisión del hotel, no un dato inválido.
    /// </remarks>
    public bool HasTurnoverWindow => CheckOutTime < CheckInTime;

    /// <summary>
    /// Minutos entre la salida y la entrada. Negativo si se solapan.
    /// </summary>
    public int TurnoverMinutes =>
        (int)(CheckInTime.ToTimeSpan() - CheckOutTime.ToTimeSpan()).TotalMinutes;

    /// <summary>El número listo para un enlace <c>wa.me</c>, o <c>null</c>.</summary>
    /// <remarks>
    /// Se exige que tenga dígitos suficientes para ser un número internacional.
    /// Un switch encendido con el campo a medio teclear produciría un enlace
    /// roto en las cuatro pieles públicas, que es donde nadie lo vería fallar.
    /// </remarks>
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
/// <remarks>
/// <para>
/// Esto no es documentación: lo lee la pantalla para marcar cada bloque. El
/// motivo es el de siempre en este proyecto —un control que no cambia nada
/// parece un fallo—, y aquí la trampa es peor que un botón muerto, porque el
/// valor <b>sí</b> se guarda. Quien suba el impuesto y vea que las reservas
/// cambian supondrá, con razón, que cambiar el idioma también hace algo.
/// </para>
/// <para>
/// La lista se mantiene a mano y <b>hay un test que la ata al código</b>: si
/// alguien conecta la moneda y no actualiza esto, la pantalla seguirá diciendo
/// que no está conectada.
/// </para>
/// </remarks>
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
    /// <remarks>
    /// <c>Money.Culture</c> sigue fijado a <c>es-MX</c>, así que poner EUR
    /// guarda el código y deja los importes pintados como pesos. Es el
    /// pendiente de multi-moneda del CMS.
    /// </remarks>
    public const string CurrencyState = Partial;

    /// <summary>No hay localización: el selector ES|EN del login está apagado.</summary>
    public const string LanguageState = Stored;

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
/// <remarks>
/// Un <c>select</c> cerrado y no texto libre: el <c>ThemeKey</c> elige qué
/// sitio se sirve, y una errata ahí no da un error —da una propiedad que no
/// resuelve a ninguna piel—. La columna admite 50 caracteres, pero los valores
/// válidos son estos cuatro.
/// </remarks>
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

/// <summary>Idiomas de las pieles públicas.</summary>
public static class PropertyLanguages
{
    public static readonly IReadOnlyList<(string Code, string Label)> All =
    [
        ("es", "Español"),
        ("en", "Inglés")
    ];

    public static bool IsKnown(string? code) => All.Any(l => l.Code == code);
}
