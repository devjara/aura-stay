using AuraStay.Web.Common.Ui.Empty;
using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>El anticipo que se cobra al dar de alta, con el identificador de su operación.</summary>
public sealed record BookingDeposit(decimal Amount, PaymentMethod Method, Guid Command);

/// <summary>El alta con su anticipo.</summary>
public static class BookingDeposits
{
    /// <summary>
    /// Crea la reserva y cobra el anticipo. Repetirlo con los mismos identificadores completa lo que falte sin duplicar nada.
    /// </summary>
    public static async Task<Booking> CreateWithDepositAsync(this IBookingStore store, Booking draft, BookingDeposit? deposit,
        CancellationToken ct = default)
    {
        var created = await store.CreateAsync(draft, ct);

        if (deposit is null)
            return created;

        try
        {
            return await store.RegisterPaymentAsync(created.Id, deposit.Amount, deposit.Method, null, deposit.Command, ct) ?? created;
        }
        catch (InvalidOperationException ex) when (ex.IsExplained())
        {
            throw new InvalidOperationException(
                $"La reserva {created.Code} ya está creada, pero falta el anticipo: {ex.Message} Al volver a guardar solo se cobra el anticipo.");
        }
    }
}
