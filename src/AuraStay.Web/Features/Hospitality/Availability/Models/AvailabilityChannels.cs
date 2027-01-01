namespace AuraStay.Web.Features.Hospitality.Availability.Models;

/// <summary>Una sola paleta y criterio de filtrado para las dos vistas y su leyenda.</summary>
public sealed record AvailabilityChannel(string Key, string Label, string Color)
{
    public static readonly IReadOnlyList<AvailabilityChannel> All =
    [
        new("tape-web", "Web Directa", "#0f7b75"),
        new("tape-booking", "Booking", "#0ea5e9"),
        new("tape-airbnb", "Airbnb", "#db2777"),
        new("tape-expedia", "Expedia", "#7e22ce"),
        new("tape-manual", "Recepción / manual", "#9a3412"),
        new("tape-block", "Bloqueo / calendario OTA", "#64748b"),
        new("tape-hold", "Checkout en proceso", "#b45309")
    ];

    public static bool Matches(TapeSegment segment, string? key) => key is null || segment.ToneClass == key;
    public static string ColorFor(TapeSegment segment) => All.FirstOrDefault(c => c.Key == segment.ToneClass)?.Color ?? "#64748b";
    public static string LabelFor(string? key) => All.FirstOrDefault(c => c.Key == key)?.Label ?? "Todos los canales";
}
