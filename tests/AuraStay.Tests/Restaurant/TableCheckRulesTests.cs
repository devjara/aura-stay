using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using AuraStay.Web.Features.Restaurant.TableService.Services;
using Xunit;

namespace AuraStay.Tests.Restaurant;

/// <summary>Las reglas de las cuentas y de las alergias, sin base de datos.</summary>
public sealed class TableCheckRulesTests
{
    private static readonly int[] Five = [1, 2, 3, 4, 5];

    /// <summary>Las cuatro formas que pidió el usuario: uno paga, cada quien, grupos y parcial.</summary>
    [Fact]
    public void The_four_ways_to_pay_plan_the_expected_checks()
    {
        Assert.Equal([("Mesa completa", Five)], Flatten(TableCheckRules.Plan(new(SplitMode.One), Five)));
        Assert.Equal(5, TableCheckRules.Plan(new(SplitMode.Each), Five).Count);

        var groups = TableCheckRules.Plan(new(SplitMode.Groups, Groups: new Dictionary<int, string>
            { [1] = "a", [2] = "B", [3] = "b", [4] = "A", [5] = "c" }), Five);
        Assert.Equal(["Grupo A", "Grupo B", "Grupo C"], groups.Select(g => g.Label));
        Assert.Equal([1, 4], groups[0].Seats);

        var partial = TableCheckRules.Plan(new(SplitMode.Partial, PayNow: [3]), Five);
        Assert.Equal([("Paga ahora", new[] { 3 }), ("Lo pendiente", new[] { 1, 2, 4, 5 })], Flatten(partial));
    }

    /// <summary>Si los que pagan ahora son todos, no queda una cuenta vacía de pendientes.</summary>
    [Fact]
    public void Paying_everyone_now_leaves_no_empty_pending_check()
    {
        var plan = TableCheckRules.Plan(new(SplitMode.Partial, PayNow: [1, 2]), [1, 2]);
        Assert.Equal("Mesa completa", Assert.Single(plan).Label);
    }

    [Fact]
    public void A_plan_without_seats_or_choices_is_refused()
    {
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Plan(new(SplitMode.One), []));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Plan(new(SplitMode.Partial, PayNow: [9]), Five));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Plan(new(SplitMode.Groups), Five));
    }

    /// <summary>La propina de terminal solo con terminal; al folio y en efectivo llega en efectivo.</summary>
    [Fact]
    public void The_tip_follows_how_the_check_is_paid()
    {
        Assert.Equal((25m, 0m), TableCheckRules.Tip(new(TableCheckBilling.Pos, 25m, TipByCard: true), 250m));
        Assert.Equal((0m, 25m), TableCheckRules.Tip(new(TableCheckBilling.Pos, 25m), 250m));
        Assert.Equal((0m, 25m), TableCheckRules.Tip(new(TableCheckBilling.Room, 25m), 250m));
        Assert.Equal((0m, 0m), TableCheckRules.Tip(new(TableCheckBilling.Room, 0m, TipByCard: true), 250m));

        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Tip(new(TableCheckBilling.Room, 25m, TipByCard: true), 250m));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Tip(new(TableCheckBilling.Cash, 25m, TipByCard: true), 250m));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Tip(new(TableCheckBilling.Pos, -1m), 250m));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Tip(new(TableCheckBilling.Pos, 2.555m), 250m));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Tip(new(TableCheckBilling.Pos, 251m), 250m));
    }

    [Fact]
    public void Check_codes_follow_the_highest_one()
    {
        Assert.Equal("CHK-0001", TableCheckRules.NextCode([]));
        Assert.Equal("CHK-0413", TableCheckRules.NextCode(["CHK-0009", "CHK-0412", "otro"]));
    }

    [Fact]
    public void A_payout_cannot_repeat_people_or_exceed_what_remains()
    {
        var ana = Guid.NewGuid();
        var luis = Guid.NewGuid();

        Assert.Equal(90m, TableCheckRules.Payout([new(ana, "Ana", 50m), new(luis, "Luis", 40m)], 90m));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Payout([], 90m));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Payout([new(ana, "Ana", 50m), new(ana, "Ana", 10m)], 90m));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Payout([new(ana, "Ana", 91m)], 90m));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Payout([new(ana, "Ana", 0m)], 90m));
    }

    /// <summary>
    /// Nadie entra al reparto con cero: si alguien no recibe, se le quita, para
    /// que el historial no diga que se le pagó.
    /// </summary>
    [Fact]
    public void A_payout_rejects_a_person_with_nothing_or_a_fraction_of_a_cent()
    {
        var ana = Guid.NewGuid();
        var luis = Guid.NewGuid();

        var zero = Assert.Throws<InvalidOperationException>(() => TableCheckRules.Payout([new(ana, "Ana", 50m), new(luis, "Luis", 0m)], 90m));
        Assert.Contains("más de cero", zero.Message);
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Payout([new(ana, "Ana", -5m), new(luis, "Luis", 40m)], 90m));
        Assert.Throws<InvalidOperationException>(() => TableCheckRules.Payout([new(ana, "Ana", 10.005m)], 90m));
    }

    /// <summary>
    /// El monto a mano: en blanco es cero sin aviso, y lo que no sirve deja su
    /// aviso bajo el campo en lugar de volverse cero en silencio.
    /// </summary>
    [Theory]
    [InlineData("", 0, null)]
    [InlineData("  ", 0, null)]
    [InlineData("60.5", 60.5, null)]
    [InlineData("90", 90, null)]
    [InlineData("abc", 0, "Escribe un monto válido.")]
    [InlineData("-10", -10, "Sin negativos.")]
    [InlineData("10.555", 10.555, "Hasta dos decimales.")]
    [InlineData("91", 91, "Pasa de los")]
    public void A_manual_tip_is_read_or_explained(string raw, double amount, string? error)
    {
        var (value, message) = TableCheckRules.ManualTip(raw, 90m);

        Assert.Equal((decimal)amount, value);
        if (error is null) Assert.Null(message);
        else Assert.StartsWith(error, message);
    }

    /// <summary>
    /// El reparto propuesto cuadra al centavo: en partes iguales o según las
    /// cuentas cobradas, y si nadie cobró ninguna, en partes iguales.
    /// </summary>
    [Fact]
    public void The_suggested_payout_adds_up_to_the_cent()
    {
        StaffOption[] people = [new(Guid.NewGuid(), "Luis", "", 4, 0m), new(Guid.NewGuid(), "Ana", "", 2, 0m), new(Guid.NewGuid(), "Rafa", "", 0, 0m)];

        var equal = TableCheckRules.Suggest(TipPayoutMethod.Equal, 100m, people);
        Assert.Equal(100m, equal.Sum(s => s.Amount));
        Assert.Equal([33.34m, 33.33m, 33.33m], equal.Select(s => s.Amount));

        var byChecks = TableCheckRules.Suggest(TipPayoutMethod.ByChecks, 1148m, people);
        Assert.Equal(1148m, byChecks.Sum(s => s.Amount));
        Assert.Equal([765.33m, 382.67m, 0m], byChecks.Select(s => s.Amount));

        StaffOption[] nobody = [new(Guid.NewGuid(), "Rafa", "", 0, 0m), new(Guid.NewGuid(), "Sol", "", 0, 0m)];
        Assert.Equal([5m, 5m], TableCheckRules.Suggest(TipPayoutMethod.ByChecks, 10m, nobody).Select(s => s.Amount));
    }

    /// <summary>
    /// Mariscos y frutos secos chocan si el platillo los lleva; celiaco,
    /// lactosa y las dietas chocan si el platillo no dice que es apto.
    /// </summary>
    [Fact]
    public void Diet_flags_clash_with_what_the_dish_says()
    {
        DietTag[] shrimp = [DietTag.Shellfish, DietTag.GlutenFree];
        Assert.Equal([DietFlag.Shellfish, DietFlag.Lactose], DietClash.Find([DietFlag.Shellfish, DietFlag.Gluten, DietFlag.Lactose], shrimp));
        Assert.Equal([DietFlag.Vegetarian], DietClash.Find([DietFlag.Vegetarian, DietFlag.Nuts], shrimp));
        Assert.Empty(DietClash.Find([DietFlag.Vegetarian, DietFlag.Vegan], [DietTag.Vegan]));
        Assert.Empty(DietClash.Find([DietFlag.Gluten], null));
    }

    /// <summary>La silla 0 es toda la mesa: su alergia vale para cada silla.</summary>
    [Fact]
    public void The_whole_table_flag_applies_to_every_seat()
    {
        var flags = new Dictionary<int, IReadOnlyList<DietFlag>> { [0] = [DietFlag.Nuts], [2] = [DietFlag.Shellfish] };
        Assert.Equal([DietFlag.Nuts, DietFlag.Shellfish], DietClash.ForSeat(flags, 2));
        Assert.Equal([DietFlag.Nuts], DietClash.ForSeat(flags, 1));
    }

    private static IEnumerable<(string, int[])> Flatten(IReadOnlyList<(string Label, IReadOnlyList<int> Seats)> plan) =>
        plan.Select(p => (p.Label, p.Seats.ToArray()));
}
