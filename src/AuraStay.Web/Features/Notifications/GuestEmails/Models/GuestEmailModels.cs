using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Notifications.GuestEmails.Models;

/// <summary>Uno de los correos que recibe el huésped, como sale en la lista de la pantalla.</summary>
public sealed record GuestEmailDefinition(string Kind, string Name, string When, string Icon, string Tone, bool OnByDefault);

/// <summary>Los cinco correos al huésped. La clave se guarda en la base.</summary>
public static class GuestEmailKinds
{
    public const string Confirmed = "guest.confirmed";
    public const string Payment = "guest.payment";
    public const string Arrival = "guest.arrival";
    public const string Cancelled = "guest.cancelled";
    public const string Thanks = "guest.thanks";

    /// <summary>La prueba que una persona del equipo se manda a sí misma.</summary>
    public const string Test = "guest.test";

    public static readonly IReadOnlyList<GuestEmailDefinition> All =
    [
        new(Confirmed, "Reserva confirmada", "Al confirmar la reserva", "ri-calendar-check-line", "is-green", true),
        new(Payment, "Pago recibido", "Al registrar un pago", "ri-bank-card-line", "is-blue", true),
        new(Arrival, "Tu llegada", "Antes de la llegada", "ri-home-heart-line", "is-peach", true),
        new(Cancelled, "Reserva cancelada", "Al cancelar la reserva", "ri-calendar-close-line", "is-gray", true),
        new(Thanks, "Gracias por tu visita", "Al día siguiente de la salida", "ri-heart-line", "is-pink", false)
    ];
}

/// <summary>Los datos de la estancia que usa un correo.</summary>
public sealed record GuestEmailStay(
    string Code,
    string GuestName,
    string Unit,
    DateOnly CheckIn,
    DateOnly CheckOut,
    TimeOnly CheckInTime,
    TimeOnly CheckOutTime,
    int Adults,
    int Children,
    string Currency,
    decimal Total,
    decimal Paid)
{
    /// <summary>El cobro que se avisa. Solo en el correo de pago.</summary>
    public decimal Payment { get; init; }

    /// <summary>Cuántos días faltan. Solo en el correo de llegada.</summary>
    public int DaysLeft { get; init; }

    public int Nights => Math.Max(1, CheckOut.DayNumber - CheckIn.DayNumber);
}

/// <summary>Lo que el alojamiento aporta a todos sus correos.</summary>
public sealed record GuestEmailProperty(
    string Name,
    string? LogoUrl,
    string? PhotoUrl,
    string? ScenesUrl,
    string? WhatsAppNumber,
    bool CanReply,
    bool HasWifi,
    string Language);

/// <summary>Lo que el alojamiento decide de un correo: su mensaje y si explica el portal.</summary>
public sealed record GuestEmailChoices(string Message = "", bool ShowSteps = true);

/// <summary>Lo que se edita en la pantalla. No se guarda hasta pulsar «Guardar cambios».</summary>
public sealed class GuestEmailDraft
{
    public const int MessageMax = 300;

    /// <summary>Con cuántos días de antelación puede salir el correo de llegada.</summary>
    public static readonly IReadOnlyList<int> DayOptions = [1, 2, 3, 7];

    public const int DefaultDays = 3;

    public Dictionary<string, bool> Enabled { get; init; } = GuestEmailKinds.All.ToDictionary(k => k.Kind, k => k.OnByDefault);
    public Dictionary<(string Kind, string Language), string> Messages { get; init; } = [];
    public int DaysBefore { get; set; } = DefaultDays;
    public bool ShowSteps { get; set; } = true;

    public string MessageOf(string kind, string language) => Messages.GetValueOrDefault((kind, language), "");

    public void SetMessage(string kind, string language, string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            Messages.Remove((kind, language));
        else
            Messages[(kind, language)] = text;
    }

    public GuestEmailDraft Copy() => new()
    {
        Enabled = new(Enabled),
        Messages = new(Messages),
        DaysBefore = DaysBefore,
        ShowSteps = ShowSteps
    };

    public bool SameAs(GuestEmailDraft other) =>
        DaysBefore == other.DaysBefore && ShowSteps == other.ShowSteps
        && Enabled.Count == other.Enabled.Count && !Enabled.Except(other.Enabled).Any()
        && Messages.Count == other.Messages.Count && !Messages.Except(other.Messages).Any();
}

/// <summary>Todo lo que la pantalla necesita para pintarse.</summary>
public sealed record GuestEmailStudio(
    GuestEmailDraft Saved,
    GuestEmailProperty Property,
    GuestEmailStay Sample,
    string? TesterEmail,
    bool SendsForReal,
    string? TestInboxUrl,
    bool CanEdit);
