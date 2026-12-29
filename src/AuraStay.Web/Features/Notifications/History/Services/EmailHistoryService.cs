using System.Linq.Expressions;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Ui.Paging;
using AuraStay.Web.Features.Notifications.History.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Notifications.History.Services;

/// <summary>Los correos que ha preparado la propiedad y qué pasó con cada uno. Solo lectura.</summary>
public sealed class EmailHistoryService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, TimeProvider clock)
{
    public const int PageSize = 15;

    private const string GuestPrefix = "guest.";

    /// <summary>Una página del historial, de lo más reciente a lo más antiguo.</summary>
    public async Task<EmailHistoryPage> GetAsync(EmailHistoryFilter filter, int page = 1, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(filter);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var propertyId = tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa en la sesión.");
        var scope = Scope(db, propertyId, filter);

        var counts = (await scope
                .GroupBy(m => new
                {
                    m.Status,
                    Simulated = m.ProviderMessageId != null && m.ProviderMessageId.StartsWith(LogEmailTransport.IdPrefix),
                    Trapped = m.ProviderMessageId != null && m.ProviderMessageId.StartsWith(TestInboxTransport.IdPrefix)
                })
                .Select(g => new { g.Key.Status, g.Key.Simulated, g.Key.Trapped, Count = g.Count() })
                .ToListAsync(ct))
            .GroupBy(g => EmailHistoryLabels.Describe(g.Status, g.Simulated, g.Trapped, 0, null).Outcome)
            .ToDictionary(g => g.Key, g => g.Sum(x => x.Count));

        if (filter.Outcome is { } outcome)
            scope = scope.Where(Matches(outcome));

        var total = filter.Outcome is { } picked ? counts.GetValueOrDefault(picked) : counts.Values.Sum();
        var pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
        var current = Math.Clamp(page, 1, pages);
        var first = (current - 1) * PageSize;

        var rows = await scope
            .OrderByDescending(m => m.CreatedAtUtc).ThenByDescending(m => m.Id)
            .Skip(first).Take(PageSize)
            .Select(m => new
            {
                m.Id,
                m.Kind,
                m.ToAddress,
                m.ToName,
                m.Subject,
                m.Status,
                m.Attempts,
                m.LastError,
                m.CreatedAtUtc,
                Simulated = m.ProviderMessageId != null && m.ProviderMessageId.StartsWith(LogEmailTransport.IdPrefix),
                Trapped = m.ProviderMessageId != null && m.ProviderMessageId.StartsWith(TestInboxTransport.IdPrefix),
                Code = db.Bookings.IgnoreQueryFilters()
                    .Where(b => b.Id == m.RelatedEntityId && b.PropertyId == propertyId)
                    .Select(b => b.BookingCode).FirstOrDefault()
            })
            .ToListAsync(ct);

        var items = rows.Select(m =>
        {
            var (result, status, detail) = EmailHistoryLabels.Describe(m.Status, m.Simulated, m.Trapped, m.Attempts, m.LastError);
            var at = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(m.CreatedAtUtc, DateTimeKind.Utc), clock.LocalTimeZone);
            return new EmailHistoryRow(m.Id, m.Kind, m.ToAddress, m.ToName, m.Subject, result, status, detail, at, m.Code);
        }).ToArray();

        return new(new PageSlice<EmailHistoryRow>(items, current, pages, first, total), counts);
    }

    private IQueryable<E.EmailMessage> Scope(AppDbContext db, Guid propertyId, EmailHistoryFilter filter)
    {
        var scope = db.EmailMessages.IgnoreQueryFilters().AsNoTracking().Where(m => m.PropertyId == propertyId);

        if (filter.Days > 0)
        {
            var from = clock.GetUtcNow().UtcDateTime.AddDays(-filter.Days);
            scope = scope.Where(m => m.CreatedAtUtc >= from);
        }

        scope = filter.Audience switch
        {
            EmailAudience.Guests => scope.Where(m => m.Kind.StartsWith(GuestPrefix)),
            EmailAudience.Staff => scope.Where(m => !m.Kind.StartsWith(GuestPrefix)),
            _ => scope
        };

        var search = filter.Search.Trim();

        return search.Length == 0
            ? scope
            : scope.Where(m => m.ToAddress.Contains(search) || m.Subject.Contains(search)
                || (m.ToName != null && m.ToName.Contains(search))
                || db.Bookings.IgnoreQueryFilters().Any(b => b.Id == m.RelatedEntityId && b.PropertyId == propertyId && b.BookingCode.Contains(search)));
    }

    private static Expression<Func<E.EmailMessage, bool>> Matches(EmailOutcome outcome) => outcome switch
    {
        EmailOutcome.Waiting => m => m.Status == EmailStatus.Queued,
        EmailOutcome.Delivered => m => m.Status == EmailStatus.Delivered,
        EmailOutcome.Sent => m => m.Status == EmailStatus.Sent && (m.ProviderMessageId == null || (!m.ProviderMessageId.StartsWith(LogEmailTransport.IdPrefix) && !m.ProviderMessageId.StartsWith(TestInboxTransport.IdPrefix))),
        EmailOutcome.NotSent => m => m.Status == EmailStatus.Sent && m.ProviderMessageId != null && m.ProviderMessageId.StartsWith(LogEmailTransport.IdPrefix),
        EmailOutcome.TestInbox => m => m.Status == EmailStatus.Sent && m.ProviderMessageId != null && m.ProviderMessageId.StartsWith(TestInboxTransport.IdPrefix),
        _ => m => m.Status == EmailStatus.Bounced || m.Status == EmailStatus.Complained || m.Status == EmailStatus.Failed || m.Status == EmailStatus.Suppressed
    };
}
