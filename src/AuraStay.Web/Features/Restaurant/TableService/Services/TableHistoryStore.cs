using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Restaurant.TableBookings.Services;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Restaurant.TableService.Services;

/// <summary>Las mesas ya pagadas de un restaurante y los datos de quien vino.</summary>
public sealed class TableHistoryStore(IDbContextFactory<AppDbContext> factory)
{
    public const string NameMessage = "Escribe a nombre de quién queda la cuenta.";

    /// <summary>Las mesas con todo pagado entre dos días, de la más reciente a la más antigua.</summary>
    public async Task<IReadOnlyList<TableHistoryRow>> ListAsync(Guid propertyId, Guid restaurantId, DateOnly? from, DateOnly? to, CancellationToken ct = default)
    {
        await using var db = await factory.CreateDbContextAsync(ct);

        var tables = await db.RestaurantReservations.AsNoTracking()
            .Where(r => r.RestaurantId == restaurantId
                && (from == null || r.ReservationDate >= from) && (to == null || r.ReservationDate <= to)
                && (r.Status == TableStatus.Released || r.Status == TableStatus.Seated)
                && db.Restaurants.IgnoreQueryFilters().Any(x => x.Id == r.RestaurantId && x.PropertyId == propertyId)
                && db.TableChecks.IgnoreQueryFilters().Any(c => c.RestaurantReservationId == r.Id && c.ClosedAtUtc != null)
                && !db.TableOrderLines.IgnoreQueryFilters().Any(l => l.RestaurantReservationId == r.Id && l.State != TableLineState.Cancelled
                    && (l.Check == null || l.Check.ClosedAtUtc == null)))
            .OrderByDescending(r => r.ReservationDate).ThenByDescending(r => r.TimeSlot).ThenBy(r => r.Id)
            .Select(r => new
            {
                r.Id, r.ReservationDate, r.TimeSlot, r.GuestName, r.GuestPhone, r.BookingId, r.PartySize,
                Unit = db.Bookings.IgnoreQueryFilters().Where(b => b.Id == r.BookingId).Select(b => b.Unit!.Name).FirstOrDefault()
            })
            .ToListAsync(ct);

        var ids = tables.Select(t => t.Id).ToList();
        var checks = (await db.TableChecks.IgnoreQueryFilters().AsNoTracking()
                .Where(c => c.PropertyId == propertyId && c.ClosedAtUtc != null && ids.Contains(c.RestaurantReservationId))
                .OrderBy(c => c.ClosedAtUtc)
                .Select(c => new
                {
                    c.RestaurantReservationId, c.Code, c.Billing, c.Total, Tip = c.TipCard + c.TipCash,
                    By = db.Users.Where(u => u.Id == c.ClosedByUserId).Select(u => u.FullName).FirstOrDefault(),
                    Refunded = db.Payments.IgnoreQueryFilters().Where(p => p.TableCheckId == c.Id && p.PaymentType == PaymentType.Refund
                        && p.Status == PaymentStatus.Succeeded).Sum(p => (decimal?)p.Amount) ?? 0m
                })
                .ToListAsync(ct))
            .ToLookup(c => c.RestaurantReservationId);

        return
        [
            .. tables.Select(t =>
            {
                var own = checks[t.Id].ToList();
                var people = own.Select(c => c.By).OfType<string>().Distinct().ToList();
                return new TableHistoryRow(t.Id, t.ReservationDate, t.TimeSlot, t.GuestName, t.GuestPhone, t.BookingId is not null, t.Unit, t.PartySize,
                    [.. own.Select(c => c.Code)], [.. own.Select(c => c.Billing).Distinct()],
                    own.Sum(c => c.Total), own.Sum(c => c.Tip), own.Sum(c => c.Refunded),
                    people.Count == 0 ? null : string.Join(", ", people));
            })
        ];
    }

    /// <summary>Corrige el nombre y el teléfono de un comensal externo. Los de un hospedado salen de su reserva.</summary>
    public async Task RenameAsync(Guid propertyId, Guid reservationId, string? name, string? phone, CancellationToken ct = default)
    {
        if (InputSanitizer.Text(name, 150) is not { Length: > 0 } clean)
            throw new InvalidOperationException(NameMessage);

        if (TableBookingRules.ValidatePhone(phone) is { } wrong)
            throw new InvalidOperationException(wrong);

        var number = Phone(phone);
        await using var db = await factory.CreateDbContextAsync(ct);
        var saved = await db.RestaurantReservations
            .Where(r => r.Id == reservationId && r.BookingId == null
                && db.Restaurants.IgnoreQueryFilters().Any(x => x.Id == r.RestaurantId && x.PropertyId == propertyId))
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.GuestName, clean).SetProperty(r => r.GuestPhone, number), ct);

        if (saved == 0)
            throw new InvalidOperationException("Solo se corrigen los datos de un comensal externo.");
    }

    /// <summary>El teléfono como se guarda: solo números, o <c>null</c>.</summary>
    internal static string? Phone(string? phone) => InputSanitizer.Digits(phone) is { Length: > 0 } digits ? digits : null;
}
