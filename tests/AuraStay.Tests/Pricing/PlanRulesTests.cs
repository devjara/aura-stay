using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Zone.Models;
using AuraStay.Web.Features.Hospitality.Zone.Services;
using Xunit;

namespace AuraStay.Tests.Pricing;

/// <summary>
/// Cuándo y qué publicar antes de una fecha fuerte.
/// </summary>
public sealed class PlanRulesTests
{
    private static readonly StrongDate Fair = new("Feria", new(2034, 6, 30), new(2034, 7, 4), DemandLevel.High);
    private static readonly HashSet<PostStep> Nothing = [];

    /// <summary>Con tiempo de sobra salen las cinco, en orden y contadas desde la anticipación.</summary>
    [Fact]
    public void A_far_date_gets_the_whole_plan()
    {
        var steps = PlanRules.Steps(Fair, new(2034, 4, 1), 21, 3, 1800m, "Fogata", Nothing);

        Assert.Equal(Enum.GetValues<PostStep>(), steps.Select(s => s.Step));
        Assert.Equal([new(2034, 5, 19), new(2034, 5, 31), new(2034, 6, 9), new(2034, 6, 23), new(2034, 6, 29)], steps.Select(s => s.On));
        Assert.Contains("Nos quedan 3 lugares", steps[0].Text);
        Assert.Contains("Fogata", steps[1].Why);
        Assert.Contains("$1,800", steps[2].Text);
    }

    /// <summary>Lo atrasado se junta en una publicación para hoy.</summary>
    [Fact]
    public void Late_posts_become_one_for_today()
    {
        var today = new DateOnly(2034, 6, 15);
        var steps = PlanRules.Steps(Fair, today, 21, 3, null, null, Nothing);

        Assert.Equal([PostStep.Price, PostStep.LastCall, PostStep.Arrive], steps.Select(s => s.Step));
        Assert.Equal(today, steps[0].On);

        steps = PlanRules.Steps(Fair, today, 21, 3, null, null, new HashSet<PostStep> { PostStep.Price });
        Assert.Equal([(PostStep.Show, false), (PostStep.Price, true), (PostStep.LastCall, false), (PostStep.Arrive, false)], steps.Select(s => (s.Step, s.IsDone)));
    }

    /// <summary>Sin lugares libres no se anuncia nada; lo ya publicado sigue a la vista.</summary>
    [Fact]
    public void A_full_house_stops_announcing()
    {
        var steps = PlanRules.Steps(Fair, new(2034, 4, 1), 21, 0, null, null, new HashSet<PostStep> { PostStep.Announce });
        Assert.Equal([PostStep.Announce, PostStep.Arrive], steps.Select(s => s.Step));
    }

    /// <summary>Primero la misma fecha de otros años, luego las demás y al final el valor de costumbre.</summary>
    [Fact]
    public void The_lead_comes_from_the_closest_history()
    {
        StrongDate[] past = [Fair with { From = new(2033, 6, 30), To = new(2033, 7, 4) }, new("Puente", new(2033, 11, 18), new(2033, 11, 21), DemandLevel.Medium)];
        var fair = Enumerable.Range(1, 5).Select(i => new PastStay(new DateOnly(2033, 7, 1).AddDays(-10 * i), new(2033, 7, 1), new(2033, 7, 3))).ToList();
        var bridge = Enumerable.Range(1, 6).Select(_ => new PastStay(new(2033, 11, 15), new(2033, 11, 18), new(2033, 11, 20))).ToList();

        Assert.Equal(new BookingLead(30, LeadSource.SameDate, 5), PlanRules.Lead("feria", past, [.. fair, .. bridge]));
        Assert.Equal(new BookingLead(3, LeadSource.OtherDates, 6), PlanRules.Lead("Feria", past, bridge));
        Assert.Equal(new BookingLead(PlanRules.DefaultLead, LeadSource.Default, 0), PlanRules.Lead("Feria", past, []));
    }
}
