using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;

namespace AuraStay.Web.Common.Persistence;

/// <summary>
/// Turnos en SQL Server para lo que se comprueba y luego se guarda: mientras alguien tiene el turno, los demás esperan. Se suelta al terminar la transacción.
/// </summary>
public static class DbLocks
{
    public const string BusyMessage = "Hay otra operación en curso sobre lo mismo. Vuelve a intentarlo en un momento.";
    private const int Busy = 51000;

    /// <summary>Los lugares de un restaurante en un día.</summary>
    public static string Seats(Guid restaurantId, DateOnly day) => $"seats:{restaurantId:N}:{day:yyyyMMdd}";

    /// <summary>Las mesas que reserva una estancia desde el portal.</summary>
    public static string StayTables(Guid bookingId) => $"stay-tables:{bookingId:N}";

    /// <summary>Lo que ocupa noches en una propiedad: reservas y bloqueos.</summary>
    public static string Nights(Guid propertyId) => $"nights:{propertyId:N}";

    /// <summary>La comanda y las cuentas de una mesa.</summary>
    public static string Table(Guid reservationId) => $"table:{reservationId:N}";

    /// <summary>Los participantes de las actividades de una propiedad.</summary>
    public static string Agenda(Guid propertyId) => $"agenda:{propertyId:N}";

    /// <summary>El dinero de un evento privado.</summary>
    public static string Event(Guid inquiryId) => $"event:{inquiryId:N}";

    /// <summary>El reparto de propinas de una propiedad.</summary>
    public static string Tips(Guid propertyId) => $"tips:{propertyId:N}";

    /// <summary>Las facturas de una propiedad.</summary>
    public static string Invoicing(Guid propertyId) => $"invoicing:{propertyId:N}";

    /// <summary>Abre una transacción y toma el turno.</summary>
    public static async Task<IDbContextTransaction> BeginAsync(AppDbContext db, string resource, CancellationToken ct = default)
    {
        var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            await AcquireAsync(db, resource, ct);
            return transaction;
        }
        catch
        {
            await transaction.DisposeAsync();
            throw;
        }
    }

    /// <summary>Toma el turno dentro de la transacción que ya está abierta.</summary>
    public static async Task AcquireAsync(AppDbContext db, string resource, CancellationToken ct = default)
    {
        try
        {
            await db.Database.ExecuteSqlAsync($"""
                DECLARE @result int;
                EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 10000;
                IF @result < 0 THROW 51000, 'busy', 1;
                """, ct);
        }
        catch (SqlException ex) when (ex.Number == Busy)
        {
            throw new InvalidOperationException(BusyMessage);
        }
    }
}
