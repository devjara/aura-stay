using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Opportunities.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Tests.Pricing;

/// <summary>
/// Aprobar, deshacer y sumar lo ganado contra SQL Server. El reloj está en 2034 para no cruzarse con lo sembrado.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class OpportunitySqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private readonly Guid _unit = Guid.CreateVersion7();
    private readonly FixedClock _clock = new(new DateTimeOffset(2034, 6, 5, 18, 0, 0, TimeSpan.Zero));

    public async Task InitializeAsync()
    {
        await using var db = database.CreateContext();
        var category = await db.Units.IgnoreQueryFilters().Where(u => u.PropertyId == SeedIds.Property).Select(u => u.UnitCategoryId).FirstAsync();
        db.Units.Add(new E.Unit
        {
            Id = _unit, PropertyId = SeedIds.Property, UnitCategoryId = category, Name = $"Cabaña de ideas {_unit:N}", Slug = $"ideas-{_unit:N}",
            BasePrice = 1800m, MaxAdults = 4, Status = UnitStatus.Active
        });
        await db.SaveChangesAsync();
    }

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.AuditEntries.IgnoreQueryFilters().Where(a => a.AtUtc >= new DateTime(2034, 1, 1)).ExecuteDeleteAsync();
        await db.PriceDecisions.IgnoreQueryFilters().Where(d => d.UnitId == _unit).ExecuteDeleteAsync();
        await db.RateRules.IgnoreQueryFilters().Where(r => r.UnitId == _unit).ExecuteDeleteAsync();
        await db.Competitors.IgnoreQueryFilters().ExecuteDeleteAsync();
        await db.LocalEvents.IgnoreQueryFilters().ExecuteDeleteAsync();
        await db.ManualBlocks.IgnoreQueryFilters().Where(b => b.UnitId == _unit).ExecuteDeleteAsync();
        await db.Units.IgnoreQueryFilters().Where(u => u.Id == _unit).ExecuteDeleteAsync();
    }

    /// <summary>Dos clics a la vez crean una sola regla, y deshacer la quita.</summary>
    [Fact]
    public async Task Approving_creates_one_rate_rule_and_undoing_removes_it()
    {
        var store = Store();
        await LimitsAsync(store);
        var idea = await IdeaAsync(store);

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => store.SetDecisionAsync(idea.Key, 1500m, true))));
        Assert.Single(results, r => r is null);
        Assert.All(results.Where(r => r is not null), r => Assert.Equal(OpportunityService.StaleMessage, r));

        var rule = Assert.Single(await RulesAsync());
        Assert.Equal((1500m, idea.Key.From, idea.Key.To.AddDays(-1), true), (rule.PriceOverride, rule.StartDate, rule.ThroughDate, rule.IsActive));

        var board = (await store.LoadAsync())!;
        var decided = Assert.Single(board.Decided, d => d.Key.UnitId == _unit);
        Assert.Equal((true, board.Today), (decided.IsApproved, decided.DecidedOn));
        Assert.DoesNotContain(board.Ideas, i => i.Key.UnitId == _unit && i.Key.Kind == PriceIdeaKind.Gap);

        Assert.Null(await store.RemoveDecisionAsync(decided.Id));
        Assert.Empty(await RulesAsync());
        Assert.Equal(idea, await IdeaAsync(store));
    }

    /// <summary>Si la noche se ocupó mientras tanto, o el precio se sale de los límites, no se aprueba.</summary>
    [Fact]
    public async Task Sold_nights_and_prices_out_of_range_are_rejected()
    {
        var store = Store();
        await LimitsAsync(store);
        var idea = await IdeaAsync(store);
        Assert.Contains("1,300", await store.SetDecisionAsync(idea.Key, 1299m, true));

        await using (var db = database.CreateContext())
        {
            db.ManualBlocks.Add(new E.ManualBlock
            {
                Id = Guid.CreateVersion7(), PropertyId = SeedIds.Property, UnitId = _unit, StartDate = idea.Key.From, EndDate = idea.Key.From.AddDays(1),
                Reason = BlockKind.Maintenance, CreatedByUserId = SeedIds.Reception, CreatedAtUtc = DateTime.UtcNow
            });
            await db.SaveChangesAsync();
        }

        Assert.Equal(OpportunityService.StaleMessage, await store.SetDecisionAsync(idea.Key, 1500m, true));
        Assert.Empty(await RulesAsync());
    }

    /// <summary>Los límites rodean la tarifa base.</summary>
    [Fact]
    public async Task Limits_must_surround_the_base_price()
    {
        var store = Store();

        Assert.NotNull(await store.SaveLimitsAsync([new UnitLimits(_unit, "", 1800m, 1900m, 2600m)]));
        Assert.NotNull(await store.SaveLimitsAsync([new UnitLimits(_unit, "", 1800m, 1300m, 1700m)]));
        await LimitsAsync(store);
        Assert.Equal((1300m, 2600m), (await store.LoadAsync())!.Units.Where(u => u.Id == _unit).Select(u => (u.MinPrice!.Value, u.MaxPrice!.Value)).Single());
    }

    /// <summary>Tres precios vigentes dan el típico; pasado un mes dejan de contar.</summary>
    [Fact]
    public async Task Old_competitor_prices_stop_counting()
    {
        var store = Store();
        Assert.NotNull(await store.SaveCompetitorsAsync([new("A", 2000m), new("a", 2100m)]));
        Assert.Null(await store.SaveCompetitorsAsync([new("A", 2000m), new("B", 2100m), new("C", 2400m), new("", 0m)]));
        Assert.Equal(2100m, (await store.LoadAsync())!.Market.Typical);

        _clock.Now = _clock.Now.AddDays(OpportunityService.FreshDays + 1);
        Assert.Null((await store.LoadAsync())!.Market.Typical);
    }

    /// <summary>La feria anotada propone subir; al quitarla, la idea desaparece.</summary>
    [Fact]
    public async Task A_noted_fair_raises_the_price_until_it_is_removed()
    {
        var store = Store();
        await LimitsAsync(store);
        Assert.Null(await store.AddLocalEventAsync(new LocalEventDraft("Feria del pueblo", new(2034, 7, 10), new(2034, 7, 14), DemandLevel.High)));

        var board = (await store.LoadAsync())!;
        var idea = Assert.Single(board.Ideas, i => i.Key.UnitId == _unit && i.Key.Kind == PriceIdeaKind.Fair && i.Title == "Feria del pueblo");
        Assert.Equal((2250m, 4), (idea.Price, idea.Nights));

        Assert.Null(await store.RemoveLocalEventAsync(board.Dates.Single(d => !d.IsHoliday).LocalEventId!.Value));
        Assert.DoesNotContain((await store.LoadAsync())!.Ideas, i => i.Title == "Feria del pueblo");
    }

    private OpportunityService Store()
    {
        var session = TestSession.For(SeedIds.Reception);
        Assert.NotNull(session.Id);
        return new(new SqlContextFactory(database), new FixedProperty(), TestGuard.Allow, session, _clock);
    }

    private async Task LimitsAsync(OpportunityService store) =>
        Assert.Null(await store.SaveLimitsAsync([new UnitLimits(_unit, "", 1800m, 1300m, 2600m)]));

    private async Task<PriceIdea> IdeaAsync(OpportunityService store) =>
        Assert.Single((await store.LoadAsync())!.Ideas, i => i.Key.UnitId == _unit && i.Key.Kind == PriceIdeaKind.Gap);

    private async Task<List<E.RateRule>> RulesAsync()
    {
        await using var db = database.CreateContext();
        return await db.RateRules.IgnoreQueryFilters().AsNoTracking().Where(r => r.UnitId == _unit).ToListAsync();
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
