namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>Valida la justificación que se conserva en el historial de cancelación.</summary>
public static class BookingCancellationRules
{
    public const int ReasonMaxLength = 300;

    public static string RequireReason(string? reason)
    {
        var normalized = reason?.Trim();
        if (string.IsNullOrWhiteSpace(normalized))
            throw new InvalidOperationException("Indica el motivo de la cancelación.");
        if (normalized.Length > ReasonMaxLength)
            throw new InvalidOperationException($"El motivo de la cancelación admite hasta {ReasonMaxLength} caracteres.");
        return normalized;
    }
}
