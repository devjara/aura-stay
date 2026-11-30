using System.Globalization;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;

namespace AuraStay.Web.Features.Events.Leads.Models;

/// <summary>Una solicitud, tal y como la pintan la tabla y el tablero.</summary>
public sealed record InquiryRow(
    Guid Id,
    string Title,
    PrivateEventType EventType,
    DateOnly DesiredDate,
    int EstimatedGuests,
    string ClientName,
    string ClientEmail,
    string? ClientPhone,
    string? Notes,
    bool BlocksWeddingDate,
    InquiryStatus Status,
    Guid? AssignedToUserId,
    string? AssignedToName,
    DateTime CreatedAtUtc)
{
    public static CultureInfo Culture { get; } = new("es-MX");

    /// <summary>A partir de aquí la reserva deja de ser una reserva normal.</summary>
    public const int GroupThreshold = 20;

    public bool IsGroup => EstimatedGuests > GroupThreshold;

    public bool IsAssigned => AssignedToUserId is not null;

    public string CoordinatorLabel => AssignedToName ?? "Sin asignar";

    /// <summary>
    /// Iniciales del <b>coordinador</b> asignado: «VS» para «Valeria Sosa».
    /// </summary>
    /// <remarks>
    /// Se llamaba <c>Initials</c> a secas, y el nombre era una trampa: en una
    /// fila cuyo protagonista es el cliente, «las iniciales» se leen como las
    /// suyas. Al montar el avatar del contacto en el modal de detalle se usó
    /// esta, y el avatar de «Fernanda Caballero» salió con una «R», la de
    /// Recepción. Compilaba, y las pruebas seguían en verde porque probaban
    /// justo lo que esta propiedad hace.
    ///
    /// El arreglo no fue cambiar la llamada sino el nombre, para que la
    /// confusión no se pueda repetir: ahora cada una dice de quién es, y
    /// <see cref="ClientInitials"/> existe para el otro caso.
    /// </remarks>
    public string CoordinatorInitials => InitialsOf(AssignedToName);

    /// <summary>Iniciales del <b>cliente</b> que mandó la solicitud.</summary>
    public string ClientInitials => InitialsOf(ClientName);

    /// <summary>
    /// Los dígitos que pide <c>wa.me</c>, o cadena vacía si no se le puede
    /// escribir por WhatsApp con garantías.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Un número que ya trae «+» se respeta tal cual, sin pasarlo por el
    /// sanitizador.</b> Aquí no sirve llamar a
    /// <c>InputSanitizer.PhoneForWhatsApp</c> a secas, como hacen Reservaciones
    /// y Propiedad, por una diferencia del modelo:
    /// <c>events.PrivateEventInquiries</c> guarda el teléfono como texto y
    /// <b>no tiene columna de país</b>, mientras que una reserva sí la lleva.
    /// Sin país, el sanitizador asume el de por defecto —México—, recorta a
    /// diez dígitos y pega un «52» delante.
    /// </para>
    /// <para>
    /// Esto se vio en el navegador y no en una prueba: el «+39 348 221 7745»
    /// de una clienta italiana salía como <c>wa.me/523934822177</c>, que es un
    /// número mexicano verosímil y equivocado. <b>Es peor que un enlace
    /// roto</b>: uno roto no lleva a nadie, y este puede llevar a otra persona.
    /// </para>
    /// <para>
    /// La regla no adivina: con «+» delante el número ya es internacional y
    /// sus dígitos son los buenos; sin «+», es nacional y ahí sí decide el
    /// sanitizador. El tope de 15 es el de E.164 y el mínimo de 8 evita que un
    /// número a medio teclear produzca un enlace.
    /// </para>
    /// <para>
    /// Vive en el modelo y no en el modal <b>porque el fallo entró por estar
    /// escrito en un <c>.razor</c></b>, donde no lo alcanzaba ninguna prueba.
    /// </para>
    /// </remarks>
    public string WhatsAppDigits => WhatsAppDigitsOf(ClientPhone);

    /// <summary>
    /// Normaliza el teléfono del titular para los enlaces de WhatsApp.
    /// </summary>
    /// <remarks>
    /// Comparte la regla entre la ficha y el envío de invitaciones, respetando
    /// los números internacionales que ya incluyen el prefijo.
    /// </remarks>
    public static string WhatsAppDigitsOf(string? phone)
    {
        if (phone is not { Length: > 0 })
            return string.Empty;

        if (phone.TrimStart().StartsWith('+'))
        {
            var digits = InputSanitizer.Digits(phone);
            return digits.Length is >= 8 and <= 15 ? digits : string.Empty;
        }

        return InputSanitizer.PhoneForWhatsApp(phone);
    }

    /// <summary>Se le puede escribir por WhatsApp sin inventarle el número.</summary>
    public bool HasReachablePhone => WhatsAppDigits.Length > 0;

    /// <summary>«VS» para «Valeria Sosa»; una sola letra si no hay apellido.</summary>
    private static string InitialsOf(string? fullName)
    {
        var parts = (fullName ?? "")
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        return parts.Length switch
        {
            0 => "—",
            1 => parts[0][..1].ToUpper(Culture),
            _ => $"{parts[0][0]}{parts[^1][0]}".ToUpper(Culture)
        };
    }

    /// <summary>«14 nov 2026».</summary>
    public string DateLabel => DesiredDate.ToString("d MMM yyyy", Culture).Replace(".", "");

    public string GuestsLabel => $"{EstimatedGuests} personas";

    /// <summary>«Recibida el 24 nov», para el encabezado del detalle.</summary>
    public string ReceivedLabel =>
        $"Recibida el {CreatedAtUtc.ToLocalTime().ToString("d MMM yyyy", Culture).Replace(".", "")}";

    /// <summary>
    /// Cuánto falta para la fecha deseada.
    /// </summary>
    /// <remarks>
    /// Recibe el día en vez de leer el reloj, para que la tabla, el tablero y
    /// la tira de indicadores no puedan caer a distinto lado de la medianoche
    /// dentro de un mismo render.
    /// </remarks>
    public string CountdownLabel(DateOnly today)
    {
        var days = DesiredDate.DayNumber - today.DayNumber;

        return days switch
        {
            < 0 => "Pasada",
            0 => "Es hoy",
            1 => "Mañana",
            _ => $"En {days} días"
        };
    }

    public bool IsPast(DateOnly today) => DesiredDate < today;
}

public static class EventTypeText
{
    public static IReadOnlyList<PrivateEventType> All { get; } = [.. Enum.GetValues<PrivateEventType>()];

    public static string Label(PrivateEventType type) => type switch
    {
        PrivateEventType.Wedding => "Boda",
        PrivateEventType.Honeymoon => "Luna de miel",
        PrivateEventType.PrivateDinner => "Cena privada",
        _ => "Corporativo / Grupo"
    };

    /// <summary>
    /// El color de cada tipo.
    /// </summary>
    /// <remarks>
    /// Las clases salen de la paleta del tema. «Rosa/dorado» para boda no
    /// existe como variante de Bootstrap aquí, así que la boda va en el
    /// cálido que sí hay (<c>warning</c>) en vez de inventar una clase suelta
    /// que luego nadie encuentre al cambiar el tema.
    /// </remarks>
    public static string BadgeClass(PrivateEventType type) => type switch
    {
        PrivateEventType.Wedding => "bg-warning-transparent",
        PrivateEventType.Honeymoon => "bg-purple-transparent",
        PrivateEventType.PrivateDinner => "bg-info-transparent",
        _ => "bg-primary-transparent"
    };

    public static string Icon(PrivateEventType type) => type switch
    {
        PrivateEventType.Wedding => "ti ti-heart",
        PrivateEventType.Honeymoon => "ti ti-plane",
        PrivateEventType.PrivateDinner => "ti ti-glass-full",
        _ => "ti ti-briefcase"
    };
}

public static class StatusText
{
    public static IReadOnlyList<InquiryStatus> All { get; } = [.. Enum.GetValues<InquiryStatus>()];

    /// <summary>El orden del tablero, de izquierda a derecha.</summary>
    public static IReadOnlyList<InquiryStatus> Pipeline { get; } =
    [
        InquiryStatus.New,
        InquiryStatus.InReview,
        InquiryStatus.Confirmed,
        InquiryStatus.Discarded
    ];

    public static string Label(InquiryStatus status) => status switch
    {
        InquiryStatus.New => "Nueva",
        InquiryStatus.InReview => "En revisión",
        InquiryStatus.Confirmed => "Confirmada",
        _ => "Descartada"
    };

    /// <summary>El plural de la cabecera del tablero.</summary>
    public static string Plural(InquiryStatus status) => status switch
    {
        InquiryStatus.New => "Nuevas",
        InquiryStatus.InReview => "En revisión",
        InquiryStatus.Confirmed => "Confirmadas",
        _ => "Descartadas"
    };

    public static string BadgeClass(InquiryStatus status) => status switch
    {
        InquiryStatus.New => "bg-warning-transparent",
        InquiryStatus.InReview => "bg-info-transparent",
        InquiryStatus.Confirmed => "bg-success-transparent",
        _ => "bg-light text-muted"
    };

    public static string Icon(InquiryStatus status) => status switch
    {
        InquiryStatus.New => "ti ti-sparkles",
        InquiryStatus.InReview => "ti ti-search",
        InquiryStatus.Confirmed => "ti ti-circle-check",
        _ => "ti ti-circle-x"
    };
}

/// <summary>Los tramos del desplegable de fecha deseada.</summary>
public enum LeadHorizon { Next30Days, Next90Days, ThisYear, All }

public static class HorizonText
{
    public static IReadOnlyList<LeadHorizon> All { get; } = [.. Enum.GetValues<LeadHorizon>()];

    public static string Label(LeadHorizon horizon) => horizon switch
    {
        LeadHorizon.Next30Days => "Próximos 30 días",
        LeadHorizon.Next90Days => "Próximos 90 días",
        LeadHorizon.ThisYear => "Este año",
        _ => "Todas"
    };
}

/// <summary>
/// Qué estados enseña el filtro.
/// </summary>
/// <remarks>
/// «Abiertas» no es un estado de la base: es Nuevas más En revisión, que es
/// lo que un coordinador mira al empezar el día. Por eso va aquí y no en
/// <see cref="InquiryStatus"/>.
/// </remarks>
public enum StatusFilter { Open, New, InReview, Confirmed, Discarded, All }

public static class StatusFilterText
{
    public static IReadOnlyList<StatusFilter> All { get; } = [.. Enum.GetValues<StatusFilter>()];

    public static string Label(StatusFilter filter) => filter switch
    {
        StatusFilter.Open => "Abiertas (Nuevas y En revisión)",
        StatusFilter.New => "Nuevas",
        StatusFilter.InReview => "En revisión",
        StatusFilter.Confirmed => "Confirmadas",
        StatusFilter.Discarded => "Descartadas",
        _ => "Todas"
    };

    public static bool Matches(StatusFilter filter, InquiryStatus status) => filter switch
    {
        StatusFilter.Open => status is InquiryStatus.New or InquiryStatus.InReview,
        StatusFilter.New => status == InquiryStatus.New,
        StatusFilter.InReview => status == InquiryStatus.InReview,
        StatusFilter.Confirmed => status == InquiryStatus.Confirmed,
        StatusFilter.Discarded => status == InquiryStatus.Discarded,
        _ => true
    };
}

/// <summary>Quién puede llevar una solicitud.</summary>
public sealed record Coordinator(Guid Id, string Name);

/// <summary>Lo que la barra de filtros deja elegir.</summary>
public sealed record LeadFilter
{
    /// <summary>El valor del desplegable que significa «sin asignar».</summary>
    public const string Unassigned = "unassigned";

    public string Search { get; init; } = "";

    /// <summary>
    /// Arranca en «Abiertas».
    /// </summary>
    /// <remarks>
    /// Una bandeja de leads que abre enseñando también las descartadas hace
    /// que lo urgente —lo que lleva horas sin respuesta— comparta sitio con
    /// lo que ya se cerró hace meses.
    /// </remarks>
    public StatusFilter Status { get; init; } = StatusFilter.Open;

    public PrivateEventType? Type { get; init; }

    /// <summary><c>null</c> = todos; <see cref="Unassigned"/> = sin asignar.</summary>
    public string? Coordinator { get; init; }

    public LeadHorizon Horizon { get; init; } = LeadHorizon.All;

    public bool HasAny =>
        !string.IsNullOrWhiteSpace(Search)
        || Status != StatusFilter.Open
        || Type is not null
        || Coordinator is not null
        || Horizon != LeadHorizon.All;

    /// <summary>
    /// Si la solicitud pasa el filtro.
    /// </summary>
    /// <remarks>
    /// En memoria y no en SQL: una bandeja de leads son decenas de filas, y
    /// el tablero necesita de todas formas el conjunto completo para contar
    /// cada columna. Traducir esto a SQL obligaría además a escribir dos
    /// veces qué es «abiertas».
    /// </remarks>
    public bool Matches(InquiryRow row, DateOnly today)
    {
        if (!StatusFilterText.Matches(Status, row.Status))
            return false;

        if (Type is { } type && row.EventType != type)
            return false;

        if (Coordinator is { } who)
        {
            if (who == Unassigned)
            {
                if (row.IsAssigned)
                    return false;
            }
            else if (row.AssignedToUserId?.ToString() != who)
            {
                return false;
            }
        }

        if (!InHorizon(row.DesiredDate, today))
            return false;

        if (string.IsNullOrWhiteSpace(Search))
            return true;

        var needle = Search.Trim();

        return row.Title.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || row.ClientName.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || row.ClientEmail.Contains(needle, StringComparison.OrdinalIgnoreCase)
            || (row.ClientPhone?.Contains(needle, StringComparison.OrdinalIgnoreCase) ?? false);
    }

    /// <summary>
    /// El tramo de fecha deseada.
    /// </summary>
    /// <remarks>
    /// Los tramos futuros no enseñan lo que ya pasó: «Próximos 30 días»
    /// significa de hoy en adelante, no treinta días a cada lado. «Este año»
    /// sí es el año natural entero, porque sirve para repasar lo que se hizo.
    /// </remarks>
    private bool InHorizon(DateOnly date, DateOnly today) => Horizon switch
    {
        LeadHorizon.Next30Days => date >= today && date <= today.AddDays(30),
        LeadHorizon.Next90Days => date >= today && date <= today.AddDays(90),
        LeadHorizon.ThisYear => date.Year == today.Year,
        _ => true
    };
}

/// <summary>Los cuatro indicadores de la tira.</summary>
public sealed record LeadKpis(
    int New,
    int InReview,
    int UpcomingConfirmed,
    int UpcomingGuests,
    int WeddingDatesBlocked)
{
    public static LeadKpis Empty { get; } = new(0, 0, 0, 0, 0);

    /// <summary>Hay algo sin atender, así que el indicador avisa en ámbar.</summary>
    public bool NeedsAttention => New > 0;

    public static LeadKpis From(IReadOnlyList<InquiryRow> all, DateOnly today)
    {
        var upcoming = all
            .Where(i => i.Status == InquiryStatus.Confirmed && i.DesiredDate >= today)
            .ToList();

        // Cuenta días, no solicitudes: el índice único de la base reserva la
        // fecha, y dos bodas el mismo día no pueden existir.
        var blocked = all
            .Where(i => i.BlocksWeddingDate && i.Status == InquiryStatus.Confirmed)
            .Select(i => i.DesiredDate)
            .Distinct()
            .Count();

        return new LeadKpis(
            New: all.Count(i => i.Status == InquiryStatus.New),
            InReview: all.Count(i => i.Status == InquiryStatus.InReview),
            UpcomingConfirmed: upcoming.Count,
            UpcomingGuests: upcoming.Sum(i => i.EstimatedGuests),
            WeddingDatesBlocked: blocked);
    }
}

/// <summary>Lo que el modal de alta y edición manda al guardar.</summary>
public sealed record InquiryDraft(
    Guid? Id,
    string Title,
    PrivateEventType EventType,
    DateOnly DesiredDate,
    int EstimatedGuests,
    string ClientName,
    string ClientEmail,
    string? ClientPhone,
    string? Notes,
    bool BlocksWeddingDate,
    InquiryStatus Status,
    Guid? AssignedToUserId);

/// <summary>
/// La boda que ya tiene tomada una fecha.
/// </summary>
/// <remarks>
/// Lleva el título para poder decir cuál es: «ya hay una boda» obliga a
/// buscarla a mano; «ya está la Boda Sofía &amp; Marc» se resuelve solo.
/// </remarks>
public sealed record WeddingClash(Guid Id, string Title, DateOnly Date)
{
    public string Message =>
        $"Ya existe una boda confirmada para el {Date.ToString("d MMM yyyy", InquiryRow.Culture).Replace(".", "")} "
        + $"({Title}). Solo se permite una boda confirmada por día.";
}
