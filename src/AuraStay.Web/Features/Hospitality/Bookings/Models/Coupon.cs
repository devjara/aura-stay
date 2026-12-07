namespace AuraStay.Web.Features.Hospitality.Bookings.Models;

/// <summary>
/// Un cupón que recepción puede aplicar hoy a una reserva nueva.
/// </summary>
public sealed record Coupon(string Code, decimal Percent, int MinNights = 0)
{
    /// <summary>Cierto si una estancia de esas noches alcanza el mínimo del cupón.</summary>
    public bool AppliesTo(int nights) => nights >= MinNights;
}
