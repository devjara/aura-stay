namespace AuraStay.Web.Features.Hospitality.Bookings.Models;

/// <summary>
/// Horario estándar de la casa: a qué hora se puede entrar y a qué hora hay
/// que dejar la unidad.
/// </summary>
public sealed record StayTimes(TimeOnly CheckIn, TimeOnly CheckOut)
{
    /// <summary>
    /// Horario de respaldo para cuando todavía no se ha leído la propiedad.
    /// </summary>
    public static readonly StayTimes Fallback = new(new TimeOnly(15, 0), new TimeOnly(11, 0));

    /// <summary>Formato corto para pantalla: <c>15:00</c>.</summary>
    public static string Format(TimeOnly time) => time.ToString("HH:mm");
}
