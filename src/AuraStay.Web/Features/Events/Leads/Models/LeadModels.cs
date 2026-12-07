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
    public string CoordinatorInitials => InitialsOf(AssignedToName);

    /// <summary>Iniciales del <b>cliente</b> que mandó la solicitud.</summary>
    public string ClientInitials => InitialsOf(ClientName);

    /// <summary>
    /// Los dígitos que pide <c>wa.me</c>, o cadena vacía si no se le puede
    /// escribir por WhatsApp con garantías.
    /// </summary>
    public string WhatsAppDigits => WhatsAppDigitsOf(ClientPhone);

    /// <summary>
    /// Normaliza el teléfono del titular para los enlaces de WhatsApp.
    /// </summary>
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
public sealed record WeddingClash(Guid Id, string Title, DateOnly Date)
{
    public string Message =>
        $"Ya existe una boda confirmada para el {Date.ToString("d MMM yyyy", InquiryRow.Culture).Replace(".", "")} "
        + $"({Title}). Solo se permite una boda confirmada por día.";
}
