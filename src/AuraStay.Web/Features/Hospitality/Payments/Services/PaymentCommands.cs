using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>
/// Cada cobro o reembolso lleva el identificador de la operación que lo pidió, y ese es el id de su fila: la misma operación no puede guardarse dos veces.
/// </summary>
public static class PaymentCommands
{
    public const string RaceMessage = "La cuenta de esta reserva o tu caja cambió hace un instante. Revisa el saldo y vuelve a intentarlo.";

    /// <summary>
    /// Si la operación ya se guardó. <c>Mismatch</c> trae el motivo cuando se guardó con otros datos.
    /// </summary>
    public static async Task<(bool Done, string? Mismatch)> FindAsync(AppDbContext db, Guid command, Guid? bookingId,
        Guid? refundsPaymentId, decimal amount, CancellationToken ct = default)
    {
        var saved = await db.Payments.AsNoTracking()
            .Where(p => p.Id == command)
            .Select(p => new { p.BookingId, p.RefundsPaymentId, p.Amount })
            .FirstOrDefaultAsync(ct);

        if (saved is null)
            return (false, null);

        return saved.BookingId == bookingId && saved.RefundsPaymentId == refundsPaymentId && saved.Amount == amount
            ? (true, null)
            : (false, $"Esta operación ya se registró por {Money.FormatExact(saved.Amount)}. Cierra la ventana y revisa la cuenta antes de registrar otra.");
    }

    /// <summary>Por qué un importe no se puede cobrar en una reserva; <c>null</c> si se puede.</summary>
    public static string? Refusal(bool cancelled, decimal total, decimal paid, decimal amount)
    {
        if (cancelled)
            return "No se pueden registrar pagos en una reserva cancelada.";

        var balance = Math.Round(total - paid, 2);

        if (balance <= 0m)
            return "Esta reserva ya está liquidada.";

        return amount > balance
            ? $"El importe supera el saldo pendiente de la reserva ({Money.FormatExact(balance)})."
            : null;
    }
}
