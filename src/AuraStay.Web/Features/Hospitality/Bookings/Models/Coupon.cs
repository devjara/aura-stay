namespace AuraStay.Web.Features.Hospitality.Bookings.Models;

/// <summary>
/// Un cupón que recepción puede aplicar hoy a una reserva nueva.
/// </summary>
/// <remarks>
/// <para>
/// Es el cupón <b>ya filtrado</b>: activo, en vigencia y con usos
/// disponibles. El modal no vuelve a comprobar nada, porque no puede: la
/// vigencia y el contador viven en <c>core.PromoCodes</c> y solo el store los
/// ve. Lo que no esté en esta lista no se ofrece.
/// </para>
/// <para>
/// <b>Solo porcentajes.</b> La base admite cupones de importe fijo, pero la
/// cotización aplica porcentajes sobre el alojamiento, así que un cupón de
/// importe fijo no se puede cotizar y por eso no llega hasta aquí. Ofrecerlo y
/// cotizarlo a cero sería prometer un descuento que no se descuenta.
/// </para>
/// </remarks>
/// <param name="Code">El código tal y como está escrito en la base.</param>
/// <param name="Percent">Descuento sobre el alojamiento, en porcentaje (<c>20m</c> = 20 %).</param>
/// <param name="MinNights">Noches mínimas para que aplique; <c>0</c> si no hay mínimo.</param>
public sealed record Coupon(string Code, decimal Percent, int MinNights = 0)
{
    /// <summary>Cierto si una estancia de esas noches alcanza el mínimo del cupón.</summary>
    public bool AppliesTo(int nights) => nights >= MinNights;
}
