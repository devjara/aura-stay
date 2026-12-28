using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Opportunities.Services;
using AuraStay.Web.Features.Hospitality.Zone.Models;
using AuraStay.Web.Features.Hospitality.Zone.Services;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace AuraStay.Tests.Pricing;

/// <summary>
/// El plan de publicaciones contra SQL Server. El reloj está en 2036 para no cruzarse con lo sembrado.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class PlanSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.PostPlanMarks.IgnoreQueryFilters().ExecuteDeleteAsync();
        await db.LocalEvents.IgnoreQueryFilters().ExecuteDeleteAsync();
    }

    /// <summary>Marcar dos veces a la vez deja una marca, y se puede deshacer.</summary>
    [Fact]
    public async Task A_post_is_marked_once_and_can_be_undone()
    {
        var (plan, _) = Stores();
        var season = (await plan.LoadAsync())!.Seasons.First(s => s.LocalEventId is null);

        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(() => plan.SetDoneAsync(season.Name, season.From, null, PostStep.Arrive, true))));
        Assert.All(results, Assert.Null);
        Assert.True((await SeasonAsync(plan, season.Name)).Steps.Single(s => s.Step == PostStep.Arrive).IsDone);

        await using (var db = database.CreateContext())
            Assert.Equal(1, await db.PostPlanMarks.IgnoreQueryFilters().CountAsync());

        Assert.Null(await plan.SetDoneAsync(season.Name, season.From, null, PostStep.Arrive, false));
        Assert.False((await SeasonAsync(plan, season.Name)).Steps.Single(s => s.Step == PostStep.Arrive).IsDone);
        Assert.NotNull(await plan.SetDoneAsync("Inventada", season.From, null, PostStep.Arrive, true));
    }

    /// <summary>Si la feria cambia de día, su plan se mueve y conserva lo publicado; si se quita, se va con ella.</summary>
    [Fact]
    public async Task The_plan_follows_the_fair()
    {
        var (plan, events) = Stores();
        var draft = new LocalEventDraft("Feria del pueblo", new(2036, 7, 10), new(2036, 7, 14), DemandLevel.High, " Centro ", "Música", "https://example.com/feria");
        Assert.Null(await events.AddLocalEventAsync(draft));
        Assert.NotNull(await events.AddLocalEventAsync(draft));
        Assert.NotNull(await events.AddLocalEventAsync(draft with { Name = "Otra", SourceUrl = "javascript:alert(1)" }));

        var season = await SeasonAsync(plan, draft.Name);
        Assert.Equal(("Centro", "https://example.com/feria"), (season.Event!.Place, season.Event.SourceUrl));
        Assert.Null(await plan.SetDoneAsync(season.Name, season.From, season.LocalEventId, PostStep.Arrive, true));

        Assert.Null(await events.SaveLocalEventAsync(season.LocalEventId, draft with { Name = "Feria grande", From = new(2036, 7, 12) }));
        var moved = await SeasonAsync(plan, "Feria grande");
        Assert.Equal((season.LocalEventId, new DateOnly(2036, 7, 12)), (moved.LocalEventId, moved.From));
        Assert.True(moved.Steps.Single(s => s.Step == PostStep.Arrive).IsDone);
        Assert.Equal(new DateOnly(2036, 7, 11), moved.Steps.Single(s => s.Step == PostStep.Arrive).On);

        Assert.Null(await events.RemoveLocalEventAsync(moved.LocalEventId!.Value));
        await using var db = database.CreateContext();
        Assert.Empty(await db.PostPlanMarks.IgnoreQueryFilters().ToListAsync());
    }

    private static async Task<Season> SeasonAsync(PlanService plan, string name) => Assert.Single((await plan.LoadAsync())!.Seasons, s => s.Name == name);

    private (PlanService Plan, OpportunityService Events) Stores()
    {
        var session = TestSession.For(SeedIds.Reception);
        Assert.NotNull(session.Id);
        var (factory, tenant, clock) = (new SqlContextFactory(database), new FixedProperty(), new FixedClock());
        return (new(factory, tenant, TestGuard.Allow, session, clock), new(factory, tenant, TestGuard.Allow, session, clock));
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2036, 6, 5, 18, 0, 0, TimeSpan.Zero);
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
