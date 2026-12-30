using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Events.Leads.Models;
using AuraStay.Web.Features.Events.Leads.Services;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Automation;

/// <summary>Una unidad libre para el grupo de un evento, con su precio por noche.</summary>
public sealed record EventFreeUnit(string Unit, int Capacity, decimal Price);

/// <summary>Avisa de lo que tiene un plazo: solicitudes de evento sin responder, eventos que se acercan y objetos perdidos por vencer.</summary>
public sealed class ReminderPublisher(IDbContextFactory<AppDbContext> dbFactory, EventEmitter emitter, TimeProvider clock)
{
    public const string PrivateEvent = "events.private";
    public const string StorageExpiring = "ops.storage_expiring";

    /// <summary>Cuánto puede esperar una solicitud antes de avisar.</summary>
    public static readonly TimeSpan WaitingAfter = TimeSpan.FromHours(24);

    /// <summary>Con cuántos días de antelación se avisa de un evento confirmado.</summary>
    public const int EventDays = 7;

    /// <summary>Con cuántos días de antelación se avisa de un objeto por vencer.</summary>
    public const int StorageDays = 3;

    /// <summary>Una pasada por una propiedad. Devuelve cuántos eventos emitió.</summary>
    public async Task<int> RunAsync(Guid propertyId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        return await PrivateEventsAsync(db, propertyId, now, today, ct) + await StorageAsync(db, propertyId, now, today, ct);
    }

    private async Task<int> PrivateEventsAsync(AppDbContext db, Guid propertyId, DateTime now, DateOnly today, CancellationToken ct)
    {
        var newest = now - WaitingAfter;
        var oldest = now - BookingEventPublisher.Keep;
        var last = today.AddDays(EventDays);

        var rows = await db.PrivateEventInquiries.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.PropertyId == propertyId && i.DesiredDate > today
                && (i.Status == InquiryStatus.New && i.CreatedAtUtc <= newest && i.CreatedAtUtc > oldest
                    || i.Status == InquiryStatus.Confirmed && i.DesiredDate <= last))
            .OrderBy(i => i.DesiredDate)
            .Select(i => new
            {
                i.Id, i.Title, i.EventType, i.CustomTypeName, i.AssignedToUserId,
                Coordinator = db.Users.IgnoreQueryFilters().Where(u => u.Id == i.AssignedToUserId).Select(u => new EventCoordinator(u.FullName, u.Email)).FirstOrDefault(),
                Listed = i.Guests.Sum(g => 1 + g.ExtraAdults + g.ExtraMinors), i.DesiredDate, i.EstimatedGuests, i.Nights, i.ClientName, i.Status, i.CreatedAtUtc, i.TaxRatePercent,
                Net = i.VenueFee + i.Units.Sum(u => u.StayAmount),
                Pending = i.Tasks.Where(t => !t.IsDone).OrderBy(t => t.SortOrder).Select(t => t.Name).ToList()
            })
            .ToListAsync(ct);

        if (rows.Count == 0)
            return 0;

        var sources = rows.ToDictionary(r => r.Id, r => EventEmitter.SourceOf(r.Id, r.Status == InquiryStatus.New ? "waiting" : $"upcoming:{r.DesiredDate:yyyy-MM-dd}"));
        var done = await emitter.DoneAsync(PrivateEvent, sources.Values, ct);
        rows.RemoveAll(r => done.Contains(sources[r.Id]));

        if (rows.Count == 0)
            return 0;

        var property = await db.Properties.IgnoreQueryFilters().Where(p => p.Id == propertyId).Select(p => new { p.Name, p.DefaultCurrency }).FirstAsync(ct);
        var currency = property.DefaultCurrency.Trim();
        var totalUnits = await db.Units.IgnoreQueryFilters().CountAsync(u => u.PropertyId == propertyId && !u.IsDeleted && u.Status == UnitStatus.Active, ct);
        var sent = 0;

        foreach (var row in rows)
        {
            var name = row.Title.Length <= 120 ? row.Title : row.Title[..120];
            var type = EventTypeText.Describe(row.EventType, row.CustomTypeName);
            var who = $"{row.ClientName} · {row.EstimatedGuests} personas, {row.DesiredDate:dd/MM/yyyy}.";

            if (row.Status == InquiryStatus.New)
            {
                var hours = (int)(now - row.CreatedAtUtc).TotalHours;
                var free = await FreeUnitsAsync(db, propertyId, row.DesiredDate, Math.Max(1, row.Nights), ct);

                if (await emitter.EmitAsync(propertyId, PrivateEvent, sources[row.Id], $"Solicitud sin responder: {name}", $"Lleva {hours} horas. {who}", null, row.Id,
                    new
                    {
                        property = property.Name, currency, totalUnits, stage = "waiting", title = row.Title, type, clientName = row.ClientName, coordinator = row.Coordinator,
                        eventDate = row.DesiredDate, guests = row.EstimatedGuests, nights = row.Nights, freeUnits = free, hoursWaiting = hours
                    }, now, ct, row.AssignedToUserId))
                    sent++;

                continue;
            }

            var paid = await db.Payments.IgnoreQueryFilters()
                .Where(p => p.InquiryId == row.Id && (p.Status == PaymentStatus.Succeeded || p.Status == PaymentStatus.Refunded))
                .SumAsync(p => p.PaymentType == PaymentType.Refund ? -p.Amount : p.Amount, ct);
            var balance = Math.Max(0m, row.Net + InquiryRow.TaxesOn(row.Net, row.TaxRatePercent) - paid);
            var days = row.DesiredDate.DayNumber - today.DayNumber;
            var money = balance > 0m ? $"Faltan {balance:N2} {currency} por cobrar." : "Está pagado.";
            var list = row.Listed < row.EstimatedGuests ? $" Lista de invitados: {row.Listed} de {row.EstimatedGuests}." : "";

            if (await emitter.EmitAsync(propertyId, PrivateEvent, sources[row.Id], $"{(days == 1 ? "Mañana" : $"En {days} días")}: {name}", $"{who} {money}{list}", null, row.Id,
                new
                {
                    property = property.Name, currency, totalUnits, stage = "upcoming", title = row.Title, type, clientName = row.ClientName, coordinator = row.Coordinator, guestsListed = row.Listed,
                    eventDate = row.DesiredDate, guests = row.EstimatedGuests, nights = row.Nights, freeUnits = Array.Empty<EventFreeUnit>(),
                    daysLeft = days, balance, pending = row.Pending
                }, now, ct, row.AssignedToUserId))
                sent++;
        }

        return sent;
    }

    private static async Task<IReadOnlyList<EventFreeUnit>> FreeUnitsAsync(AppDbContext db, Guid propertyId, DateOnly from, int nights, CancellationToken ct)
    {
        var busy = (await AutomationReader.BusyAsync(db, propertyId, from, from.AddDays(nights), ct)).Select(b => b.UnitId).ToHashSet();
        var rules = await EventQuote.RulesAsync(db, propertyId, from, nights, ct);
        var units = await db.Units.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId && !u.IsDeleted && u.Status == UnitStatus.Active)
            .OrderBy(u => u.Name)
            .Select(u => new { u.Id, u.Name, u.BasePrice, Places = u.MaxAdults + u.MaxChildren })
            .ToListAsync(ct);

        return [.. units.Where(u => !busy.Contains(u.Id))
            .Select(u => new EventFreeUnit(u.Name, u.Places, Math.Round(EventQuote.Stay(rules, u.Name, u.BasePrice, from, nights) / nights, 2)))];
    }

    private async Task<int> StorageAsync(AppDbContext db, Guid propertyId, DateTime now, DateOnly today, CancellationToken ct)
    {
        var from = now.AddDays(-1);
        var until = now.AddDays(StorageDays + 1);
        var rows = await db.LostItems.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.PropertyId == propertyId && i.ClaimedAtUtc == null && i.DisposedAtUtc == null
                && i.FoundAtUtc.AddDays(i.RetentionDays) >= from && i.FoundAtUtc.AddDays(i.RetentionDays) <= until)
            .Select(i => new { i.Id, i.Code, i.Description, i.FoundAtUtc, i.RetentionDays, i.StorageLocation, i.IsHighValue, Place = i.Area ?? (i.Unit == null ? "" : i.Unit.Name) })
            .ToListAsync(ct);

        var due = rows
            .Select(r => (Row: r, Deadline: LocalDay(r.FoundAtUtc.AddDays(r.RetentionDays))))
            .Where(x => x.Deadline >= today && x.Deadline <= today.AddDays(StorageDays))
            .Select(x => (x.Row, x.Deadline, Source: EventEmitter.SourceOf(x.Row.Id, $"expiring:{x.Deadline:yyyy-MM-dd}")))
            .OrderBy(x => x.Deadline)
            .ToList();
        var done = await emitter.DoneAsync(StorageExpiring, due.Select(x => x.Source), ct);
        var sent = 0;

        foreach (var (row, deadline, source) in due.Where(x => !done.Contains(x.Source)))
        {
            var days = deadline.DayNumber - today.DayNumber;
            var when = days switch { 0 => "vence hoy", 1 => "vence mañana", _ => $"vence en {days} días" };

            if (await emitter.EmitAsync(propertyId, StorageExpiring, source, $"El resguardo de {row.Code} {when}",
                $"{row.Description} · {row.StorageLocation}. Entrégalo o cierra su resguardo.", row.Code, row.Id,
                new { itemCode = row.Code, description = row.Description, location = row.Place, storage = row.StorageLocation, highValue = row.IsHighValue, deadline, daysRemaining = days }, now, ct))
                sent++;
        }

        return sent;
    }

    private DateOnly LocalDay(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), clock.LocalTimeZone));
}
