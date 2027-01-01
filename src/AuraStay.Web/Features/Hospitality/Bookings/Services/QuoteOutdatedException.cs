using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// Qué dejó de valer de una cotización entre el momento de cotizar y el de guardar.
/// </summary>
[Flags]
public enum QuoteChange
{
    None = 0,

    /// <summary>Alguna regla de tarifa da otro precio para una de las noches.</summary>
    NightRates = 1,

    /// <summary>La propiedad cambió el descuento por estancia larga.</summary>
    LongStay = 2,

    /// <summary>La propiedad cambió su impuesto.</summary>
    TaxRate = 4
}

/// <summary>
/// El alta se negó porque la cotización con la que llegó ya no es la vigente.
/// </summary>
public sealed class QuoteOutdatedException(QuoteChange changes, string message)
    : InvalidOperationException(message)
{
    /// <summary>Lo que cambió; nunca <see cref="QuoteChange.None"/>.</summary>
    public QuoteChange Changes { get; } = changes;

    /// <summary>
    /// El mensaje al usuario para un conjunto de cambios, en una sola frase.
    /// </summary>
    public static string Describe(QuoteChange changes, string unitName)
    {
        var parts = new List<string>(3);

        if (changes.HasFlag(QuoteChange.NightRates))
            parts.Add($"las tarifas de {unitName}");

        if (changes.HasFlag(QuoteChange.LongStay))
            parts.Add("el descuento por estancia larga de la propiedad");

        if (changes.HasFlag(QuoteChange.TaxRate))
            parts.Add("el impuesto de la propiedad");

        var what = parts.Count switch
        {
            1 => parts[0],
            2 => $"{parts[0]} y {parts[1]}",
            _ => $"{string.Join(", ", parts[..^1])} y {parts[^1]}"
        };

        var verb = parts.Count > 1 || changes == QuoteChange.NightRates ? "cambiaron" : "cambió";

        return $"Desde que se cotizó esta reserva {verb} {what}. " +
               "Vuelve a cotizar y confirma el importe nuevo antes de guardar.";
    }
}

/// <summary>
/// Todo lo que el modal necesita para cotizar un alta, leído de una vez y sin caché.
/// </summary>
public sealed record QuoteInputs(
    IReadOnlyList<RateRule> Rules,
    decimal TaxRate,
    LongStayPolicy LongStay)
{
    public string Currency { get; init; } = "MXN";

    /// <summary>El impuesto de hospedaje que se suma, en fracción; 0 si no hay o ya va incluido.</summary>
    public decimal LodgingTaxRate { get; init; }

    /// <summary>Los canales que pagan ellos el impuesto de hospedaje.</summary>
    public IReadOnlyList<BookingSource> LodgingTaxCoveredBy { get; init; } = [];

    /// <summary>La tasa que se suma en una reserva de ese canal.</summary>
    public decimal LodgingTaxRateFor(BookingSource source) => LodgingTaxCoveredBy.Contains(source) ? 0m : LodgingTaxRate;

    /// <summary>Los alimentos incluidos en la noche, por persona y sin IVA.</summary>
    public decimal? MealsPerGuestNight { get; init; }
}
