using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Units.Models;
using Xunit;

namespace AuraStay.Tests.Units;

/// <summary>
/// El filtro del inventario y la tira de KPIs.
/// </summary>
public class UnitFilterTests
{
    private static readonly Guid Cabanas = Guid.Parse("00000000-0000-0000-0000-0000000000c1");
    private static readonly Guid Suites = Guid.Parse("00000000-0000-0000-0000-0000000000c2");

    private static StayUnit Make(
        string name = "Cabaña Marea",
        string? slug = null,
        Guid? categoryId = null,
        decimal price = 2400m,
        int adults = 2,
        int children = 1,
        UnitStatus status = UnitStatus.Active) => new()
        {
            Id = Guid.NewGuid(),
            Name = name,
            Slug = slug ?? "cabana-marea",
            Category = new(categoryId ?? Cabanas, "Cabaña frente al mar", CategoryTone.Blue),
            BasePrice = price,
            MaxAdults = adults,
            MaxChildren = children,
            Status = status
        };

    /// <summary>
    /// El filtro recién creado enseña las activas y no se cuenta como puesto.
    /// </summary>
    [Fact]
    public void The_default_filter_is_active_units_and_does_not_count_as_a_filter()
    {
        var filter = new UnitFilter();

        Assert.Equal(UnitScope.Active, filter.Scope);
        Assert.Equal(UnitCapacityFilter.Any, filter.Capacity);
        Assert.False(filter.Category.HasValue);
        Assert.False(filter.HasAnyFilter);
    }

    [Theory]
    [InlineData(UnitScope.All)]
    [InlineData(UnitScope.Maintenance)]
    [InlineData(UnitScope.Inactive)]
    public void Any_other_scope_does_count_as_a_filter(UnitScope scope)
    {
        Assert.True(new UnitFilter { Scope = scope }.HasAnyFilter);
    }

    [Fact]
    public void Search_category_and_capacity_count_as_a_filter()
    {
        Assert.True(new UnitFilter { Search = "marea" }.HasAnyFilter);
        Assert.True(new UnitFilter { Category = new(Suites) }.HasAnyFilter);
        Assert.True(new UnitFilter { Capacity = UnitCapacityFilter.FivePlus }.HasAnyFilter);
    }

    [Theory]
    [InlineData(UnitScope.Active, UnitStatus.Active, true)]
    [InlineData(UnitScope.Active, UnitStatus.Maintenance, false)]
    [InlineData(UnitScope.Active, UnitStatus.Inactive, false)]
    [InlineData(UnitScope.Maintenance, UnitStatus.Maintenance, true)]
    [InlineData(UnitScope.Maintenance, UnitStatus.Active, false)]
    [InlineData(UnitScope.Inactive, UnitStatus.Inactive, true)]
    [InlineData(UnitScope.All, UnitStatus.Active, true)]
    [InlineData(UnitScope.All, UnitStatus.Maintenance, true)]
    [InlineData(UnitScope.All, UnitStatus.Inactive, true)]
    public void The_scope_filters_one_by_one(UnitScope scope, UnitStatus status, bool expected)
    {
        Assert.Equal(expected, new UnitFilter { Scope = scope }.Matches(Make(status: status)));
    }

    /// <summary>
    /// Busca en nombre y también en slug.
    /// </summary>
    [Theory]
    [InlineData("Marea", true)]
    [InlineData("marea", true)]
    [InlineData("MAREA", true)]
    [InlineData("  marea  ", true)]
    [InlineData("cabana-marea", true)]
    [InlineData("cabana", true)]
    [InlineData("villa", false)]
    public void Search_looks_at_name_and_slug_ignoring_case(
        string search, bool expected)
    {
        var unit = Make(name: "Cabaña Marea", slug: "cabana-marea");

        Assert.Equal(expected, new UnitFilter { Search = search }.Matches(unit));
    }

    /// <summary>
    /// El slug encuentra lo que el nombre no, por los acentos.
    /// </summary>
    [Fact]
    public void The_slug_rescues_an_accent_free_search()
    {
        var unit = Make(name: "Cabaña Marea", slug: "cabana-marea");

        Assert.False(unit.Name.Contains("cabana", StringComparison.OrdinalIgnoreCase));
        Assert.True(new UnitFilter { Search = "cabana" }.Matches(unit));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void An_empty_search_filters_nothing(string? search)
    {
        Assert.True(new UnitFilter { Search = search }.Matches(Make()));
    }

    [Fact]
    public void The_category_filters_by_id_and_null_leaves_them_all()
    {
        var cabin = Make(categoryId: Cabanas);

        Assert.True(new UnitFilter { Category = CategoryFilter.All }.Matches(cabin));
        Assert.True(new UnitFilter { Category = new(Cabanas) }.Matches(cabin));
        Assert.False(new UnitFilter { Category = new(Suites) }.Matches(cabin));
    }

    /// <summary>
    /// Los tramos miran la capacidad total, adultos y menores juntos.
    /// </summary>
    [Theory]
    [InlineData(2, 0, UnitCapacityFilter.UpToTwo, true)]
    [InlineData(2, 1, UnitCapacityFilter.UpToTwo, false)]
    [InlineData(3, 1, UnitCapacityFilter.ThreeToFour, true)]
    [InlineData(2, 1, UnitCapacityFilter.ThreeToFour, true)]
    [InlineData(6, 2, UnitCapacityFilter.ThreeToFour, false)]
    [InlineData(6, 2, UnitCapacityFilter.FivePlus, true)]
    [InlineData(4, 1, UnitCapacityFilter.FivePlus, true)]
    [InlineData(2, 2, UnitCapacityFilter.FivePlus, false)]
    public void The_capacity_bands_count_adults_plus_children(
        int adults, int children, UnitCapacityFilter band, bool expected)
    {
        var unit = Make(adults: adults, children: children);

        Assert.Equal(expected, new UnitFilter { Capacity = band }.Matches(unit));
    }

    /// <summary>
    /// Los tres tramos no dejan huecos ni se solapan.
    /// </summary>
    [Fact]
    public void The_bands_cover_the_whole_scale_without_overlapping()
    {
        UnitCapacityFilter[] bands =
        [
            UnitCapacityFilter.UpToTwo,
            UnitCapacityFilter.ThreeToFour,
            UnitCapacityFilter.FivePlus
        ];

        for (var capacity = 1; capacity <= 12; capacity++)
        {
            var unit = Make(adults: capacity, children: 0);

            var hits = bands.Count(band => new UnitFilter { Capacity = band }.Matches(unit));

            Assert.True(hits == 1, $"Capacidad {capacity} casó con {hits} tramos, no con uno.");
        }
    }

    /// <summary>
    /// Los cuatro criterios se suman: basta que uno falle para quedar fuera.
    /// </summary>
    [Fact]
    public void The_criteria_combine_with_logical_and()
    {
        var unit = Make(
            name: "Villa Arena", slug: "villa-arena",
            categoryId: Suites, adults: 6, children: 2, status: UnitStatus.Active);

        var match = new UnitFilter
        {
            Search = "arena",
            Category = new(Suites),
            Scope = UnitScope.Active,
            Capacity = UnitCapacityFilter.FivePlus
        };

        Assert.True(match.Matches(unit));

        Assert.False((match with { Search = "marea" }).Matches(unit));
        Assert.False((match with { Category = new(Cabanas) }).Matches(unit));
        Assert.False((match with { Scope = UnitScope.Inactive }).Matches(unit));
        Assert.False((match with { Capacity = UnitCapacityFilter.UpToTwo }).Matches(unit));
    }

    /// <summary>
    /// <b>La capacidad y la media cuentan solo las activas.</b>
    /// </summary>
    [Fact]
    public void Capacity_and_average_rate_ignore_what_is_not_for_sale()
    {
        StayUnit[] inventory =
        [
            Make(price: 2000m, adults: 2, children: 0, status: UnitStatus.Active),
            Make(price: 4000m, adults: 3, children: 1, status: UnitStatus.Active),
            Make(price: 9000m, adults: 6, children: 2, status: UnitStatus.Maintenance),
            Make(price: 1000m, adults: 2, children: 0, status: UnitStatus.Inactive)
        ];

        var kpis = UnitKpis.From(inventory);

        Assert.Equal(2, kpis.ActiveCount);
        Assert.Equal(4, kpis.TotalCount);
        Assert.Equal(1, kpis.MaintenanceCount);
        Assert.Equal(1, kpis.InactiveCount);

        Assert.Equal(6, kpis.TotalCapacity);

        Assert.Equal(3000m, kpis.AverageBasePrice);
    }

    [Fact]
    public void Out_of_service_adds_maintenance_and_inactive()
    {
        StayUnit[] inventory =
        [
            Make(status: UnitStatus.Active),
            Make(status: UnitStatus.Maintenance),
            Make(status: UnitStatus.Inactive),
            Make(status: UnitStatus.Inactive)
        ];

        var kpis = UnitKpis.From(inventory);

        Assert.Equal(3, kpis.OutOfServiceCount);
        Assert.Equal("1 / 4", kpis.ActiveLabel);
    }

    /// <summary>
    /// Sin unidades activas la media es cero y no una división por cero.
    /// </summary>
    [Fact]
    public void With_no_active_units_there_is_no_average_to_divide()
    {
        StayUnit[] inventory = [Make(status: UnitStatus.Inactive, price: 5000m)];

        var kpis = UnitKpis.From(inventory);

        Assert.Equal(0, kpis.ActiveCount);
        Assert.Equal(0m, kpis.AverageBasePrice);
        Assert.Equal(0, kpis.TotalCapacity);
    }

    [Fact]
    public void An_empty_inventory_gives_a_zeroed_strip()
    {
        var kpis = UnitKpis.From([]);

        Assert.Equal(UnitKpis.Empty, kpis);
        Assert.Equal("0 / 0", kpis.ActiveLabel);
    }

    /// <summary>La media se redondea a céntimos, como el dinero.</summary>
    [Fact]
    public void The_average_rate_is_rounded_to_cents()
    {
        StayUnit[] inventory =
        [
            Make(price: 1000m), Make(price: 1000m), Make(price: 1001m)
        ];

        var average = UnitKpis.From(inventory).AverageBasePrice;

        Assert.Equal(1000.33m, average);
        Assert.Equal(average, Math.Round(average, 2));
    }
}
