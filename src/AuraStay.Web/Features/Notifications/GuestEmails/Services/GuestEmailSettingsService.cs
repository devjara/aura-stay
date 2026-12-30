using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Properties.Models;
using AuraStay.Web.Features.Notifications.GuestEmails.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Notifications.GuestEmails.Services;

/// <summary>Qué correos recibe el huésped y el mensaje propio de cada uno.</summary>
public sealed class GuestEmailSettingsService(
    IDbContextFactory<AppDbContext> dbFactory,
    ITenantContext tenant,
    SessionUser user,
    IEditGuard guard,
    EmailOutbox outbox,
    IEmailTransport transport,
    TimeProvider clock,
    ILogger<GuestEmailSettingsService> log)
{
    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa en la sesión.");

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    public async Task<GuestEmailStudio> GetAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var propertyId = PropertyId;
        var rules = await GuestEmailStore.RulesAsync(db, propertyId, Now, ct);
        var messages = await GuestEmailStore.Messages(db, propertyId).AsNoTracking().ToListAsync(ct);
        var arrival = rules.First(r => r.Kind == GuestEmailKinds.Arrival);

        var draft = new GuestEmailDraft
        {
            Enabled = rules.ToDictionary(r => r.Kind, r => r.IsEnabled),
            Messages = messages.ToDictionary(m => (m.EventType, m.LanguageCode.Trim()), m => m.BodyTemplate),
            DaysBefore = arrival.DaysBefore ?? GuestEmailDraft.DefaultDays,
            ShowSteps = arrival.ShowSteps
        };

        return new GuestEmailStudio(draft, await GuestEmailStore.PropertyAsync(db, propertyId, path => path, ct),
            await SampleAsync(db, propertyId, ct), await TesterAsync(db, propertyId, ct), transport.SendsForReal, transport.TestInboxUrl,
            await guard.AllowsAsync(ModuleAccess.Notifications));
    }

    /// <summary>Guarda todo junto. Un correo que se enciende cuenta desde ahora: no sale por lo que ya había pasado.</summary>
    public async Task SaveAsync(GuestEmailDraft draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);

        if (!GuestEmailDraft.DayOptions.Contains(draft.DaysBefore))
            throw new InvalidOperationException("Elige cuántos días antes sale el correo de llegada.");

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var propertyId = PropertyId;
        var now = Now;
        var rules = await GuestEmailStore.RulesAsync(db, propertyId, now, ct);

        foreach (var rule in rules)
        {
            var enabled = draft.Enabled.GetValueOrDefault(rule.Kind);
            if (enabled && !rule.IsEnabled)
                rule.EnabledSinceUtc = now;

            rule.IsEnabled = enabled;

            if (rule.Kind == GuestEmailKinds.Arrival)
            {
                rule.DaysBefore = draft.DaysBefore;
                rule.ShowSteps = draft.ShowSteps;
            }

            if (db.Entry(rule).State == EntityState.Modified)
            {
                rule.UpdatedAtUtc = now;
                rule.UpdatedByUserId = user.Id;
            }
        }

        var saved = await GuestEmailStore.Messages(db, propertyId).ToListAsync(ct);

        foreach (var kind in GuestEmailKinds.All.Select(k => k.Kind))
        {
            foreach (var language in PropertyLanguages.All.Select(l => l.Code))
            {
                var row = saved.FirstOrDefault(m => m.EventType == kind && m.LanguageCode.Trim() == language);
                var text = InputSanitizer.MultilineText(draft.MessageOf(kind, language), GuestEmailDraft.MessageMax);

                if (string.IsNullOrWhiteSpace(text))
                {
                    if (row is not null)
                        db.NotificationTemplates.Remove(row);
                }
                else if (row is not null)
                {
                    row.BodyTemplate = text;
                }
                else
                {
                    db.NotificationTemplates.Add(new E.NotificationTemplate
                    {
                        Id = Guid.CreateVersion7(),
                        PropertyId = propertyId,
                        EventType = kind,
                        Channel = NotifyChannel.Email,
                        LanguageCode = language,
                        BodyTemplate = text
                    });
                }
            }
        }

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlConflicts.IsRace(ex))
        {
            throw new InvalidOperationException("Otra persona guardó estos correos a la vez. Recarga la página y vuelve a intentarlo.");
        }

        log.LogInformation("Correos al huésped guardados por {Usuario}.", user.Id);
    }

    /// <summary>Manda a quien está en sesión el correo que está viendo, con datos de ejemplo. Devuelve a qué dirección.</summary>
    public async Task<string> SendTestAsync(string kind, string language, GuestEmailDraft draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Notifications);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var propertyId = PropertyId;
        var address = await TesterAsync(db, propertyId, ct)
            ?? throw new InvalidOperationException("Tu usuario no tiene un correo al cual mandar la prueba.");

        var property = await GuestEmailStore.PropertyAsync(db, propertyId, outbox.Link, ct);
        var message = InputSanitizer.MultilineText(draft.MessageOf(kind, language), GuestEmailDraft.MessageMax) ?? "";
        var stay = SampleFor(kind, await SampleAsync(db, propertyId, ct), draft.DaysBefore);
        var content = GuestEmailTemplate.Build(kind, language, property, stay, new(message, draft.ShowSteps));

        await outbox.EnqueueAsync(propertyId, GuestEmailKinds.Test, address, user.FullName, content, null, null, ct);
        return address;
    }

    /// <summary>La estancia de ejemplo, con la llegada a los días que se eligieron.</summary>
    public static GuestEmailStay SampleFor(string kind, GuestEmailStay sample, int daysBefore)
    {
        if (kind != GuestEmailKinds.Arrival)
            return sample;

        var checkIn = sample.CheckIn.AddDays(daysBefore - sample.DaysLeft);
        return sample with { CheckIn = checkIn, CheckOut = checkIn.AddDays(sample.Nights), DaysLeft = daysBefore };
    }

    private async Task<string?> TesterAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        if (user.Id is not { } id)
            return null;

        var email = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Id == id && u.IsActive && (u.PropertyId == propertyId || u.Role == UserRole.SuperAdmin))
            .Select(u => u.Email)
            .FirstOrDefaultAsync(ct);
        return string.IsNullOrWhiteSpace(email) ? null : email;
    }

    private async Task<GuestEmailStay> SampleAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        const int days = 14;
        var house = await db.Properties.IgnoreQueryFilters().AsNoTracking().Where(p => p.Id == propertyId)
            .Select(p => new { p.CheckInTime, p.CheckOutTime, p.DefaultCurrency, p.BookingCodeLetters, p.BookingCodeWithYear })
            .FirstAsync(ct);
        var unit = await db.Units.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId && !u.IsDeleted)
            .OrderBy(u => u.Name).Select(u => u.Name).FirstOrDefaultAsync(ct);
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var checkIn = today.AddDays(days);

        return new GuestEmailStay(new BookingCodeFormat(house.BookingCodeLetters, house.BookingCodeWithYear).Code(today.Year, 12),
            "Ana", unit ?? "Tu alojamiento", checkIn, checkIn.AddDays(3), house.CheckInTime, house.CheckOutTime, 2, 0,
            house.DefaultCurrency.Trim(), 6000m, 3000m)
        {
            Payment = 3000m, DaysLeft = days,
            Event = new(PrivateEventType.Wedding, null, today.AddDays(90), 80, user.FullName)
        };
    }
}
