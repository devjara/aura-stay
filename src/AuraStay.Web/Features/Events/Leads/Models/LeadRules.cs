using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Validation;

namespace AuraStay.Web.Features.Events.Leads.Models;

/// <summary>Lo que una solicitud necesita para guardarse. Lo usan la ventana y el servicio, para que digan lo mismo.</summary>
public static class LeadRules
{
    public const int CustomTypeMax = 60;
    public const string PastDateMessage = "Esa fecha ya pasó. Elige hoy o un día más adelante.";

    private static readonly EmailAttribute Emails = new();

    public static string? TitleProblem(string? title) =>
        string.IsNullOrWhiteSpace(title) ? "Escribe un título para el evento."
        : title.Trim().Length > 180 ? "El título no puede pasar de 180 caracteres."
        : null;

    /// <summary>«Otro evento» exige decir cuál; los demás tipos no lo piden.</summary>
    public static string? CustomTypeProblem(PrivateEventType type, string? name)
    {
        if (type != PrivateEventType.Other)
            return null;

        var clean = name?.Trim() ?? "";
        return clean.Length < 3 ? "Escribe qué evento es."
            : clean.Length > CustomTypeMax ? $"El tipo de evento no puede pasar de {CustomTypeMax} caracteres."
            : null;
    }

    public static string? ClientProblem(string? name) =>
        string.IsNullOrWhiteSpace(name) ? "Escribe el nombre del cliente."
        : name.Trim().Length > 150 ? "El nombre no puede pasar de 150 caracteres."
        : null;

    public static string? EmailProblem(string? email) =>
        string.IsNullOrWhiteSpace(email) ? "Escribe el correo del cliente."
        : email.Trim().Length > 150 || !Emails.IsValid(email.Trim().ToLowerInvariant()) ? "Escribe un correo válido, por ejemplo nombre@dominio.com."
        : null;

    /// <summary>El teléfono es opcional; si se escribe, tiene que estar completo.</summary>
    public static string? PhoneProblem(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return null;

        return phone.Trim().Length <= 40 && InputSanitizer.Digits(phone).Length is >= 8 and <= 15 ? null : "El teléfono lleva de 8 a 15 dígitos.";
    }

    /// <summary>Lo primero que falta o está mal; <c>null</c> si se puede guardar.</summary>
    public static string? Problem(InquiryDraft draft) =>
        TitleProblem(draft.Title)
        ?? CustomTypeProblem(draft.EventType, draft.CustomTypeName)
        ?? ClientProblem(draft.ClientName)
        ?? EmailProblem(draft.ClientEmail)
        ?? PhoneProblem(draft.ClientPhone)
        ?? (draft.Notes is { } notes && notes.Trim().Length > 1500 ? "Las notas no pueden pasar de 1500 caracteres." : null)
        ?? (draft.EstimatedGuests < 1 ? "Los invitados estimados tienen que ser al menos 1." : null)
        ?? (draft.Nights is < 0 or > 30 ? "Las noches van de 0 a 30." : null)
        ?? (draft.VenueFee is < 0m or > 9_999_999m || decimal.Round(draft.VenueFee, 2) != draft.VenueFee ? "La renta del lugar no es un importe válido." : null)
        ?? (draft.TaxRatePercent is < 0m or > 100m || decimal.Round(draft.TaxRatePercent, 2) != draft.TaxRatePercent
            ? "Los impuestos van de 0 a 100 %, con hasta dos decimales." : null);
}
