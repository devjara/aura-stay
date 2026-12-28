using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Zone.Models;
using AuraStay.Web.Features.Hospitality.Zone.Services;
using Xunit;

namespace AuraStay.Tests.Pricing;

/// <summary>
/// Los enlaces que se pegan y las cuentas de «Tu zona», sin base de datos.
/// </summary>
public sealed class ZoneRulesTests
{
    private static readonly ZoneRange Week = new(new(2034, 3, 6), new(2034, 3, 13));

    /// <summary>La dirección queda limpia y con el reproductor de su red.</summary>
    [Theory]
    [InlineData("https://www.instagram.com/reel/DAbc_12-x/?igsh=abc", "https://www.instagram.com/reel/DAbc_12-x/", "https://www.instagram.com/reel/DAbc_12-x/embed/", true)]
    [InlineData("instagram.com/cabanas.zac/p/DAbc12x", "https://www.instagram.com/p/DAbc12x/", "https://www.instagram.com/p/DAbc12x/embed/", false)]
    [InlineData("https://m.tiktok.com/@cabanas/video/7301234567890123456?_r=1", "https://www.tiktok.com/@cabanas/video/7301234567890123456", "https://www.tiktok.com/player/v1/7301234567890123456", true)]
    [InlineData("https://vm.tiktok.com/ZMabc123/", "https://vm.tiktok.com/ZMabc123/", null, true)]
    [InlineData("https://www.facebook.com/watch/?v=123456&ref=share", "https://www.facebook.com/watch/?v=123456", "https://www.facebook.com/plugins/video.php?href=https%3A%2F%2Fwww.facebook.com%2Fwatch%2F%3Fv%3D123456&show_text=false", true)]
    [InlineData("https://www.facebook.com/turismo/posts/pfbid0abc123?x=1", "https://www.facebook.com/turismo/posts/pfbid0abc123", "https://www.facebook.com/plugins/post.php?href=https%3A%2F%2Fwww.facebook.com%2Fturismo%2Fposts%2Fpfbid0abc123&show_text=true", false)]
    [InlineData("https://www.facebook.com/share/v/1AbCdEf/", "https://www.facebook.com/share/v/1AbCdEf/", null, true)]
    public void A_post_link_is_cleaned(string pasted, string url, string? embed, bool isVideo)
    {
        var link = SocialLink.Parse(pasted);

        Assert.NotNull(link);
        Assert.Equal((url, embed, isVideo), (link.Url, link.EmbedUrl, link.IsVideo));
        Assert.Equal(link.Url, SocialLink.Parse(link.Url)?.Url);
    }

    /// <summary>Un perfil, otro sitio o una dirección disfrazada no se guardan.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("hola")]
    [InlineData("https://www.instagram.com/cabanas/")]
    [InlineData("https://instagram.com.evil.test/p/DAbc12x/")]
    [InlineData("https://www.instagram.com@evil.test/p/DAbc12x/")]
    [InlineData("javascript:alert(1)//www.instagram.com/p/DAbc12x/")]
    [InlineData("https://www.facebook.com/watch/?v=1%22%3E")]
    [InlineData("https://www.youtube.com/watch?v=abc")]
    public void Anything_else_is_rejected(string? pasted) => Assert.Null(SocialLink.Parse(pasted));

    /// <summary>El periodo equivalente dura lo mismo.</summary>
    [Fact]
    public void The_compared_range_has_the_same_length()
    {
        Assert.Equal(new ZoneRange(new(2034, 2, 27), new(2034, 3, 6)), ZoneRules.Compared(Week, ZoneComparison.Previous));
        Assert.Equal(new ZoneRange(new(2033, 3, 6), new(2033, 3, 13)), ZoneRules.Compared(Week, ZoneComparison.LastYear));
        Assert.Equal(2, ZoneRules.Compared(new(new(2032, 2, 29), new(2032, 3, 2)), ZoneComparison.LastYear)!.Value.Days);
        Assert.Null(ZoneRules.Compared(Week, ZoneComparison.None));
    }

    /// <summary>El día de salida no cuenta, y lo que se sale del periodo tampoco.</summary>
    [Fact]
    public void Nights_are_counted_once_per_unit()
    {
        var unit = Guid.NewGuid();
        var sold = ZoneRules.SoldByNight(Week,
        [
            new(unit, new(2034, 3, 1), new(2034, 3, 8)), new(unit, new(2034, 3, 7), new(2034, 3, 9)), new(Guid.NewGuid(), new(2034, 3, 12), new(2034, 3, 20))
        ]);

        Assert.Equal([1, 1, 1, 0, 0, 0, 1], sold);
        Assert.Equal(new ZoneNight(new(2034, 3, 6), 50, 0), ZoneRules.Nights(Week, 2, sold, new int[7])[0]);
        Assert.Equal(0, new ZoneOccupancy(0, 0).Percent);
    }

    /// <summary>La feria se compara con el promedio del periodo y se recorta a él.</summary>
    [Fact]
    public void A_fair_is_compared_with_the_period()
    {
        var peak = Assert.Single(ZoneRules.Peaks(Week,
            [new("Feria", new(2034, 3, 11), new(2034, 3, 15), DemandLevel.High), new("Lejos", new(2034, 5, 1), new(2034, 5, 2), DemandLevel.High)],
            [0, 0, 0, 0, 0, 2, 2], 2));

        Assert.Equal(new ZonePeak("Feria", new(2034, 3, 11), new(2034, 3, 13), 100, 71), peak);
    }
}
