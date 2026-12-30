using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using AuraStay.Web.Features.Restaurant.TableService.Services;
using Xunit;

namespace AuraStay.Tests.Restaurant;

/// <summary>Cómo se reparte un grupo entre mesas y qué color le toca a cada silla.</summary>
public sealed class TableLayoutTests
{
    [Theory]
    [InlineData(1, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(12, 3)]
    [InlineData(40, 10)]
    public void One_table_is_suggested_for_every_four_people(int people, int tables) =>
        Assert.Equal(tables, TableLayout.Suggest(people));

    [Fact]
    public void People_are_split_as_evenly_as_possible()
    {
        Assert.Equal([4, 4, 4], TableLayout.Split(12, 3));
        Assert.Equal([4, 3, 3], TableLayout.Split(10, 3));
        Assert.Equal([1, 1], TableLayout.Split(2, 5));
    }

    /// <summary>Las mesas que se juntaron ya con gente conservan sus tamaños; si el grupo cambió después, se reparten de nuevo en las mismas.</summary>
    [Fact]
    public void Saved_sizes_are_kept_while_they_still_add_up()
    {
        Assert.Equal([2, 4, 4], TableLayout.Of("2,4,4", 10));
        Assert.Equal([3, 3, 2], TableLayout.Of("2,4,4", 8));
        Assert.Equal([4, 4, 4], TableLayout.Of(null, 12));
        Assert.Equal([4], TableLayout.Of("x,0", 4));
    }

    [Fact]
    public void Every_seat_belongs_to_one_table()
    {
        int[] sizes = [2, 4, 4];

        Assert.Equal([(1, 2), (3, 6), (7, 10)], Enumerable.Range(0, 3).Select(i => TableLayout.Range(sizes, i)));
        Assert.Equal([0, 0, 1, 1, 1, 1, 2, 2, 2, 2], Enumerable.Range(1, 10).Select(s => TableLayout.TableOf(sizes, s)));
    }

    /// <summary>Manda lo que más urge: el choque de alergia, lo que falta mandar, lo listo, lo de cocina y al final lo servido.</summary>
    [Fact]
    public void The_most_urgent_dish_colours_the_seat()
    {
        var flags = new Dictionary<int, IReadOnlyList<DietFlag>> { [5] = [DietFlag.Nuts] };
        var looks = SeatLook.All(6, flags,
        [
            new(1, TableLineState.Served, false, false, 1),
            new(2, TableLineState.Served, false, false, 1), new(2, TableLineState.InKitchen, false, false, 2),
            new(3, TableLineState.InKitchen, false, false, 1), new(3, TableLineState.InKitchen, true, false, 1),
            new(4, TableLineState.InKitchen, true, false, 1), new(4, TableLineState.Pending, false, false, 3),
            new(5, TableLineState.Pending, false, false, 1), new(5, TableLineState.InKitchen, false, true, 1),
            new(6, TableLineState.Cancelled, false, false, 1)
        ]);

        Assert.Equal(["Servida", "2 en cocina", "1 lista", "3 por mandar", "Alergia", "Sin pedir"], looks.Select(l => l.Label));
        Assert.Equal("Silla 5, 1 platillo choca con su alergia, alergias: Frutos secos", looks[4].Description);
    }

    /// <summary>Un platillo que chocaba y ya se sirvió deja de avisar.</summary>
    [Fact]
    public void A_served_clash_no_longer_warns() =>
        Assert.Equal(SeatState.Served, SeatLook.All(1, new Dictionary<int, IReadOnlyList<DietFlag>>(), [new(1, TableLineState.Served, false, true, 1)])[0].State);

    /// <summary>Cada grupo paga lo suyo, con la letra de sus mesas y su nombre.</summary>
    [Fact]
    public void Joined_tables_are_billed_by_group()
    {
        var stay = Guid.NewGuid();
        var table = Table(12, "4,4,4", new SeatedGroup(9, 4, "Familia Ríos", stay, "Laurel"));

        var plan = TableCheckRules.Plan(new(SplitMode.Tables), [1, 6, 9, 10], table);

        Assert.Equal(["Mesas A–B · Grupo Salgado", "Mesa C · Familia Ríos"], plan.Select(p => p.Label));
        Assert.Equal([1, 6], plan[0].Seats);
        Assert.Equal([9, 10], plan[1].Seats);
        Assert.All(plan, p => Assert.True(TableCheckRules.IsByTable(p.Label)));
        Assert.False(TableCheckRules.IsByTable("Mesa completa"));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Plan(new(SplitMode.Tables), [1], Table(4, null)));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Plan(new(SplitMode.Tables), [1]));

        var tight = Table(8, "4,4", new SeatedGroup(5, 4, new string('x', 80)));
        Assert.Equal(40, TableCheckRules.TableLabel(tight, tight.Groups[1]).Length);
    }

    /// <summary>El folio sale de quien está sentado en esas sillas; con dos estancias en la misma cuenta no se adivina.</summary>
    [Fact]
    public void The_folio_belongs_to_the_seats_of_the_check()
    {
        var laurel = Guid.NewGuid();
        var table = Table(12, "4,4,4", new SeatedGroup(5, 4, "Ríos", laurel, "Laurel"), new SeatedGroup(9, 4, "Vega", Guid.NewGuid(), "Encino"));

        Assert.Null(table.FolioOf([1, 2]));
        Assert.Equal(laurel, table.FolioOf([1, 5])!.BookingId);
        Assert.Null(table.FolioOf([5, 9]));
    }

    [Fact]
    public void A_paid_seat_check_follows_its_new_number()
    {
        Assert.Equal("Silla 6", TableCheckRules.MovedLabel("Silla 2", 4));
        Assert.Equal("Mesa completa", TableCheckRules.MovedLabel("Mesa completa", 4));
    }

    private static TableView Table(int people, string? sizes, params SeatedGroup[] joined) =>
        new(Guid.NewGuid(), Guid.NewGuid(), "Brasa", new(20, 0), null, "Grupo Salgado", people, TableStatus.Seated, null,
            new Dictionary<int, IReadOnlyList<DietFlag>>(), [], []) { TableSizes = sizes, Joined = joined };
}
