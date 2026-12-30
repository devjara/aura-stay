using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Events.Leads.Models;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Notifications.GuestEmails.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Automation;

/// <summary>
/// Revisa las reservas, los cobros, los eventos privados, el equipaje y las limpiezas recién guardados y emite su evento por los canales encendidos. Cada uno se apunta antes de emitirse: pasar dos veces no lo repite.
/// </summary>
public sealed class BookingEventPublisher(IDbContextFactory<AppDbContext> dbFactory, EventEmitter emitter, TimeProvider clock,
    ILogger<BookingEventPublisher> log)
{
    /// <summary>Hasta cuándo se avisa de algo que pasó mientras la aplicación estaba detenida.</summary>
    public static readonly TimeSpan CatchUp = TimeSpan.FromDays(2);

    /// <summary>Cuánto se guardan los apuntes: más que <see cref="CatchUp"/>, para que nada vuelva a salir.</summary>
    public static readonly TimeSpan Keep = TimeSpan.FromDays(7);

    /// <summary>La fila que dice desde cuándo emite una propiedad.</summary>
    public const string StartMark = "start";

    private const string InquiryCreated = "events.private_inquiry_created";
    private const string InquiryConfirmed = "events.confirmed";
    private const string InquiryAssigned = "events.assigned";

    /// <summary>Lo que espera el aviso de unidad lista, para que Deshacer llegue a tiempo.</summary>
    public static readonly TimeSpan ReadyDelay = TimeSpan.FromMinutes(1);

    private const string UnitReady = "ops.unit_ready";
    private const string LuggageUpdated = "ops.luggage_updated";

    private sealed record Due(string EventKey, Guid SourceId, Guid BookingId, decimal Amount = 0m, string Currency = "", PaymentProvider? Provider = null);

    /// <summary>Una pasada por todas las propiedades activas. Devuelve cuántos eventos emitió.</summary>
    public async Task<int> RunAsync(CancellationToken ct = default)
    {
        List<Guid> properties;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
            properties = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.IsActive).Select(p => p.Id).ToListAsync(ct);

        var sent = 0;

        foreach (var id in properties)
        {
            try
            {
                sent += await RunAsync(id, ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogError(ex, "No se pudieron emitir los eventos de la propiedad {PropertyId}.", id);
            }
        }

        return sent;
    }

    /// <summary>Una pasada por una propiedad. La primera solo apunta la hora: lo anterior no se emite.</summary>
    public async Task<int> RunAsync(Guid propertyId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var start = await db.PublishedEvents.IgnoreQueryFilters().AsNoTracking()
            .Where(e => e.EventType == StartMark && e.SourceId == propertyId)
            .Select(e => (DateTime?)e.PublishedAtUtc)
            .FirstOrDefaultAsync(ct);

        if (start is not { } from)
        {
            await emitter.ClaimAsync(propertyId, StartMark, propertyId, now, ct);
            return 0;
        }

        var due = await DueAsync(db, propertyId, from > now - CatchUp ? from : now - CatchUp, now, ct);
        var sent = 0;

        if (due.Count > 0)
        {
            var ids = due.Select(d => d.BookingId).Distinct().ToArray();
            var bookings = await db.Bookings.IgnoreQueryFilters().AsNoTracking()
                .Include(b => b.Guest).Include(b => b.Unit)
                .Where(b => b.PropertyId == propertyId && ids.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id, ct);

            foreach (var item in due)
            {
                if (bookings.TryGetValue(item.BookingId, out var booking) && await PublishAsync(propertyId, item, booking, now, ct))
                    sent++;
            }
        }

        sent += await InquiriesAsync(db, propertyId, from > now - CatchUp ? from : now - CatchUp, now, ct);
        sent += await LuggageAsync(db, propertyId, from > now - CatchUp ? from : now - CatchUp, now, ct);
        sent += await ReadyUnitsAsync(db, propertyId, from > now - CatchUp ? from : now - CatchUp, now, ct);

        await db.PublishedEvents.IgnoreQueryFilters()
            .Where(e => e.PropertyId == propertyId && e.EventType != StartMark && e.PublishedAtUtc < now - Keep)
            .ExecuteDeleteAsync(ct);

        return sent;
    }

    private async Task<List<Due>> DueAsync(AppDbContext db, Guid propertyId, DateTime since, DateTime now, CancellationToken ct)
    {
        var changes = await db.BookingStatusHistory.IgnoreQueryFilters().AsNoTracking()
            .Where(h => h.ChangedAtUtc > since && h.ChangedAtUtc <= now
                && (h.ToStatus == BookingStatus.Confirmed || h.ToStatus == BookingStatus.Cancelled || (h.ToStatus == BookingStatus.Pending && h.FromStatus == null))
                && db.Bookings.IgnoreQueryFilters().Any(b => b.Id == h.BookingId && b.PropertyId == propertyId))
            .OrderBy(h => h.ChangedAtUtc)
            .Select(h => new { h.Id, h.BookingId, h.ToStatus })
            .ToListAsync(ct);

        var floor = since.Date.AddDays(-1);
        var payments = await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.BookingId != null && p.PaidAtUtc >= floor
                && (p.Status == PaymentStatus.Succeeded || p.Status == PaymentStatus.Refunded))
            .Select(p => new { p.Id, BookingId = p.BookingId!.Value, p.PaymentType, p.Amount, p.Currency, p.Provider, p.PaidAtUtc })
            .ToListAsync(ct);

        List<Due> due =
        [
            .. changes.Select(h => new Due(h.ToStatus switch
            {
                BookingStatus.Confirmed => "booking.confirmed",
                BookingStatus.Cancelled => "booking.cancelled",
                _ => "booking.created"
            }, h.Id, h.BookingId)),
            .. payments
                .Where(p => GuestEmailSender.RegisteredAt(p.Id, p.PaidAtUtc) is var at && at > since && at <= now)
                .OrderBy(p => p.Id)
                .Select(p => new Due(p.PaymentType == PaymentType.Refund ? "payment.refunded" : "payment.received",
                    p.Id, p.BookingId, Math.Abs(p.Amount), p.Currency.Trim(), p.Provider))
        ];

        if (due.Count == 0)
            return due;

        var sources = due.Select(d => d.SourceId).ToArray();
        var done = await db.PublishedEvents.IgnoreQueryFilters().AsNoTracking()
            .Where(e => sources.Contains(e.SourceId))
            .Select(e => e.SourceId)
            .ToListAsync(ct);

        return [.. due.ExceptBy(done, d => d.SourceId)];
    }

    /// <summary>Las solicitudes de evento privado que entraron, se asignaron o se confirmaron. Si tienen responsable, el aviso es para esa persona.</summary>
    private async Task<int> InquiriesAsync(AppDbContext db, Guid propertyId, DateTime since, DateTime now, CancellationToken ct)
    {
        var rows = await db.PrivateEventInquiries.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.PropertyId == propertyId
                && (i.CreatedAtUtc > since && i.CreatedAtUtc <= now
                    || i.Status != InquiryStatus.Discarded && i.AssignedAtUtc > since && i.AssignedAtUtc <= now
                    || i.Status == InquiryStatus.Confirmed && i.ConfirmedAtUtc > since && i.ConfirmedAtUtc <= now))
            .Select(i => new { i.Id, i.Title, i.EventType, i.CustomTypeName, i.AssignedToUserId, i.AssignedAtUtc,
                Coordinator = db.Users.IgnoreQueryFilters().Where(u => u.Id == i.AssignedToUserId).Select(u => new EventCoordinator(u.FullName, u.Email)).FirstOrDefault(), i.DesiredDate, i.EstimatedGuests, i.ClientName, i.Status, i.CreatedAtUtc, i.ConfirmedAtUtc,
                Net = i.VenueFee + i.Units.Sum(u => u.StayAmount), i.TaxRatePercent })
            .ToListAsync(ct);

        var assignments = rows.Where(r => r.AssignedToUserId is not null && r.AssignedAtUtc is not null)
            .ToDictionary(r => r.Id, r => EventEmitter.SourceOf(r.Id, $"assigned:{r.AssignedToUserId:N}:{r.AssignedAtUtc!.Value.Ticks}"));
        var ids = rows.Select(r => r.Id).Concat(assignments.Values).ToArray();
        var done = (await db.PublishedEvents.IgnoreQueryFilters().AsNoTracking()
            .Where(e => ids.Contains(e.SourceId)).Select(e => new { e.EventType, e.SourceId }).ToListAsync(ct))
            .Select(e => (e.EventType, e.SourceId)).ToHashSet();
        var sent = 0;

        foreach (var row in rows)
        {
            var name = row.Title.Length <= 120 ? row.Title : row.Title[..120];
            var created = row.CreatedAtUtc > since && row.CreatedAtUtc <= now;
            var confirmed = row.Status == InquiryStatus.Confirmed && row.ConfirmedAtUtc > since && row.ConfirmedAtUtc <= now;
            var message = $"{row.ClientName} · {row.EstimatedGuests} personas, {row.DesiredDate:dd/MM/yyyy}.";
            var data = new
            {
                title = row.Title,
                type = EventTypeText.Describe(row.EventType, row.CustomTypeName),
                clientName = row.ClientName,
                eventDate = row.DesiredDate,
                guests = row.EstimatedGuests,
                total = row.Net + InquiryRow.TaxesOn(row.Net, row.TaxRatePercent),
                coordinator = row.Coordinator
            };
            var assigned = row.Status != InquiryStatus.Discarded && row.AssignedAtUtc > since && row.AssignedAtUtc <= now;
            var announced = created && !done.Contains((InquiryCreated, row.Id));

            if (announced
                && await emitter.EmitAsync(propertyId, InquiryCreated, row.Id, $"Solicitud de evento: {name}", message, null, row.Id, data, now, ct, row.AssignedToUserId))
                sent++;

            if (assigned && assignments.TryGetValue(row.Id, out var assignment) && !done.Contains((InquiryAssigned, assignment)))
            {
                if (announced)
                    await emitter.ClaimAsync(propertyId, InquiryAssigned, assignment, now, ct);
                else if (await emitter.EmitAsync(propertyId, InquiryAssigned, assignment, $"Te toca este evento: {name}", message, null, row.Id, data, now, ct, row.AssignedToUserId))
                    sent++;
            }

            if (confirmed && !done.Contains((InquiryConfirmed, row.Id))
                && await emitter.EmitAsync(propertyId, InquiryConfirmed, row.Id, $"Evento confirmado: {name}", message, null, row.Id, data, now, ct, row.AssignedToUserId))
                sent++;
        }

        return sent;
    }

    /// <summary>El equipaje que se recibió o se entregó.</summary>
    private async Task<int> LuggageAsync(AppDbContext db, Guid propertyId, DateTime since, DateTime now, CancellationToken ct)
    {
        var rows = await db.LuggageTickets.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.PropertyId == propertyId
                && (t.ReceivedAtUtc > since && t.ReceivedAtUtc <= now || t.DeliveredAtUtc > since && t.DeliveredAtUtc <= now))
            .Select(t => new { t.Id, t.Code, t.GuestName, t.ReceivedAtUtc, t.DeliveredAtUtc, t.PartialReason, Pieces = t.Pieces.Count })
            .ToListAsync(ct);

        var due = rows
            .Where(r => r.ReceivedAtUtc > since && r.ReceivedAtUtc <= now)
            .Select(r => (Row: r, Source: r.Id, At: r.ReceivedAtUtc, Status: "stored"))
            .Concat(rows
                .Where(r => r.DeliveredAtUtc > since && r.DeliveredAtUtc <= now)
                .Select(r => (Row: r, Source: EventEmitter.SourceOf(r.Id, "delivered"), At: r.DeliveredAtUtc!.Value, Status: r.PartialReason is null ? "delivered" : "partial")))
            .OrderBy(x => x.At)
            .ToList();
        var done = await emitter.DoneAsync(LuggageUpdated, due.Select(x => x.Source), ct);
        var sent = 0;

        foreach (var (row, source, _, status) in due.Where(x => !done.Contains(x.Source)))
        {
            var title = status switch
            {
                "stored" => $"Equipaje {row.Code} registrado",
                "partial" => $"Equipaje {row.Code} entregado incompleto",
                _ => $"Equipaje {row.Code} entregado"
            };

            if (await emitter.EmitAsync(propertyId, LuggageUpdated, source, title, $"{row.GuestName} · {(row.Pieces == 1 ? "1 pieza" : $"{row.Pieces} piezas")}.",
                row.Code, row.Id, new { ticketCode = row.Code, guestName = row.GuestName, pieces = row.Pieces, status }, now, ct))
                sent++;
        }

        return sent;
    }

    /// <summary>Las unidades que quedaron listas hace un momento y siguen así.</summary>
    private async Task<int> ReadyUnitsAsync(AppDbContext db, Guid propertyId, DateTime since, DateTime now, CancellationToken ct)
    {
        var until = now - ReadyDelay;
        var rows = await db.UnitCleanings.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId && c.ReadyAtUtc > since && c.ReadyAtUtc <= until
                && !db.UnitCleanings.IgnoreQueryFilters().Any(o => o.UnitId == c.UnitId && o.ReadyAtUtc == null))
            .OrderBy(c => c.ReadyAtUtc)
            .Join(db.Units.IgnoreQueryFilters(), c => c.UnitId, u => u.Id, (c, u) => new { c.Id, UnitId = u.Id, u.Name, u.Slug })
            .ToListAsync(ct);
        var done = await emitter.DoneAsync(UnitReady, rows.Select(r => r.Id), ct);
        var sent = 0;

        foreach (var row in rows.Where(r => !done.Contains(r.Id)))
        {
            if (await emitter.EmitAsync(propertyId, UnitReady, row.Id, $"{row.Name} está lista", "Limpieza terminada. Ya puede recibir huéspedes.",
                null, row.UnitId, new { unitCode = row.Slug, unit = row.Name, status = "ready" }, now, ct))
                sent++;
        }

        return sent;
    }

    private Task<bool> PublishAsync(Guid propertyId, Due item, E.Booking booking, DateTime now, CancellationToken ct)
    {
        var (title, message, data) = Describe(item, booking);
        return emitter.EmitAsync(propertyId, item.EventKey, item.SourceId, title, message, booking.BookingCode, booking.Id, data, now, ct);
    }

    private static (string Title, string Message, object Data) Describe(Due item, E.Booking booking)
    {
        var guest = booking.Guest is { } g ? AutomationReader.GuestName(g.FirstName, g.LastName) : "";
        var unit = booking.Unit?.Name ?? "";
        var stay = $"{unit}, del {booking.CheckIn:dd/MM} al {booking.CheckOut:dd/MM}";
        var who = guest.Length > 0 ? $"{guest} · {stay}." : $"{stay}.";

        if (item.Provider is { } provider)
        {
            var refund = item.EventKey == "payment.refunded";
            return (refund ? $"Reembolso de la reserva {booking.BookingCode}" : $"Pago recibido de la reserva {booking.BookingCode}",
                $"{item.Amount:N2} {item.Currency} · {who}",
                new
                {
                    bookingCode = booking.BookingCode,
                    guestName = guest,
                    unit,
                    amount = item.Amount,
                    currency = item.Currency,
                    method = provider.ToString().ToLowerInvariant(),
                    balance = booking.TotalAmount - booking.PaidAmount
                });
        }

        var title = item.EventKey switch
        {
            "booking.confirmed" => $"Reserva {booking.BookingCode} confirmada",
            "booking.cancelled" => $"Reserva {booking.BookingCode} cancelada",
            _ => $"Nueva solicitud de reserva {booking.BookingCode}"
        };

        return (title, who, new
        {
            bookingCode = booking.BookingCode,
            guestName = guest,
            unit,
            arrivalDate = booking.CheckIn,
            departureDate = booking.CheckOut,
            status = booking.Status.ToString().ToLowerInvariant(),
            total = booking.TotalAmount,
            currency = booking.Currency.Trim()
        });
    }

}

/// <summary>Cada minuto emite lo nuevo y los avisos del día, y vuelve a intentar los webhooks que no llegaron.</summary>
public sealed class AutomationWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<AutomationWorker> log) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<BookingEventPublisher>().RunAsync(stoppingToken);
                await scope.ServiceProvider.GetRequiredService<DailyEventPublisher>().RunAsync(stoppingToken);
                await scope.ServiceProvider.GetRequiredService<WebhookRetrier>().RunAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Falló la pasada de los eventos automáticos; se reintenta en un minuto.");
            }
        }
    }
}
