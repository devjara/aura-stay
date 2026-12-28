using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Zone.Models;
using Xunit;

namespace AuraStay.Tests.Pricing;

public sealed class ZoneRivalTests
{
    private static readonly DateOnly Today = new(2034, 6, 1);
    private static readonly Guid Rival = Guid.NewGuid();

    /// <summary>El propio va primero y todos se miden contra el más alto.</summary>
    [Fact]
    public void Everyone_is_measured_against_the_highest()
    {
        var rivals = ZoneRival.From(Board(1000m, 1500m, [Post(Rival, true, "Fogata"), Post(Rival, false, "Fogata")]));

        Assert.Equal(["Tú", "Villa Pino"], rivals.Select(r => r.Name));
        Assert.Equal([50, 0, 0], rivals[0].Measures.Select(m => m.Share));
        Assert.Equal([100, 100, 50], rivals[1].Measures.Select(m => m.Share));
        Assert.Equal((-1, 1), (rivals[0].Trend, rivals[1].Trend));
        Assert.Equal("Fogata", rivals[1].Best);
    }

    /// <summary>Sin precio ni publicaciones no se inventa un número.</summary>
    [Fact]
    public void Missing_data_is_shown_as_missing()
    {
        var rivals = ZoneRival.From(Board(null, null, []));

        Assert.Equal("—", rivals[0].Measures[0].Value);
        Assert.All(rivals, r => Assert.Equal(("0", "—"), (r.Measures[1].Value, r.Measures[2].Value)));
        Assert.Equal(0, rivals[1].Trend);
    }

    private static ZonePostItem Post(Guid competitor, bool video, string topic) => new(Guid.NewGuid(), SocialNetwork.Instagram,
        video ? "https://www.instagram.com/reel/abc123/" : "https://www.instagram.com/p/abc123/", topic, null, false, competitor, Today);

    private static ZoneBoard Board(decimal? own, decimal? typical, IReadOnlyList<ZonePostItem> posts) =>
        new(Today, new(Today.AddDays(-30), Today), null, 1, new(0, 30), null, [], [], [],
            new([new("Villa Pino", 2000m, DateTime.UtcNow, null, Rival)], typical, own, Today, Today.AddDays(2), 0), posts, [], []);
}
