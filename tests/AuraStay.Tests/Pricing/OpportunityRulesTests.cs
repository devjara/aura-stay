using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Opportunities.Services;
using AuraStay.Web.Features.Hospitality.RateRules.Models;
using Xunit;

namespace AuraStay.Tests.Pricing;

/// <summary>
/// De dónde sale cada idea de precio, sin base de datos. El 27 de diciembre de 2026 es domingo.
/// </summary>
public sealed class OpportunityRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 27);
    private static readonly UnitLimits Small = new(Guid.NewGuid(), "Cabaña 1", 1800m, 1300m, 2600m);
    private static readonly UnitLimits Big = new(Guid.NewGuid(), "Cabaña 4", 2200m, 2000m, 2600m);

    /// <summary>Lo que falta poco se rebaja más; lo que falta más días, menos. Son los precios de la maqueta.</summary>
    [Fact]
    public void Empty_nights_get_a_discount_that_grows_as_they_approach()
    {
        var ideas = OpportunityRules.Build(Input([Small, Big], busy:
        [
            (Small.Id, Today, Today.AddDays(2)), (Small.Id, Today.AddDays(4), Today.AddDays(30)),
            (Big.Id, Today, Today.AddDays(5)), (Big.Id, Today.AddDays(9), Today.AddDays(30))
        ]));

        Assert.Equal([(Small.Id, 1450m, 2), (Big.Id, 2000m, 3)], ideas.Select(i => (i.Key.UnitId, i.Price, i.Nights)));
        Assert.Equal(2900m, ideas[0].GainAt(1450m));
        Assert.Equal((1300m, 1800m), (ideas[0].Floor, ideas[0].Ceiling));
        Assert.Equal("Es pasado mañana y sigue libre.", ideas[0].Why);
    }

    /// <summary>Una feria sube 25 % y se queda en el máximo del dueño; una fecha media, 10 %.</summary>
    [Fact]
    public void Strong_dates_raise_the_price_up_to_the_limit()
    {
        var fair = new StrongDate("Feria del pueblo", new(2027, 2, 10), new(2027, 2, 14), DemandLevel.High);
        var holiday = new StrongDate("Benito Juárez", new(2027, 3, 13), new(2027, 3, 15), DemandLevel.Medium);
        var ideas = OpportunityRules.Build(Input([Small, Big], busy: Soon(), dates: [fair, holiday]));

        Assert.Equal([2250m, 2600m, 2000m, 2400m], ideas.Select(i => i.Price));
        Assert.Equal((2250m - 1800m) * 4, ideas[0].GainAt(2250m));
    }

    /// <summary>Sin el límite que hace falta, no se propone nada.</summary>
    [Fact]
    public void Units_without_limits_get_no_ideas()
    {
        var bare = Small with { MinPrice = null, MaxPrice = null };
        var fair = new StrongDate("Feria", Today.AddDays(20), Today.AddDays(24), DemandLevel.High);

        Assert.Empty(OpportunityRules.Build(Input([bare], dates: [fair], market: 3000m)));
    }

    /// <summary>Una fecha fuerte dentro de la semana no se rebaja; si es mañana, ya no se sube.</summary>
    [Fact]
    public void A_strong_date_is_never_discounted_nor_raised_at_the_last_minute()
    {
        var soon = new StrongDate("Año Nuevo", Today.AddDays(3), Today.AddDays(6), DemandLevel.High);
        var tomorrow = new StrongDate("Feria", Today.AddDays(1), Today.AddDays(3), DemandLevel.High);

        var ideas = OpportunityRules.Build(Input([Small], dates: [soon]));
        Assert.Equal([PriceIdeaKind.Gap, PriceIdeaKind.Fair, PriceIdeaKind.Gap], ideas.Select(i => i.Key.Kind));
        Assert.Equal(PriceIdeaKind.Gap, Assert.Single(OpportunityRules.Build(Input([Small], dates: [tomorrow]))).Key.Kind);
    }

    /// <summary>Se compara con la zona solo si el fin de semana ya va medio lleno.</summary>
    [Fact]
    public void The_market_only_raises_weekends_that_are_filling_up()
    {
        var friday = new DateOnly(2027, 1, 1);
        var quiet = Input([Small, Big], busy: Soon(), market: 2050m);
        var filling = Input([Small, Big], busy: [.. Soon(), (Big.Id, friday.AddDays(7), friday.AddDays(9))], market: 2050m);

        Assert.DoesNotContain(OpportunityRules.Build(quiet), i => i.Key.From > Today.AddDays(8));
        var idea = Assert.Single(OpportunityRules.Build(filling), i => i.Key.Kind == PriceIdeaKind.Market);
        Assert.Equal((Small.Id, friday.AddDays(7), 2050m), (idea.Key.UnitId, idea.Key.From, idea.Price));
    }

    /// <summary>Lo aprobado no se vuelve a proponer; descartar una rebaja no impide proponer una subida.</summary>
    [Fact]
    public void Decided_nights_are_left_alone()
    {
        var idea = Assert.Single(OpportunityRules.Build(Input([Small])));
        var approved = new DecidedIdea(Guid.NewGuid(), idea.Key, "Cabaña 1", true, 1600m, idea.CurrentAmount, Today);

        Assert.Empty(OpportunityRules.Build(Input([Small], decided: [approved])));
        Assert.Empty(OpportunityRules.Build(Input([Small], decided: [approved with { IsApproved = false }])));

        var fair = new StrongDate("Feria", Today.AddDays(4), Today.AddDays(7), DemandLevel.High);
        Assert.Equal(PriceIdeaKind.Fair, Assert.Single(OpportunityRules.Build(Input([Small], dates: [fair], decided: [approved with { IsApproved = false }]))).Key.Kind);
    }

    /// <summary>Si una regla ya deja la noche barata o cara, no se propone otra vez.</summary>
    [Fact]
    public void Existing_rates_count_as_the_current_price()
    {
        var rule = new RateRule { Id = Guid.NewGuid(), Name = "Rebaja", UnitName = "Cabaña 1", From = Today, Through = Today.AddDays(30), Days = RuleDays.All, RatePerNight = 1400m, Priority = 5 };

        Assert.Empty(OpportunityRules.Build(Input([Small], rules: [rule])));
    }

    /// <summary>El precio típico es el de en medio y pide tres.</summary>
    [Fact]
    public void The_typical_price_needs_three_competitors()
    {
        Assert.Null(OpportunityRules.Typical([2000m, 2100m]));
        Assert.Equal(2050m, OpportunityRules.Typical([2400m, 2100m, 2050m, 1950m, 1700m]));
        Assert.Equal(2000m, OpportunityRules.Typical([2400m, 2050m, 1950m, 1700m]));
    }

    /// <summary>Los festivos de 2027, comprobados con el calendario.</summary>
    [Fact]
    public void Mexican_holidays_fall_on_the_right_days()
    {
        var dates = MexicanHolidays.Between(new(2027, 1, 10), new(2028, 1, 1)).ToDictionary(d => d.Name, d => (d.From, d.To));

        Assert.Equal((new DateOnly(2027, 1, 29), new DateOnly(2027, 2, 1)), dates["Día de la Constitución"]);
        Assert.Equal((new DateOnly(2027, 3, 12), new DateOnly(2027, 3, 15)), dates["Natalicio de Benito Juárez"]);
        Assert.Equal((new DateOnly(2027, 3, 24), new DateOnly(2027, 3, 28)), dates["Semana Santa"]);
        Assert.Equal((new DateOnly(2027, 11, 12), new DateOnly(2027, 11, 15)), dates["Revolución Mexicana"]);
        Assert.Contains(MexicanHolidays.Between(new(2027, 1, 1), new(2027, 1, 2)), d => d.Name == "Año Nuevo");
    }

    private static (Guid, DateOnly, DateOnly)[] Soon() => [(Small.Id, Today, Today.AddDays(8)), (Big.Id, Today, Today.AddDays(8))];

    private static OpportunityInput Input(IReadOnlyList<UnitLimits> units, IReadOnlyList<RateRule>? rules = null,
        IReadOnlyList<(Guid Unit, DateOnly From, DateOnly To)>? busy = null, IReadOnlyList<StrongDate>? dates = null, decimal? market = null,
        IReadOnlyList<DecidedIdea>? decided = null) =>
        new(Today, units, rules ?? [], (busy ?? []).ToLookup(b => b.Unit, b => (b.From, b.To)), dates ?? [], market, decided ?? []);
}
