using System.Globalization;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Ui.Paging;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Notifications.GuestEmails.Models;

namespace AuraStay.Web.Features.Notifications.History.Models;

/// <summary>Qué pasó con un correo, dicho para quien no conoce al proveedor.</summary>
public enum EmailOutcome
{
    Waiting,
    Sent,
    Delivered,
    Problem,

    /// <summary>Se preparó mientras el envío estaba sin activar: nunca salió.</summary>
    NotSent,

    /// <summary>Quedó en el buzón de pruebas: se puede leer, pero no le llegó a nadie.</summary>
    TestInbox
}

/// <summary>A quién van los correos que se buscan.</summary>
public enum EmailAudience
{
    Everyone,
    Guests,
    Staff
}

/// <summary>Lo que se busca en el historial.</summary>
public sealed record EmailHistoryFilter
{
    public static readonly IReadOnlyList<int> DayOptions = [7, 30, 90, 0];

    public string Search { get; init; } = "";
    public EmailAudience Audience { get; init; }
    public EmailOutcome? Outcome { get; init; }

    /// <summary>Cuántos días hacia atrás. Cero es todo.</summary>
    public int Days { get; init; } = 30;

    public bool IsDefault => this == new EmailHistoryFilter();
}

/// <summary>Un correo del historial. No lleva el cuerpo, que puede traer enlaces de acceso.</summary>
public sealed record EmailHistoryRow(
    Guid Id,
    string Kind,
    string ToAddress,
    string? ToName,
    string Subject,
    EmailOutcome Outcome,
    string Status,
    string? Detail,
    DateTime CreatedAt,
    string? BookingCode)
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-MX");

    public string Day => CreatedAt.ToString("d MMM yyyy", Culture);
    public string Hour => CreatedAt.ToString("HH:mm", Culture);
    public string KindLabel => EmailHistoryLabels.Kind(Kind);
}

/// <summary>Una página del historial y cuántos correos hay de cada resultado.</summary>
public sealed record EmailHistoryPage(PageSlice<EmailHistoryRow> Slice, IReadOnlyDictionary<EmailOutcome, int> Counts)
{
    public int Total => Counts.Values.Sum();
}

/// <summary>Los textos del historial.</summary>
public static class EmailHistoryLabels
{
    public static readonly IReadOnlyList<(EmailOutcome Outcome, string Label)> Outcomes =
    [
        (EmailOutcome.Delivered, "Entregados"),
        (EmailOutcome.Sent, "Enviados"),
        (EmailOutcome.Waiting, "En cola"),
        (EmailOutcome.Problem, "Con problema"),
        (EmailOutcome.TestInbox, "Buzón de pruebas"),
        (EmailOutcome.NotSent, "Sin enviar")
    ];

    public static string Kind(string kind) => kind switch
    {
        GuestEmailKinds.Test => "Prueba",
        EmailTemplates.StaffInvitationKind => "Invitación al equipo",
        EmailTemplates.PasswordResetKind => "Cambio de contraseña",
        EmailTemplates.InvoiceDataKind => "Datos para factura",
        EmailTemplates.InvoicePdfKind => "PDF personalizado",
        StaffAlertMailer.Kind => "Aviso al equipo",
        _ => GuestEmailKinds.All.FirstOrDefault(k => k.Kind == kind)?.Name ?? "Correo"
    };

    public static string Css(EmailOutcome outcome) => outcome switch
    {
        EmailOutcome.Delivered => "is-green",
        EmailOutcome.Sent => "is-blue",
        EmailOutcome.Waiting => "is-peach",
        EmailOutcome.Problem => "is-pink",
        EmailOutcome.TestInbox => "is-lilac",
        _ => "is-gray"
    };

    /// <summary>El estado y su explicación. El mensaje del proveedor no se enseña: viene en inglés y habla de su sistema.</summary>
    public static (EmailOutcome Outcome, string Status, string? Detail) Describe(EmailStatus status, bool simulated, bool trapped, int attempts, string? reason) => status switch
    {
        EmailStatus.Sent when simulated => (EmailOutcome.NotSent, "Sin enviar", "El envío de correos no estaba activado."),
        EmailStatus.Sent when trapped => (EmailOutcome.TestInbox, "Buzón de pruebas", "No le llegó a nadie: es una prueba."),
        EmailStatus.Delivered => (EmailOutcome.Delivered, "Entregado", null),
        EmailStatus.Sent => (EmailOutcome.Sent, "Enviado", reason),
        EmailStatus.Queued => (EmailOutcome.Waiting, "En cola", attempts > 0 ? "No salió a la primera; se vuelve a intentar solo." : null),
        EmailStatus.Bounced => (EmailOutcome.Problem, "Rebotado", reason ?? "La dirección no aceptó el correo."),
        EmailStatus.Complained => (EmailOutcome.Problem, "Marcado como spam", "Ya no se le escribe a esta dirección."),
        EmailStatus.Suppressed => (EmailOutcome.Problem, "No se envió", "La dirección rebotó antes o marcó un correo como spam."),
        _ => (EmailOutcome.Problem, "Falló", attempts > 1 ? $"No se pudo entregar tras {attempts} intentos." : "El servicio de correo no lo aceptó.")
    };
}
