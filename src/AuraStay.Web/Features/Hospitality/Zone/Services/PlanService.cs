using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Automation;
using AuraStay.Web.Features.Events.Leads.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Opportunities.Services;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using AuraStay.Web.Features.Hospitality.Zone.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Zone.Services;

/// <summary>Arma el plan de publicaciones de cada fecha fuerte y guarda lo que ya se publicó.</summary>
public sealed class PlanService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, IEditGuard guard, SessionUser session, TimeProvider clock)
{
    private const int HistoryYears = 3;
    private const int OpeningDays = 14;

    private static readonly BookingSource[] Imported = [BookingSource.BookingIcal, BookingSource.AirbnbIcal, BookingSource.Expedia];

    private DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>Todo lo de la pantalla. <c>null</c> si no hay propiedad en la sesión.</summary>
    public async Task<PlanBoard?> LoadAsync(CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId)
            return null;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var today = Today;
        var since = today.AddYears(-HistoryYears);
        var until = today.AddDays(PlanRules.HorizonDays);

        var units = await db.Units.AsNoTracking()
            .Where(u => u.PropertyId == propertyId && u.Status == UnitStatus.Active)
            .Select(u => new { u.Id, u.Name, u.BasePrice })
            .ToListAsync(ct);
        var events = await db.LocalEvents.AsNoTracking().Where(e => e.PropertyId == propertyId && e.StartDate < until && e.ThroughDate >= since).ToListAsync(ct);
        var currency = await db.Properties.Where(p => p.Id == propertyId).Select(p => p.DefaultCurrency).FirstOrDefaultAsync(ct);
        var dates = events.Select(e => new StrongDate(e.Name, e.StartDate, e.ThroughDate > e.StartDate ? e.ThroughDate : e.StartDate.AddDays(1), e.Demand, e.Id))
            .Concat(currency?.Trim() == "MXN" ? MexicanHolidays.Between(since, until) : [])
            .OrderBy(d => d.From).ToList();
        var past = dates.Where(d => d.From <= today).ToList();
        var coming = dates.Where(d => d.From > today && d.From < until).ToList();

        var stays = (await db.Bookings.AsNoTracking()
                .Where(b => b.PropertyId == propertyId && ReportingService.OccupyingStatuses.Contains(b.Status) && !Imported.Contains(b.Source)
                    && b.CheckIn >= since && b.CheckIn <= today)
                .Select(b => new { b.CreatedAtUtc, b.CheckIn, b.CheckOut })
                .ToListAsync(ct))
            .Select(b => new PastStay(LocalDay(b.CreatedAtUtc), b.CheckIn, b.CheckOut)).ToList();

        var last = coming.Select(d => d.To).Append(today.AddDays(OpeningDays + 2)).Max();
        var busy = (await AutomationReader.BusyAsync(db, propertyId, today, last, ct)).ToLookup(b => b.UnitId);
        var rules = await EventQuote.RulesAsync(db, propertyId, today, last.DayNumber - today.DayNumber, ct);
        var marks = await db.PostPlanMarks.AsNoTracking().Where(m => m.PropertyId == propertyId && m.SeasonStart > today).ToListAsync(ct);
        var topic = await db.ZonePosts.Where(p => p.PropertyId == propertyId && p.Topic != null && p.PostedOn >= today.AddDays(-90))
            .GroupBy(p => p.Topic!).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).Select(g => g.Key).FirstOrDefaultAsync(ct);

        return new PlanBoard(today, units.Count,
        [
            .. coming.Select(date =>
            {
                var free = units.Where(u => !busy[u.Id].Any(b => b.From < date.To && b.To > date.From)).ToList();
                var prices = free.Where(u => u.BasePrice > 0m)
                    .Select(u => BookingQuoteEngine.NightsFor(rules, u.Name, u.BasePrice, date.From, date.To).Max(n => n.Rate)).ToList();
                var lead = PlanRules.Lead(date.Name, past, stays);
                var done = marks.Where(m => m.SeasonStart == date.From && m.SeasonName == date.Name).Select(m => m.Step).ToHashSet();
                var saved = events.FirstOrDefault(e => e.Id == date.LocalEventId);

                return new Season(date.Name, date.From, date.To,
                    saved is null ? null : new(saved.Name, saved.StartDate, saved.ThroughDate, saved.Demand, saved.Place, saved.Details, saved.SourceUrl),
                    date.LocalEventId, lead, free.Count,
                    PlanRules.Steps(date, today, lead.Days, free.Count, prices.Count == 0 ? null : prices.Min(), topic, done));
            })
        ],
        [
            .. Enumerable.Range(1, OpeningDays).Select(i => today.AddDays(i)).Select(from =>
                new OpenNights(from, from.AddDays(2), units.Count(u => !busy[u.Id].Any(b => b.From < from.AddDays(2) && b.To > from))))
        ]);
    }

    /// <summary>Marca o desmarca una publicación del plan. Devuelve el motivo si no se pudo, o <c>null</c>.</summary>
    public async Task<string?> SetDoneAsync(string seasonName, DateOnly seasonStart, Guid? localEventId, PostStep step, bool done, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);

        if (tenant.PropertyId is not { } propertyId)
            return OpportunityService.NoPropertyMessage;

        if (session.Id is not { } actor)
            return EditDeniedException.Text;

        await using var db = await dbFactory.CreateDbContextAsync(ct);

        if (!done)
        {
            await db.PostPlanMarks.Where(m => m.PropertyId == propertyId && m.SeasonStart == seasonStart && m.SeasonName == seasonName && m.Step == step)
                .ExecuteDeleteAsync(ct);
            return null;
        }

        var exists = localEventId is { } id
            ? await db.LocalEvents.AnyAsync(e => e.Id == id && e.PropertyId == propertyId && e.Name == seasonName && e.StartDate == seasonStart, ct)
            : MexicanHolidays.Between(seasonStart, seasonStart.AddDays(1)).Any(d => d.Name == seasonName && d.From == seasonStart);

        if (!exists)
            return "Esa fecha cambió. Revisa el plan otra vez.";

        db.PostPlanMarks.Add(new E.PostPlanMark
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            LocalEventId = localEventId,
            SeasonName = seasonName,
            SeasonStart = seasonStart,
            Step = step,
            DoneByUserId = actor,
            DoneAtUtc = clock.GetUtcNow().UtcDateTime
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (SqlConflicts.IsDuplicate(ex))
        {
        }

        return null;
    }

    private DateOnly LocalDay(DateTime utc) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), clock.LocalTimeZone));
}
