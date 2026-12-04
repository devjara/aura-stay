using AuraStay.Web.Features.Hospitality.RateRules.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// Qué dejó de valer de una cotización entre el momento de cotizar y el de guardar.
/// </summary>
/// <remarks>
/// Es una combinación de banderas porque pueden cambiar varias cosas a la vez,
/// y la pantalla tiene que poder decirlas todas: «cambió la tarifa» cuando
/// también cambió el descuento deja al usuario aceptando un importe sin saber
/// por qué es otro.
/// </remarks>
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
/// <remarks>
/// <para>
/// <b>Hereda de <see cref="InvalidOperationException"/> a propósito.</b> Las
/// pantallas que ya atrapan esa excepción siguen enseñando el mensaje sin
/// cambiar nada; la que quiera recuperarse la atrapa antes por su tipo y lee
/// <see cref="Changes"/>. Distinguirla comparando el texto del mensaje es lo
/// que este tipo viene a evitar.
/// </para>
/// <para>
/// Recuperarse es volver a cotizar con
/// <see cref="BookingService.GetQuoteInputsAsync"/> y pedir al usuario que
/// confirme el importe nuevo. <b>No se reenvía sola</b>: el alta no guarda un
/// precio distinto del que se enseñó y se aceptó.
/// </para>
/// </remarks>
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

        // «las tarifas» ya es plural aunque sea la única parte.
        var verb = parts.Count > 1 || changes == QuoteChange.NightRates ? "cambiaron" : "cambió";

        return $"Desde que se cotizó esta reserva {verb} {what}. " +
               "Vuelve a cotizar y confirma el importe nuevo antes de guardar.";
    }
}

/// <summary>
/// Todo lo que el modal necesita para cotizar un alta, leído de una vez y sin caché.
/// </summary>
/// <param name="Rules">Las reglas de tarifa de la propiedad.</param>
/// <param name="TaxRate">El impuesto, en fracción (0.16 = 16 %).</param>
/// <param name="LongStay">El descuento por estancia larga.</param>
public sealed record QuoteInputs(
    IReadOnlyList<RateRule> Rules,
    decimal TaxRate,
    LongStayPolicy LongStay);
