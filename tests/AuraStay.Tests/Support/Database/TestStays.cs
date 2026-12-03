using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Services.GuestCare.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Support.Database;

/// <summary>
/// Estancias en casa creadas para una sola prueba.
/// </summary>
/// <remarks>
/// Cada prueba trae la suya para no depender de lo que dejó otra ni del
/// estado de la semilla, que se calcula relativo a hoy. Cuelgan de una unidad
/// sembrada; <c>core.Bookings</c> no impide dos reservas en la misma unidad
/// —eso lo hace <c>core.BookingLocks</c> al reservar—, así que no chocan.
/// </remarks>
public static class TestStays
{
    /// <summary>Folio de partida de la reserva: 4.000,00 de estancia sin cobrar.</summary>
    public const decimal StayTotal = 4000m;

    public static async Task<InHouseStay> CheckedInAsync(SqlTestDatabase database,
        BookingStatus status = BookingStatus.CheckedIn)
    {
        await using var db = database.CreateContext();

        var unit = await db.Units.IgnoreQueryFilters()
            .Where(u => u.PropertyId == SeedIds.Property)
            .OrderBy(u => u.Name)
            .FirstAsync();

        var today = DateOnly.FromDateTime(DateTime.Now);
        var now = DateTime.UtcNow;

        var booking = new E.Booking
        {
            Id = Guid.CreateVersion7(),
            PropertyId = SeedIds.Property,
            UnitId = unit.Id,
            BookingCode = $"TST-{Guid.NewGuid():N}"[..20],
            Source = BookingSource.Manual,
            CheckIn = today.AddDays(-1),
            CheckOut = today.AddDays(2),
            Adults = 2,
            Status = status,
            Currency = "MXN",
            SubtotalAmount = StayTotal,
            TotalAmount = StayTotal,
            CreatedAtUtc = now,
            UpdatedAtUtc = now
        };

        db.Bookings.Add(booking);
        await db.SaveChangesAsync();

        return new InHouseStay(booking.Id, unit.Name, "Huésped de prueba", booking.BookingCode,
            booking.CheckIn, booking.CheckOut, DateTimeOffset.UtcNow.AddDays(2), "",
            CheckedIn: status == BookingStatus.CheckedIn);
    }
}
