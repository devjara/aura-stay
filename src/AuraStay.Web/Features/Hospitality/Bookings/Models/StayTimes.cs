namespace AuraStay.Web.Features.Hospitality.Bookings.Models;

/// <summary>
/// Horario estándar de la casa: a qué hora se puede entrar y a qué hora hay
/// que dejar la unidad.
/// </summary>
/// <remarks>
/// <para>
/// Es la política de la propiedad, no un dato de la reserva. Una reserva solo
/// guarda hora propia cuando se pactó una excepción —un check-in a las 11 para
/// un vuelo que llega de madrugada—, y mientras no la haya, la que vale es
/// esta.
/// </para>
/// <para>
/// La salida puede ser <b>anterior</b> a la entrada en el reloj (11:00 frente
/// a 15:00) y eso es lo normal, no un error: son días distintos. Por eso aquí
/// no hay ninguna validación de orden.
/// </para>
/// </remarks>
public sealed record StayTimes(TimeOnly CheckIn, TimeOnly CheckOut)
{
    /// <summary>
    /// Horario de respaldo para cuando todavía no se ha leído la propiedad.
    /// </summary>
    /// <remarks>
    /// Existe para que un modelo a medio construir no tenga que decidir una
    /// hora por su cuenta, y 15:00 / 11:00 es lo que usa medio sector. No es
    /// una configuración: lo que manda es lo que esté en <c>core.Properties</c>,
    /// y esto solo se ve si alguien pinta una reserva sin pasar por el store.
    /// </remarks>
    public static readonly StayTimes Fallback = new(new TimeOnly(15, 0), new TimeOnly(11, 0));

    /// <summary>Formato corto para pantalla: <c>15:00</c>.</summary>
    public static string Format(TimeOnly time) => time.ToString("HH:mm");
}
