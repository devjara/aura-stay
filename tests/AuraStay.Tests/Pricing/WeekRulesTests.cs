using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Zone.Models;
using AuraStay.Web.Features.Hospitality.Zone.Services;
using Xunit;

namespace AuraStay.Tests.Pricing;

/// <summary>
/// Qué se sugiere hacer esta semana.
/// </summary>
public sealed class WeekRulesTests
{
    private static readonly DateOnly Today = new(2034, 6, 1);
    private static readonly MarketView NoMarket = new([], null, 1000m, new(2034, 6, 9), new(2034, 6, 11), 0);

    /// <summary>Sin datos no se inventa nada.</summary>
    [Fact]
    public void Nothing_is_suggested_without_data() => Assert.Empty(WeekRules.Tips(new(Today, 4, [], []), NoMarket));

    /// <summary>Entre dos fechas gana la que pide publicar antes, y una llena no cuenta.</summary>
    [Fact]
    public void The_season_that_needs_a_post_first_wins()
    {
        var tip = Assert.Single(WeekRules.Tips(new(Today, 4, [Season("Llena", 5, 0), Season("Lejana", 60, 3), Season("Cercana", 10, 2)], []), NoMarket));
        Assert.Equal("Cercana: faltan 10 días", tip.Title);
        Assert.EndsWith("from=2034-06-11", tip.Href);
    }

    /// <summary>El consejo de precio mira también si se está vendiendo.</summary>
    [Theory]
    [InlineData(1200, 80, "Cobras $200", "Puedes mantenerlo")]
    [InlineData(1200, 20, "Cobras $200", "Baja un poco")]
    [InlineData(800, 80, "menos", "margen para subir")]
    [InlineData(800, 20, "menos", "Publica que hay lugar")]
    [InlineData(1020, 20, "parecido", "Destaca")]
    public void The_price_advice_depends_on_sales(int own, int occupancy, string title, string advice)
    {
        var tip = Assert.Single(WeekRules.Tips(new(Today, 4, [], []), NoMarket with { Own = own, Typical = 1000m, Occupancy = occupancy }));
        Assert.Contains(title, tip.Title);
        Assert.Contains(advice, tip.Advice);
    }

    /// <summary>Las noches flojas son las de más lugar, fuera de una fecha fuerte y con al menos la mitad libre.</summary>
    [Fact]
    public void Quiet_nights_skip_strong_dates_and_busy_ones()
    {
        OpenNights[] nights = [Nights(2, 1), Nights(4, 3), Nights(10, 4)];
        var tips = WeekRules.Tips(new(Today, 4, [Season("Feria", 10, 0)], nights), NoMarket);
        Assert.Contains("3 de 4", Assert.Single(tips).Title);
        Assert.Empty(WeekRules.Tips(new(Today, 4, [], [Nights(2, 1)]), NoMarket));
    }

    private static OpenNights Nights(int days, int free) => new(Today.AddDays(days), Today.AddDays(days + 2), free);

    private static Season Season(string name, int days, int free)
    {
        var date = new StrongDate(name, Today.AddDays(days), Today.AddDays(days + 3), DemandLevel.High);
        return new(name, date.From, date.To, null, null, new(21, LeadSource.Default, 0), free, PlanRules.Steps(date, Today, 21, free, null, null, new HashSet<PostStep>()));
    }
}
