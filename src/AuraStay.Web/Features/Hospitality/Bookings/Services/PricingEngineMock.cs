using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>Cotización calculada. La UI la muestra; nunca la edita a mano.</summary>
public sealed record PricingQuote(
    int Nights,
    decimal RatePerNight,
    decimal RoomSubtotal,
    decimal AddonsTotal,
    decimal Discount,
    decimal Taxes,
    decimal Total)
{
    public static readonly PricingQuote Empty = new(0, 0m, 0m, 0m, 0m, 0m, 0m);

    public bool IsValid => Nights > 0;
}

/// <summary>
/// Stand-in de <c>PricingEngine</c> (Features/Hospitality/Pricing).
/// Reglas de juguete, suficientes para que el modal de alta se comporte como
/// el real: temporada alta en fin de semana, descuento por estancia larga y
/// cupones de porcentaje fijo.
///
/// Sin estado, por eso se registra como singleton.
/// </summary>
public sealed class PricingEngineMock
{
    // La tabla de cupones que vivía aquí se fue a core.PromoCodes. Coincidía
    // con la sembrada porque la semilla salió de este mismo fichero, pero no
    // tenía vigencia, ni usos máximos, ni forma de desactivar uno: el modal
    // aceptaba un cupón caducado y el alta guardaba el descuento sin cupón al
    // que apuntar. El porcentaje llega ahora resuelto desde el store.

    /// <summary>
    /// El descuento por estancia larga que corresponde a esas noches.
    /// </summary>
    /// <remarks>
    /// Pública porque el modal de alta tiene que poder guardarlo en la reserva.
    /// Antes la regla vivía solo dentro de <see cref="Quote"/>, así que el
    /// borrador se quedaba sin ella y la reserva valía un 8 % más de lo que se
    /// había cotizado en pantalla.
    /// </remarks>
    public static decimal LongStayPercentFor(int nights) => nights >= 7 ? 8m : 0m;

    public PricingQuote Quote(
        Unit? unit,
        DateOnly? checkIn,
        DateOnly? checkOut,
        IReadOnlyList<BookingAddon> addons,
        decimal couponPercent = 0m,
        decimal taxRate = 0.16m)
    {
        if (unit is null || checkIn is null || checkOut is null)
            return PricingQuote.Empty;

        var nights = checkOut.Value.DayNumber - checkIn.Value.DayNumber;
        if (nights <= 0)
            return PricingQuote.Empty;

        // Media noche a noche: +25% viernes y sábado.
        decimal accumulated = 0m;
        for (var i = 0; i < nights; i++)
        {
            var night = checkIn.Value.AddDays(i);
            var isWeekend = night.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday;
            accumulated += isWeekend ? unit.BaseRate * 1.25m : unit.BaseRate;
        }

        var ratePerNight = Math.Round(accumulated / nights, 2);
        var roomSubtotal = Math.Round(accumulated, 2);

        // Estancia larga: 7+ noches, 8% sobre alojamiento.
        var longStayPercent = LongStayPercentFor(nights);
        var discount = Math.Round(roomSubtotal * ((longStayPercent + couponPercent) / 100m), 2);

        var addonsTotal = addons.Sum(a => a.Total);
        var taxableBase = roomSubtotal - discount + addonsTotal;
        var taxes = Math.Round(taxableBase * taxRate, 2);

        return new PricingQuote(
            nights,
            ratePerNight,
            roomSubtotal,
            addonsTotal,
            discount,
            taxes,
            taxableBase + taxes);
    }
}
