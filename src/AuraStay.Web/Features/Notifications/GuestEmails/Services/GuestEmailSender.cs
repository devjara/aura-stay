using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Validation;
using AuraStay.Web.Features.Notifications.GuestEmails.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Notifications.GuestEmails.Services;

/// <summary>
/// Revisa las reservas y los cobros recientes y deja en la bandeja los correos que tocan. Cada correo lleva una clave única: pasar dos veces no lo repite.
/// </summary>
public sealed class GuestEmailSender(IDbContextFactory<AppDbContext> dbFactory, EmailOutbox outbox, TimeProvider clock, ILogger<GuestEmailSender> log)
{
    /// <summary>Hasta cuándo se avisa de algo que pasó mientras la aplicación estaba detenida.</summary>
    public static readonly TimeSpan CatchUp = TimeSpan.FromDays(2);

    private const int ThanksCatchUpDays = 3;

    /// <summary>Las horas locales en que salen los correos que no responden a algo que acaba de pasar.</summary>
    private const int FirstHour = 9;
    private const int LastHour = 20;

    private sealed record Due(string Kind, Guid BookingId, string Key, decimal Payment = 0m);

    /// <summary>Una pasada por todas las propiedades activas. Devuelve cuántos correos encoló.</summary>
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
                log.LogError(ex, "No se pudieron preparar los correos al huésped de la propiedad {PropertyId}.", id);
            }
        }

        return sent;
    }

    /// <summary>Una pasada por una propiedad.</summary>
    public async Task<int> RunAsync(Guid propertyId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rules = await GuestEmailStore.RulesAsync(db, propertyId, clock.GetUtcNow().UtcDateTime, ct);
        var sent = await InquiriesAsync(db, propertyId, rules.First(r => r.Kind == GuestEmailKinds.Event), ct);
        var due = await NewOnesAsync(db, await DueAsync(db, propertyId, rules, ct), ct);

        if (due.Count == 0)
            return sent;

        var property = await GuestEmailStore.PropertyAsync(db, propertyId, outbox.Link, ct);
        var messages = await GuestEmailStore.Messages(db, propertyId).AsNoTracking().Where(m => m.IsActive)
            .ToDictionaryAsync(m => (m.EventType, m.LanguageCode.Trim()), m => m.BodyTemplate, ct);
        var showSteps = rules.First(r => r.Kind == GuestEmailKinds.Arrival).ShowSteps;
        var ids = due.Select(d => d.BookingId).Distinct().ToArray();
        var bookings = await db.Bookings.IgnoreQueryFilters().AsNoTracking()
            .Include(b => b.Guest).Include(b => b.Unit)
            .Where(b => b.PropertyId == propertyId && ids.Contains(b.Id))
            .ToDictionaryAsync(b => b.Id, ct);
        var house = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == propertyId)
            .Select(p => new { p.CheckInTime, p.CheckOutTime }).FirstAsync(ct);

        var emails = new EmailAttribute();

        foreach (var item in due)
        {
            var booking = bookings[item.BookingId];
            if (booking.Guest is not { } guest || string.IsNullOrWhiteSpace(guest.Email) || !emails.IsValid(guest.Email.Trim().ToLowerInvariant()))
                continue;

            var name = $"{guest.FirstName} {guest.LastName}".Replace("—", "").Trim();
            var language = GuestEmailTexts.For(booking.LanguageCode ?? property.Language).Code;
            var stay = new GuestEmailStay(booking.BookingCode, name, booking.Unit?.Name ?? "", booking.CheckIn, booking.CheckOut,
                booking.CheckInTime ?? house.CheckInTime, booking.CheckOutTime ?? house.CheckOutTime, booking.Adults, booking.Children,
                booking.Currency.Trim(), booking.TotalAmount, booking.PaidAmount)
            {
                Payment = item.Payment,
                DaysLeft = booking.CheckIn.DayNumber - Today.DayNumber
            };

            try
            {
                var content = GuestEmailTemplate.Build(item.Kind, language, property, stay,
                    new(messages.GetValueOrDefault((item.Kind, language), ""), showSteps));
                await outbox.EnqueueAsync(propertyId, item.Kind, guest.Email, name, content, booking.Id, item.Key, ct);
                sent++;
            }
            catch (DbUpdateException ex) when (SqlConflicts.IsDuplicate(ex))
            {
                log.LogDebug("El correo {Key} ya lo había dejado otra pasada.", item.Key);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogError(ex, "No se pudo preparar el correo {Kind} de la reserva {Code}.", item.Kind, booking.BookingCode);
            }
        }

        return sent;
    }

    /// <summary>El acuse de cada solicitud de evento recién registrada, en el idioma del alojamiento. Uno por solicitud.</summary>
    private async Task<int> InquiriesAsync(AppDbContext db, Guid propertyId, E.GuestEmailRule rule, CancellationToken ct)
    {
        if (!rule.IsEnabled)
            return 0;

        var now = clock.GetUtcNow().UtcDateTime;
        var since = rule.EnabledSinceUtc > now - CatchUp ? rule.EnabledSinceUtc : now - CatchUp;
        var today = Today;
        var rows = await db.PrivateEventInquiries.IgnoreQueryFilters().AsNoTracking()
            .Where(i => i.PropertyId == propertyId && i.CreatedAtUtc >= since && i.CreatedAtUtc <= now
                && i.Status != InquiryStatus.Discarded && i.DesiredDate >= today)
            .OrderBy(i => i.CreatedAtUtc)
            .Select(i => new
            {
                i.Id, i.ClientName, i.ClientEmail, i.EventType, i.CustomTypeName, i.DesiredDate, i.EstimatedGuests,
                Coordinator = db.Users.IgnoreQueryFilters().Where(u => u.Id == i.AssignedToUserId).Select(u => u.FullName).FirstOrDefault()
            })
            .ToListAsync(ct);
        var due = (await NewOnesAsync(db, [.. rows.Select(r => new Due(GuestEmailKinds.Event, r.Id, $"{GuestEmailKinds.Event}:{r.Id:N}"))], ct))
            .ToDictionary(d => d.BookingId, d => d.Key);

        if (due.Count == 0)
            return 0;

        var property = await GuestEmailStore.PropertyAsync(db, propertyId, outbox.Link, ct);
        var language = GuestEmailTexts.For(property.Language).Code;
        var message = await GuestEmailStore.Messages(db, propertyId).AsNoTracking()
            .Where(m => m.IsActive && m.EventType == GuestEmailKinds.Event && m.LanguageCode == language)
            .Select(m => m.BodyTemplate).FirstOrDefaultAsync(ct);
        var emails = new EmailAttribute();
        var sent = 0;

        foreach (var row in rows)
        {
            if (!due.TryGetValue(row.Id, out var key) || !emails.IsValid(row.ClientEmail.Trim().ToLowerInvariant()))
                continue;

            var stay = new GuestEmailStay("", row.ClientName, "", row.DesiredDate, row.DesiredDate, default, default, row.EstimatedGuests, 0, "", 0m, 0m)
            {
                Event = new(row.EventType, row.CustomTypeName, row.DesiredDate, row.EstimatedGuests, row.Coordinator)
            };

            try
            {
                var content = GuestEmailTemplate.Build(GuestEmailKinds.Event, language, property, stay, new(message ?? ""));
                await outbox.EnqueueAsync(propertyId, GuestEmailKinds.Event, row.ClientEmail, row.ClientName, content, row.Id, key, ct);
                sent++;
            }
            catch (DbUpdateException ex) when (SqlConflicts.IsDuplicate(ex))
            {
                log.LogDebug("El correo {Key} ya lo había dejado otra pasada.", key);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                log.LogError(ex, "No se pudo preparar el acuse de la solicitud de evento {Id}.", row.Id);
            }
        }

        return sent;
    }

    private DateTimeOffset LocalNow => clock.GetLocalNow();
    private DateOnly Today => DateOnly.FromDateTime(LocalNow.DateTime);
    private DateTime StartUtc(DateOnly day) => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), clock.LocalTimeZone);

    private async Task<List<Due>> DueAsync(AppDbContext db, Guid propertyId, List<E.GuestEmailRule> rules, CancellationToken ct)
    {
        var due = new List<Due>();
        var oldest = clock.GetUtcNow().UtcDateTime - CatchUp;
        var daytime = LocalNow.Hour is >= FirstHour and < LastHour;

        foreach (var rule in rules.Where(r => r.IsEnabled))
        {
            var since = rule.EnabledSinceUtc > oldest ? rule.EnabledSinceUtc : oldest;

            switch (rule.Kind)
            {
                case GuestEmailKinds.Confirmed:
                    due.AddRange(await ChangedToAsync(db, propertyId, rule.Kind, BookingStatus.Confirmed, since, ct));
                    break;
                case GuestEmailKinds.Cancelled:
                    due.AddRange(await ChangedToAsync(db, propertyId, rule.Kind, BookingStatus.Cancelled, since, ct));
                    break;
                case GuestEmailKinds.Payment:
                    due.AddRange(await PaymentsAsync(db, propertyId, since, ct));
                    break;
                case GuestEmailKinds.Arrival when daytime:
                    due.AddRange(await ArrivalsAsync(db, propertyId, rule.DaysBefore ?? GuestEmailDraft.DefaultDays, ct));
                    break;
                case GuestEmailKinds.Thanks when daytime:
                    due.AddRange(await DeparturesAsync(db, propertyId, rule.EnabledSinceUtc, ct));
                    break;
            }
        }

        return due;
    }

    /// <summary>Las reservas que pasaron a un estado hace poco y siguen en él.</summary>
    private async Task<List<Due>> ChangedToAsync(AppDbContext db, Guid propertyId, string kind, BookingStatus status, DateTime since, CancellationToken ct)
    {
        var today = Today;
        var now = clock.GetUtcNow().UtcDateTime;
        var ids = await db.Bookings.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.PropertyId == propertyId && b.Status == status && b.CheckOut >= today && b.GuestId != null
                && db.BookingStatusHistory.Any(h => h.BookingId == b.Id && h.ToStatus == status && h.ChangedAtUtc >= since && h.ChangedAtUtc <= now))
            .Select(b => b.Id)
            .ToListAsync(ct);

        return [.. ids.Select(id => new Due(kind, id, $"{kind}:{id:N}"))];
    }

    private async Task<List<Due>> PaymentsAsync(AppDbContext db, Guid propertyId, DateTime since, CancellationToken ct)
    {
        var floor = since.Date.AddDays(-1);
        var now = clock.GetUtcNow().UtcDateTime;
        var rows = await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.BookingId != null && p.Status == PaymentStatus.Succeeded
                && p.PaymentType != PaymentType.Refund && p.PaidAtUtc >= floor
                && db.Bookings.Any(b => b.Id == p.BookingId && b.Status != BookingStatus.Cancelled && b.GuestId != null))
            .Select(p => new { p.Id, BookingId = p.BookingId!.Value, p.Amount, p.PaidAtUtc })
            .ToListAsync(ct);

        return
        [
            .. rows.Where(p => RegisteredAt(p.Id, p.PaidAtUtc) is var at && at >= since && at <= now)
                .Select(p => new Due(GuestEmailKinds.Payment, p.BookingId, $"{GuestEmailKinds.Payment}:{p.Id:N}", p.Amount))
        ];
    }

    /// <summary>Cuándo se registró un cobro. Un id versión 7 lleva la hora dentro; la fecha del cobro la elige quien lo captura.</summary>
    public static DateTime RegisteredAt(Guid id, DateTime paidAtUtc)
    {
        if (id.Version != 7)
            return paidAtUtc;

        var bytes = id.ToByteArray(bigEndian: true);
        var milliseconds = bytes.Take(6).Aggregate(0L, (sum, b) => (sum << 8) | b);
        return DateTimeOffset.FromUnixTimeMilliseconds(milliseconds).UtcDateTime;
    }

    /// <summary>Las llegadas próximas que ya estaban confirmadas el día en que tocaba avisar.</summary>
    private async Task<List<Due>> ArrivalsAsync(AppDbContext db, Guid propertyId, int days, CancellationToken ct)
    {
        var today = Today;
        var last = today.AddDays(days);
        var rows = await db.Bookings.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.PropertyId == propertyId && b.Status == BookingStatus.Confirmed && b.GuestId != null
                && b.CheckIn > today && b.CheckIn <= last)
            .Select(b => new
            {
                b.Id,
                b.CheckIn,
                ConfirmedAt = db.BookingStatusHistory.Where(h => h.BookingId == b.Id && h.ToStatus == BookingStatus.Confirmed).Max(h => (DateTime?)h.ChangedAtUtc)
            })
            .ToListAsync(ct);

        return
        [
            .. rows.Where(b => b.ConfirmedAt is { } at && at < StartUtc(b.CheckIn.AddDays(-days)))
                .Select(b => new Due(GuestEmailKinds.Arrival, b.Id, $"{GuestEmailKinds.Arrival}:{b.Id:N}"))
        ];
    }

    /// <summary>Quienes salieron ayer, o en los días que la aplicación estuvo detenida.</summary>
    private async Task<List<Due>> DeparturesAsync(AppDbContext db, Guid propertyId, DateTime enabledSince, CancellationToken ct)
    {
        var from = StartUtc(Today.AddDays(-ThanksCatchUpDays));
        var since = enabledSince > from ? enabledSince : from;
        var until = StartUtc(Today);
        var ids = await db.Bookings.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.PropertyId == propertyId && b.Status == BookingStatus.CheckedOut && b.GuestId != null
                && db.BookingStatusHistory.Any(h => h.BookingId == b.Id && h.ToStatus == BookingStatus.CheckedOut && h.ChangedAtUtc >= since && h.ChangedAtUtc < until))
            .Select(b => b.Id)
            .ToListAsync(ct);

        return [.. ids.Select(id => new Due(GuestEmailKinds.Thanks, id, $"{GuestEmailKinds.Thanks}:{id:N}"))];
    }

    private static async Task<List<Due>> NewOnesAsync(AppDbContext db, List<Due> due, CancellationToken ct)
    {
        if (due.Count == 0)
            return due;

        var keys = due.Select(d => d.Key).ToArray();
        var done = await db.EmailMessages.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.DedupKey != null && keys.Contains(m.DedupKey))
            .Select(m => m.DedupKey!)
            .ToListAsync(ct);

        return [.. due.ExceptBy(done, d => d.Key)];
    }
}

/// <summary>El trabajo en segundo plano que llama a <see cref="GuestEmailSender"/> cada minuto.</summary>
public sealed class GuestEmailWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<GuestEmailWorker> log) : BackgroundService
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
                await scope.ServiceProvider.GetRequiredService<GuestEmailSender>().RunAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Falló la pasada de los correos al huésped; se reintenta en un minuto.");
            }
        }
    }
}
