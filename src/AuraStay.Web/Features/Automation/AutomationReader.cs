using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Automation;

/// <summary>Una llegada o una salida de hoy.</summary>
public sealed record AutomationStay(string BookingCode, string GuestName, string Unit, int Guests, decimal Balance);

/// <summary>El día de un alojamiento en un solo mensaje.</summary>
public sealed record AutomationDay(DateOnly Date, string Property, string Currency, IReadOnlyList<AutomationStay> Arrivals,
    IReadOnlyList<AutomationStay> Departures, int PendingCount, decimal PendingAmount, IReadOnlyList<string> FreeTonight, int UnitsForSale);

/// <summary>Noches seguidas sin vender. <c>To</c> es el día de salida.</summary>
public sealed record AutomationGap(string Unit, DateOnly From, DateOnly To, int Nights);

/// <summary>Los huecos de los próximos días.</summary>
public sealed record AutomationFreeNights(DateOnly From, DateOnly To, IReadOnlyList<AutomationGap> Gaps);

/// <summary>Responde a n8n con lo que ya está guardado. No escribe nada.</summary>
public sealed class AutomationReader(IDbContextFactory<AppDbContext> dbFactory, TimeProvider clock)
{
    public const int DefaultDays = 14;
    public const int MaxDays = 90;

    private static readonly BookingStatus[] Holding = [BookingStatus.Pending, BookingStatus.Confirmed, BookingStatus.CheckedIn];

    /// <summary>Un tramo ocupado de una unidad. <c>To</c> es el día de salida.</summary>
    internal sealed record Busy(Guid UnitId, DateOnly From, DateOnly To);

    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    public async Task<AutomationDay?> TodayAsync(Guid propertyId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var today = Today;
        var property = await db.Properties.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.Id == propertyId && p.IsActive)
            .Select(p => new { p.Name, p.DefaultCurrency })
            .FirstOrDefaultAsync(ct);

        if (property is null)
            return null;

        var stays = await db.Bookings.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.PropertyId == propertyId && b.Status != BookingStatus.Cancelled
                && (b.CheckIn == today || b.CheckOut == today || b.Status == BookingStatus.CheckedIn))
            .OrderBy(b => b.Unit!.Name)
            .Select(b => new
            {
                b.BookingCode,
                b.CheckIn,
                b.CheckOut,
                b.Status,
                Unit = b.Unit!.Name,
                First = b.Guest == null ? "" : b.Guest.FirstName,
                Last = b.Guest == null ? "" : b.Guest.LastName,
                Guests = b.Adults + b.Children,
                Balance = b.TotalAmount - b.PaidAmount
            })
            .ToListAsync(ct);

        var owing = stays.Where(s => s.Balance > 0m).ToList();
        var units = await UnitsAsync(db, propertyId, ct);
        var busy = (await BusyAsync(db, propertyId, today, today.AddDays(1), ct)).Select(b => b.UnitId).ToHashSet();

        return new(today, property.Name, property.DefaultCurrency.Trim(),
            [.. stays.Where(s => s.CheckIn == today).Select(s => new AutomationStay(s.BookingCode, GuestName(s.First, s.Last), s.Unit, s.Guests, Math.Max(0m, s.Balance)))],
            [.. stays.Where(s => s.CheckOut == today && s.Status is (BookingStatus.CheckedIn or BookingStatus.CheckedOut))
                .Select(s => new AutomationStay(s.BookingCode, GuestName(s.First, s.Last), s.Unit, s.Guests, Math.Max(0m, s.Balance)))],
            owing.Count, owing.Sum(s => s.Balance), [.. units.Where(u => !busy.Contains(u.Key)).Select(u => u.Value)], units.Count);
    }

    public async Task<AutomationFreeNights?> FreeNightsAsync(Guid propertyId, int days, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);

        if (!await db.Properties.IgnoreQueryFilters().AnyAsync(p => p.Id == propertyId && p.IsActive, ct))
            return null;

        var from = Today;
        var to = from.AddDays(Math.Clamp(days, 1, MaxDays));
        var units = await UnitsAsync(db, propertyId, ct);
        var busy = (await BusyAsync(db, propertyId, from, to, ct)).ToLookup(b => b.UnitId);

        return new(from, to, [.. units.SelectMany(u => Gaps(from, to, busy[u.Key].Select(b => (b.From, b.To)))
            .Select(g => new AutomationGap(u.Value, g.From, g.To, g.To.DayNumber - g.From.DayNumber)))]);
    }

    /// <summary>Lo que queda libre entre dos fechas al quitar lo ocupado, aunque los tramos se encimen.</summary>
    public static IEnumerable<(DateOnly From, DateOnly To)> Gaps(DateOnly from, DateOnly to, IEnumerable<(DateOnly From, DateOnly To)> busy)
    {
        var cursor = from;

        foreach (var (start, end) in busy.OrderBy(b => b.From))
        {
            if (start >= to)
                break;

            if (start > cursor)
                yield return (cursor, start);

            if (end > cursor)
                cursor = end;
        }

        if (cursor < to)
            yield return (cursor, to);
    }

    /// <summary>El nombre completo, sin la raya que se guarda cuando falta el apellido.</summary>
    public static string GuestName(string first, string last) => $"{first} {last}".Replace("—", "").Trim();

    private static async Task<List<KeyValuePair<Guid, string>>> UnitsAsync(AppDbContext db, Guid propertyId, CancellationToken ct) =>
        [.. (await db.Units.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId && !u.IsDeleted && u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => new { u.Id, u.Name })
            .ToListAsync(ct)).Select(u => new KeyValuePair<Guid, string>(u.Id, u.Name))];

    internal static async Task<List<Busy>> BusyAsync(AppDbContext db, Guid propertyId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        var stays = await db.Bookings.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.PropertyId == propertyId && Holding.Contains(b.Status) && b.CheckIn < to && b.CheckOut > from)
            .Select(b => new Busy(b.UnitId, b.CheckIn, b.CheckOut))
            .ToListAsync(ct);
        var blocks = await db.ManualBlocks.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.PropertyId == propertyId && b.ReleasedAtUtc == null && b.StartDate < to && b.EndDate > from)
            .Select(b => new Busy(b.UnitId, b.StartDate, b.EndDate))
            .ToListAsync(ct);

        return [.. stays, .. blocks];
    }
}
