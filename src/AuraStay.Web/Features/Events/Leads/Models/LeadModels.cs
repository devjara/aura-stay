using System.Globalization;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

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
    /// <summary>Qué evento es, cuando el tipo es «Otro evento».</summary>
    public string? CustomTypeName { get; init; }

    public string TypeLabel => EventTypeText.Describe(EventType, CustomTypeName);

    public int Nights { get; init; } = 1;
    public decimal VenueFee { get; init; }
    public decimal Lodging { get; init; }
    public decimal Paid { get; init; }
    public int PendingTasks { get; init; }

    public decimal TaxRatePercent { get; init; }

    public decimal Taxes => TaxesOn(VenueFee + Lodging, TaxRatePercent);

    public decimal Total => VenueFee + Lodging + Taxes;

    /// <summary>Los impuestos que se suman a un importe, al centavo.</summary>
    public static decimal TaxesOn(decimal net, decimal percent) => Math.Round(net * percent / 100m, 2, MidpointRounding.AwayFromZero);

    /// <summary>Lo que falta por pagar. Negativo si pagó de más.</summary>
    public decimal Owed => Total - Paid;

    /// <summary>El anticipo que se propone: la mitad del total, sin centavos.</summary>
    public decimal SuggestedDeposit => Math.Min(Math.Ceiling(Total / 2m), Total);

    /// <summary>Horas que se esperan antes de avisar que nadie ha contestado.</summary>
    public const int AnswerHours = 24;

    public bool IsLate(DateTime nowUtc) => Status == InquiryStatus.New && nowUtc - CreatedAtUtc >= TimeSpan.FromHours(AnswerHours);

    public string NightsLabel => Nights switch { 0 => "sin hospedaje", 1 => "1 noche", _ => $"{Nights} noches" };

    public string LongDateLabel
    {
        get
        {
            var text = DesiredDate.ToString("dddd d 'de' MMMM 'de' yyyy", Culture);
            return char.ToUpper(text[0], Culture) + text[1..];
        }
    }

    /// <summary>Lo que hay que saber de la solicitud sin abrirla.</summary>
    public string AlertLabel(DateTime nowUtc)
    {
        if (Status == InquiryStatus.Discarded)
            return Paid > 0m ? $"Descartada con {Money.Format(Paid)} pagados" : "Descartada";

        if (Status == InquiryStatus.Confirmed)
        {
            var money = Owed > 0m ? $"Faltan {Money.Format(Owed)}" : Total > 0m ? "Pagado" : "Sin importe";
            return PendingTasks > 0 ? $"{money} · {PendingTasks} {(PendingTasks == 1 ? "pendiente" : "pendientes")}" : money;
        }

        if (Paid > 0m)
            return "Anticipo recibido";

        if (Status == InquiryStatus.InReview)
            return "Espera el anticipo";

        var hours = Math.Max(0, (int)(nowUtc - CreatedAtUtc).TotalHours);
        var since = hours switch { 0 => "hace un momento", 1 => "hace 1 hora", < 48 => $"hace {hours} horas", _ => $"hace {hours / 24} días" };
        return hours >= AnswerHours ? $"Sin responder desde {since}" : $"Llegó {since}";
    }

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
        PrivateEventType.Quinceanera => "XV años",
        PrivateEventType.Birthday => "Cumpleaños",
        PrivateEventType.Gathering => "Reunión de amigos",
        PrivateEventType.Other => "Otro evento",
        _ => "Corporativo / Grupo"
    };

    /// <summary>El nombre que ve la gente: el escrito a mano si el tipo es «Otro evento».</summary>
    public static string Describe(PrivateEventType type, string? custom) =>
        type == PrivateEventType.Other && !string.IsNullOrWhiteSpace(custom) ? custom : Label(type);

    /// <summary>El color de cada tipo, con los nombres de la hoja de estilos de la pantalla.</summary>
    public static string Tone(PrivateEventType type) => type switch
    {
        PrivateEventType.Wedding => "purple",
        PrivateEventType.Honeymoon or PrivateEventType.Quinceanera => "pink",
        PrivateEventType.Birthday => "orange",
        PrivateEventType.Gathering => "blue",
        PrivateEventType.PrivateDinner => "amber",
        PrivateEventType.Corporate => "teal",
        _ => "gray"
    };

    public static string Icon(PrivateEventType type) => type switch
    {
        PrivateEventType.Wedding => "ti ti-heart",
        PrivateEventType.Honeymoon => "ti ti-plane",
        PrivateEventType.PrivateDinner => "ti ti-glass-full",
        PrivateEventType.Quinceanera => "ti ti-crown",
        PrivateEventType.Birthday => "ti ti-cake",
        PrivateEventType.Gathering => "ti ti-users",
        PrivateEventType.Other => "ti ti-calendar-event",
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
public enum StatusFilter { Current, Open, New, InReview, Confirmed, Discarded, All }

public static class StatusFilterText
{
    public static IReadOnlyList<StatusFilter> All { get; } = [.. Enum.GetValues<StatusFilter>()];

    public static string Label(StatusFilter filter) => filter switch
    {
        StatusFilter.Current => "Vigentes",
        StatusFilter.Open => "Sin confirmar",
        StatusFilter.New => "Nuevas",
        StatusFilter.InReview => "En revisión",
        StatusFilter.Confirmed => "Confirmadas",
        StatusFilter.Discarded => "Descartadas",
        _ => "Todas"
    };

    public static bool Matches(StatusFilter filter, InquiryStatus status) => filter switch
    {
        StatusFilter.Current => status != InquiryStatus.Discarded,
        StatusFilter.Open => status is InquiryStatus.New or InquiryStatus.InReview,
        StatusFilter.New => status == InquiryStatus.New,
        StatusFilter.InReview => status == InquiryStatus.InReview,
        StatusFilter.Confirmed => status == InquiryStatus.Confirmed,
        StatusFilter.Discarded => status == InquiryStatus.Discarded,
        _ => true
    };
}

/// <summary>Quien lleva el evento, como viaja en los avisos a n8n.</summary>
public sealed record EventCoordinator(string Name, string? Email);

/// <summary>Quién puede llevar una solicitud.</summary>
public sealed record Coordinator(Guid Id, string Name);

/// <summary>Lo que la barra de filtros deja elegir.</summary>
public sealed record LeadFilter
{
    /// <summary>El valor del desplegable que significa «sin asignar».</summary>
    public const string Unassigned = "unassigned";

    public string Search { get; init; } = "";

    /// <summary>
    /// Arranca en «Vigentes»: todo menos lo descartado y lo que ya pasó y está pagado.
    /// </summary>
    public StatusFilter Status { get; init; } = StatusFilter.Current;

    public PrivateEventType? Type { get; init; }

    /// <summary><c>null</c> = todos; <see cref="Unassigned"/> = sin asignar.</summary>
    public string? Coordinator { get; init; }

    public LeadHorizon Horizon { get; init; } = LeadHorizon.All;

    public bool HasAny =>
        !string.IsNullOrWhiteSpace(Search)
        || Status != StatusFilter.Current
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

        if (Status == StatusFilter.Current && row.Status == InquiryStatus.Confirmed && row.IsPast(today) && row.Owed <= 0m)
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
            || row.TypeLabel.Contains(needle, StringComparison.OrdinalIgnoreCase)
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
    int Late,
    decimal InPlay,
    int OpenCount,
    int UpcomingConfirmed,
    int UpcomingGuests,
    decimal ConfirmedTotal,
    decimal Owed,
    int OwingCount)
{
    public static LeadKpis Empty { get; } = new(0, 0, 0m, 0, 0, 0, 0m, 0m, 0);

    /// <summary>Hay algo sin atender, así que el indicador avisa en ámbar.</summary>
    public bool NeedsAttention => New > 0;

    public static LeadKpis From(IReadOnlyList<InquiryRow> all, DateOnly today, DateTime nowUtc)
    {
        var open = all.Where(i => i.Status is InquiryStatus.New or InquiryStatus.InReview).ToList();
        var owing = all.Where(i => i.Status == InquiryStatus.Confirmed && i.Owed > 0m).ToList();

        var upcoming = all
            .Where(i => i.Status == InquiryStatus.Confirmed && i.DesiredDate >= today)
            .ToList();

        return new LeadKpis(
            New: all.Count(i => i.Status == InquiryStatus.New),
            Late: all.Count(i => i.IsLate(nowUtc)),
            InPlay: open.Sum(i => i.Total),
            OpenCount: open.Count,
            UpcomingConfirmed: upcoming.Count,
            UpcomingGuests: upcoming.Sum(i => i.EstimatedGuests),
            ConfirmedTotal: upcoming.Sum(i => i.Total),
            Owed: owing.Sum(i => i.Owed),
            OwingCount: owing.Count);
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
    Guid? AssignedToUserId,
    int Nights,
    decimal VenueFee,
    decimal TaxRatePercent = 0m,
    string? CustomTypeName = null);

/// <summary>
/// El evento confirmado que ya tiene apartada una fecha.
/// </summary>
public sealed record WeddingClash(Guid Id, string Title, DateOnly Date)
{
    public string Message =>
        $"El {Date.ToString("d MMM yyyy", InquiryRow.Culture).Replace(".", "")} "
        + $"ya está apartado para «{Title}». Elige otra fecha o no apartes el día.";
}
