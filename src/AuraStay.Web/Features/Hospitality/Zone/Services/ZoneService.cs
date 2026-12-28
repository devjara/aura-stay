using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Opportunities.Services;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using AuraStay.Web.Features.Hospitality.Zone.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Zone.Services;

/// <summary>
/// Reúne la ocupación propia, los precios de la zona y las publicaciones guardadas. Los métodos que escriben devuelven el motivo si algo no se pudo, o <c>null</c>.
/// </summary>
public sealed class ZoneService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, IEditGuard guard, OpportunityService market, TimeProvider clock)
{
    public const int MaxDays = 366;
    public const int MaxPosts = 300;
    public const int MaxFollowed = 40;
    public const string BadLinkMessage = "Pega el enlace de una publicación de Instagram, Facebook o TikTok.";
    public const string RepeatedLinkMessage = "Esa publicación ya está guardada.";

    public DateOnly Today => DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

    /// <summary>Todo lo de la pantalla. <c>null</c> si no hay propiedad en la sesión.</summary>
    public async Task<ZoneBoard?> LoadAsync(ZoneRange range, ZoneComparison comparison, CancellationToken ct = default)
    {
        if (range.Days is <= 0 or > MaxDays)
            throw new ArgumentOutOfRangeException(nameof(range));

        if (tenant.PropertyId is not { } propertyId || await market.LoadMarketAsync(ct) is not { } prices)
            return null;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var units = await db.Units.CountAsync(u => u.PropertyId == propertyId && u.Status == UnitStatus.Active, ct);
        var compared = ZoneRules.Compared(range, comparison);
        var first = await Stays(db, propertyId).MinAsync(b => (DateOnly?)b.CheckIn, ct);

        if (first is null || first > compared?.From)
            compared = null;

        var sold = ZoneRules.SoldByNight(range, await StaysAsync(db, propertyId, range, ct));
        var before = compared is { } earlier ? ZoneRules.SoldByNight(earlier, await StaysAsync(db, propertyId, earlier, ct)) : null;
        var dates = await DatesAsync(db, propertyId, range, ct);

        var posts = await db.ZonePosts.AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.PostedOn >= range.From && p.PostedOn < range.To)
            .OrderByDescending(p => p.PostedOn).ThenByDescending(p => p.CreatedAtUtc)
            .Take(MaxPosts)
            .Select(p => new ZonePostItem(p.Id, p.Network, p.Url, p.Topic, p.Note, p.IsOwn, p.CompetitorId, p.PostedOn))
            .ToListAsync(ct);
        var followed = await db.FollowedSources.AsNoTracking()
            .Where(f => f.PropertyId == propertyId)
            .OrderBy(f => f.IsHashtag).ThenBy(f => f.Handle)
            .Select(f => new FollowedItem(f.Id, f.Network, f.Handle, f.IsHashtag))
            .ToListAsync(ct);
        var topics = await db.ZonePosts.Where(p => p.PropertyId == propertyId && p.Topic != null).Select(p => p.Topic!).Distinct().OrderBy(t => t).ToListAsync(ct);

        return new ZoneBoard(Today, range, compared, units, new(sold.Sum(), units * range.Days),
            before is null ? null : new(before.Sum(), units * range.Days),
            ZoneRules.Nights(range, units, sold, before), dates, ZoneRules.Peaks(range, dates, sold, units), prices, posts, followed, topics);
    }

    /// <summary>Guarda el enlace a una publicación. No descarga nada de ella.</summary>
    public async Task<string?> AddPostAsync(ZonePostDraft draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);

        if (tenant.PropertyId is not { } propertyId)
            return OpportunityService.NoPropertyMessage;

        if (SocialLink.Parse(draft.Url) is not { } link)
            return BadLinkMessage;

        if (draft.PostedOn > Today || draft.PostedOn < Today.AddYears(-5))
            return "Elige el día en que se publicó, de hoy hacia atrás.";

        await using var db = await dbFactory.CreateDbContextAsync(ct);

        if (draft.CompetitorId is { } competitor && !await db.Competitors.AnyAsync(c => c.Id == competitor && c.PropertyId == propertyId, ct))
            return "Ese competidor ya no está en tu lista. Elige otro.";

        if (await db.ZonePosts.AnyAsync(p => p.PropertyId == propertyId && p.Url == link.Url, ct))
            return RepeatedLinkMessage;

        db.ZonePosts.Add(new E.ZonePost
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            Network = link.Network,
            Url = link.Url,
            Topic = InputSanitizer.Text(draft.Topic, 40),
            Note = InputSanitizer.Text(draft.Note, 200),
            IsOwn = draft.IsOwn,
            CompetitorId = draft.IsOwn ? null : draft.CompetitorId,
            PostedOn = draft.PostedOn,
            CreatedAtUtc = clock.GetUtcNow().UtcDateTime
        });
        return await TrySaveAsync(db, RepeatedLinkMessage, ct);
    }

    public async Task<string?> RemovePostAsync(Guid id, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.ZonePosts.Where(p => p.Id == id && p.PropertyId == tenant.PropertyId).ExecuteDeleteAsync(ct);
        return null;
    }

    /// <summary>Anota una cuenta, o un hashtag si empieza con «#».</summary>
    public async Task<string?> AddFollowedAsync(SocialNetwork network, string text, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);

        if (tenant.PropertyId is not { } propertyId)
            return OpportunityService.NoPropertyMessage;

        var clean = InputSanitizer.Text(text, 90) ?? "";
        var isHashtag = clean.StartsWith('#');
        var handle = clean.TrimStart('#', '@');

        if (handle.Length is 0 or > 80 || !handle.All(c => char.IsLetterOrDigit(c) || c is '_' or '.' or '-'))
            return "Escribe solo el nombre, sin espacios: @cuenta o #hashtag.";

        await using var db = await dbFactory.CreateDbContextAsync(ct);

        if (await db.FollowedSources.CountAsync(f => f.PropertyId == propertyId, ct) >= MaxFollowed)
            return $"Puedes seguir hasta {MaxFollowed}. Quita alguna primero.";

        const string repeated = "Ya la sigues.";

        if (await db.FollowedSources.AnyAsync(f => f.PropertyId == propertyId && f.Network == network && f.IsHashtag == isHashtag && f.Handle == handle, ct))
            return repeated;

        db.FollowedSources.Add(new E.FollowedSource { Id = Guid.CreateVersion7(), PropertyId = propertyId, Network = network, Handle = handle, IsHashtag = isHashtag });
        return await TrySaveAsync(db, repeated, ct);
    }

    public async Task<string?> RemoveFollowedAsync(Guid id, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.FollowedSources.Where(f => f.Id == id && f.PropertyId == tenant.PropertyId).ExecuteDeleteAsync(ct);
        return null;
    }

    private static async Task<string?> TrySaveAsync(AppDbContext db, string repeated, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateException ex) when (SqlConflicts.IsDuplicate(ex))
        {
            return repeated;
        }
    }

    /// <summary>Las estancias que cuentan como ocupación, igual que en Reportes.</summary>
    private static IQueryable<E.Booking> Stays(AppDbContext db, Guid propertyId) => db.Bookings.AsNoTracking()
        .Where(b => b.PropertyId == propertyId && ReportingService.OccupyingStatuses.Contains(b.Status) && b.Unit!.Status == UnitStatus.Active);

    private static Task<List<ZoneStay>> StaysAsync(AppDbContext db, Guid propertyId, ZoneRange range, CancellationToken ct) =>
        Stays(db, propertyId).Where(b => b.CheckIn < range.To && b.CheckOut > range.From)
            .Select(b => new ZoneStay(b.UnitId, b.CheckIn, b.CheckOut)).ToListAsync(ct);

    private static async Task<IReadOnlyList<StrongDate>> DatesAsync(AppDbContext db, Guid propertyId, ZoneRange range, CancellationToken ct)
    {
        var local = await db.LocalEvents.AsNoTracking()
            .Where(e => e.PropertyId == propertyId && e.ThroughDate >= range.From && e.StartDate < range.To)
            .ToListAsync(ct);
        var currency = await db.Properties.Where(p => p.Id == propertyId).Select(p => p.DefaultCurrency).FirstOrDefaultAsync(ct);
        var dates = local.Select(e => new StrongDate(e.Name, e.StartDate,
            e.ThroughDate > e.StartDate ? e.ThroughDate : e.StartDate.AddDays(1), e.Demand, e.Id));

        if (currency?.Trim() == "MXN")
            dates = dates.Concat(MexicanHolidays.Between(range.From, range.To));

        return [.. dates.OrderBy(d => d.From)];
    }
}
