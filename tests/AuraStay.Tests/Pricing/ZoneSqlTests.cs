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
/// Publicaciones guardadas y cuentas seguidas contra SQL Server. El reloj está en 2035 para no cruzarse con lo sembrado.
/// </summary>
[Collection(SqlCollection.Name)]
public sealed class ZoneSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private const string Reel = "https://www.instagram.com/reel/DZone12345/";
    private static readonly DateOnly Today = new(2035, 6, 5);
    private static readonly ZoneRange Month = new(new(2035, 5, 7), new(2035, 6, 6));

    public Task InitializeAsync() => Task.CompletedTask;

    public async Task DisposeAsync()
    {
        await using var db = database.CreateContext();
        await db.ZonePosts.IgnoreQueryFilters().ExecuteDeleteAsync();
        await db.FollowedSources.IgnoreQueryFilters().ExecuteDeleteAsync();
        await db.Competitors.IgnoreQueryFilters().ExecuteDeleteAsync();
    }

    /// <summary>El mismo enlace, aunque venga con añadidos o dos veces a la vez, se guarda una vez.</summary>
    [Fact]
    public async Task The_same_link_is_saved_once()
    {
        var (store, _) = Stores();
        var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(i => Task.Run(() => store.AddPostAsync(Draft($"{Reel}?igsh={i}")))));

        Assert.Single(results, r => r is null);
        Assert.All(results.Where(r => r is not null), r => Assert.Equal(ZoneService.RepeatedLinkMessage, r));

        var post = Assert.Single((await store.LoadAsync(Month, ZoneComparison.Previous))!.Posts);
        Assert.Equal((Reel, "Fogata", true, Today), (post.Url, post.Topic, post.IsVideo, post.PostedOn));

        Assert.Empty((await store.LoadAsync(new(new(2035, 4, 1), new(2035, 5, 1)), ZoneComparison.None))!.Posts);
        Assert.Null(await store.RemovePostAsync(post.Id));
        Assert.Empty((await store.LoadAsync(Month, ZoneComparison.None))!.Posts);
    }

    /// <summary>Un enlace ajeno, una fecha futura o un competidor que ya no está no se guardan.</summary>
    [Fact]
    public async Task Bad_posts_are_rejected()
    {
        var (store, _) = Stores();

        Assert.Equal(ZoneService.BadLinkMessage, await store.AddPostAsync(Draft("https://example.com/p/DAbc12x")));
        Assert.NotNull(await store.AddPostAsync(Draft(Reel) with { PostedOn = Today.AddDays(1) }));
        Assert.NotNull(await store.AddPostAsync(Draft(Reel) with { CompetitorId = Guid.NewGuid() }));
    }

    /// <summary>Cambiar precios o el orden conserva las publicaciones del competidor; quitarlo las deja sin dueño.</summary>
    [Fact]
    public async Task Posts_follow_their_competitor()
    {
        var (store, prices) = Stores();
        Assert.Null(await prices.SaveCompetitorsAsync([new("A", 2000m, "token-a"), new("B", 2100m), new("C", 2400m)]));
        var board = (await store.LoadAsync(Month, ZoneComparison.None))!;
        var first = board.Market.Competitors.Single(c => c.Name == "A").Id;
        var second = board.Market.Competitors.Single(c => c.Name == "B").Id;
        Assert.Null(await store.AddPostAsync(Draft(Reel) with { CompetitorId = first }));

        Assert.Null(await prices.SaveCompetitorsAsync([new("B", 2500m), new("A nueva", 1900m, "token-a")]));
        board = (await store.LoadAsync(Month, ZoneComparison.None))!;
        Assert.Equal([("A nueva", 1900m, first), ("B", 2500m, second)], board.Market.Competitors.OrderBy(c => c.Name).Select(c => (c.Name, c.Price, c.Id)));
        Assert.Equal("A nueva", board.AuthorOf(board.Posts.Single()));

        Assert.Null(await prices.SaveCompetitorsAsync([new("B", 2500m)]));
        board = (await store.LoadAsync(Month, ZoneComparison.None))!;
        Assert.Null(board.Posts.Single().CompetitorId);
        Assert.Equal("Otra cuenta", board.AuthorOf(board.Posts.Single()));
    }

    /// <summary>Una cuenta y un hashtag con el mismo nombre son dos cosas.</summary>
    [Fact]
    public async Task Accounts_and_hashtags_are_followed_once()
    {
        var (store, _) = Stores();
        Assert.Null(await store.AddFollowedAsync(SocialNetwork.Instagram, "#zacatlan"));
        Assert.Null(await store.AddFollowedAsync(SocialNetwork.Instagram, "@zacatlan"));
        Assert.NotNull(await store.AddFollowedAsync(SocialNetwork.Instagram, " zacatlan "));
        Assert.NotNull(await store.AddFollowedAsync(SocialNetwork.TikTok, "con espacios"));

        var followed = (await store.LoadAsync(Month, ZoneComparison.None))!.Followed;
        Assert.Equal(["@zacatlan", "#zacatlan"], followed.Select(f => f.Label));
        Assert.Null(await store.RemoveFollowedAsync(followed[0].Id));
        Assert.Single((await store.LoadAsync(Month, ZoneComparison.None))!.Followed);
    }

    /// <summary>Sin reservas tan atrás no se compara: un cero parecería una mejora.</summary>
    [Fact]
    public async Task Missing_history_is_not_compared_as_zero()
    {
        var (store, _) = Stores();
        var board = (await store.LoadAsync(new(new(2001, 1, 1), new(2001, 1, 31)), ZoneComparison.LastYear))!;

        Assert.Null(board.Before);
        Assert.Null(board.ComparedRange);
        Assert.All(board.Nights, n => Assert.Null(n.Compared));
        Assert.Contains(board.Dates, d => d.Name == "Año Nuevo");
    }

    private static ZonePostDraft Draft(string url) => new(url, Today, false, null, " Fogata ", null);

    private (ZoneService Zone, OpportunityService Prices) Stores()
    {
        var session = TestSession.For(SeedIds.Reception);
        Assert.NotNull(session.Id);
        var (factory, tenant, clock) = (new SqlContextFactory(database), new FixedProperty(), new FixedClock());
        var prices = new OpportunityService(factory, tenant, TestGuard.Allow, session, clock);
        return (new(factory, tenant, TestGuard.Allow, prices, clock), prices);
    }

    private sealed class FixedClock : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2035, 6, 5, 18, 0, 0, TimeSpan.Zero);
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
