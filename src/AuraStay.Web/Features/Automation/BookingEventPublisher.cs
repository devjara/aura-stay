using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Events.Leads.Models;
using AuraStay.Web.Features.Notifications.Center.Services;
using AuraStay.Web.Features.Notifications.GuestEmails.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Automation;

/// <summary>
/// Revisa las reservas, los cobros y los eventos privados recién guardados y emite su evento por los canales encendidos. Cada uno se apunta antes de emitirse: pasar dos veces no lo repite.
/// </summary>
public sealed class BookingEventPublisher(IDbContextFactory<AppDbContext> dbFactory, NotificationCenterService notifications,
    TimeProvider clock, ILogger<BookingEventPublisher> log)
{
    /// <summary>Hasta cuándo se avisa de algo que pasó mientras la aplicación estaba detenida.</summary>
    public static readonly TimeSpan CatchUp = TimeSpan.FromDays(2);

    /// <summary>Cuánto se guardan los apuntes: más que <see cref="CatchUp"/>, para que nada vuelva a salir.</summary>
    public static readonly TimeSpan Keep = TimeSpan.FromDays(7);

    /// <summary>La fila que dice desde cuándo emite una propiedad.</summary>
    public const string StartMark = "start";

    private const string InquiryCreated = "events.private_inquiry_created";
    private const string InquiryConfirmed = "events.confirmed";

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
            await ClaimAsync(propertyId, StartMark, propertyId, now, ct);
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

    /// <summary>Las solicitudes de evento privado que entraron o se confirmaron.</summary>
    private async Task<int> InquiriesAsync(AppDbContext db, Guid propertyId, DateTime since, DateTime now, CancellationToken ct)
    {
        var rows = await db.PrivateEventInquiries.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.PropertyId == propertyId
                && (i.CreatedAtUtc > since && i.CreatedAtUtc <= now
                    || i.Status == InquiryStatus.Confirmed && i.ConfirmedAtUtc > since && i.ConfirmedAtUtc <= now))
            .Select(i => new { i.Id, i.Title, i.EventType, i.DesiredDate, i.EstimatedGuests, i.ClientName, i.Status, i.CreatedAtUtc, i.ConfirmedAtUtc,
                Net = i.VenueFee + i.Units.Sum(u => u.StayAmount), i.TaxRatePercent })
            .ToListAsync(ct);

        var ids = rows.Select(r => r.Id).ToArray();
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
                type = EventTypeText.Label(row.EventType),
                clientName = row.ClientName,
                eventDate = row.DesiredDate,
                guests = row.EstimatedGuests,
                total = row.Net + InquiryRow.TaxesOn(row.Net, row.TaxRatePercent)
            };

            if (created && !done.Contains((InquiryCreated, row.Id))
                && await EmitAsync(propertyId, InquiryCreated, row.Id, $"Solicitud de evento: {name}", message, null, row.Id, data, now, ct))
                sent++;

            if (confirmed && !done.Contains((InquiryConfirmed, row.Id))
                && await EmitAsync(propertyId, InquiryConfirmed, row.Id, $"Evento confirmado: {name}", message, null, row.Id, data, now, ct))
                sent++;
        }

        return sent;
    }

    private Task<bool> PublishAsync(Guid propertyId, Due item, E.Booking booking, DateTime now, CancellationToken ct)
    {
        var (title, message, data) = Describe(item, booking);
        return EmitAsync(propertyId, item.EventKey, item.SourceId, title, message, booking.BookingCode, booking.Id, data, now, ct);
    }

    /// <summary>Apunta el evento y lo emite. Si falla, borra el apunte para que salga en la próxima pasada.</summary>
    private async Task<bool> EmitAsync(Guid propertyId, string eventKey, Guid sourceId, string title, string message, string? reference,
        Guid entityId, object data, DateTime now, CancellationToken ct)
    {
        if (!await ClaimAsync(propertyId, eventKey, sourceId, now, ct))
            return false;

        try
        {
            await notifications.PublishAsync(propertyId, eventKey, title, message, reference, entityId, data, ct);
            return true;
        }
        catch (Exception ex)
        {
            log.LogError(ex, "No se pudo emitir {Event} de {Reference}; se intenta en la próxima pasada.", eventKey, reference ?? entityId.ToString());
            await using var db = await dbFactory.CreateDbContextAsync(CancellationToken.None);
            await db.PublishedEvents.IgnoreQueryFilters()
                .Where(e => e.EventType == eventKey && e.SourceId == sourceId)
                .ExecuteDeleteAsync(CancellationToken.None);
            return false;
        }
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

    /// <summary>Apunta el evento. Devuelve <c>false</c> si otra pasada ya lo tenía.</summary>
    private async Task<bool> ClaimAsync(Guid propertyId, string eventType, Guid sourceId, DateTime now, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        db.PublishedEvents.Add(new E.PublishedEvent { EventType = eventType, SourceId = sourceId, PropertyId = propertyId, PublishedAtUtc = now });

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex) when (SqlConflicts.IsDuplicate(ex))
        {
            return false;
        }
    }
}

/// <summary>Cada minuto emite lo nuevo y vuelve a intentar los webhooks que no llegaron.</summary>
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
                await scope.ServiceProvider.GetRequiredService<WebhookRetrier>().RunAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Falló la pasada de los eventos automáticos; se reintenta en un minuto.");
            }
        }
    }
}
