using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using Xunit;

namespace AuraStay.Tests.Reporting;

/// <summary>
/// La aritmética hotelera del reporte.
/// </summary>
/// <remarks>
/// ADR, RevPAR y ocupación son tres cifras que se parecen y significan cosas
/// distintas; confundir sus denominadores es el error clásico y no se nota a
/// ojo, porque el número sigue saliendo razonable. Estas pruebas fijan cuál
/// divide entre noches vendidas y cuál entre noches disponibles.
/// </remarks>
public class ReportModelTests
{
    private static ReportKpis Make(
        decimal revenue = 100_000m,
        decimal previous = 80_000m,
        decimal lodging = 90_000m,
        int sold = 30,
        int available = 60,
        int directBookings = 4,
        int totalBookings = 10,
        decimal directRevenue = 40_000m) =>
        new(revenue, previous, lodging, sold, available, directBookings, totalBookings, directRevenue);

    [Fact]
    public void Occupancy_divides_sold_nights_by_available_nights()
    {
        Assert.Equal(50d, Make(sold: 30, available: 60).OccupancyPct);
    }

    /// <summary>El ADR se reparte entre lo vendido; el RevPAR, entre todo.</summary>
    [Fact]
    public void Adr_and_revpar_use_different_denominators()
    {
        var kpis = Make(lodging: 90_000m, sold: 30, available: 60);

        Assert.Equal(3_000m, kpis.Adr);
        Assert.Equal(1_500m, kpis.RevPar);
    }

    /// <summary>
    /// El ADR solo mira el hospedaje.
    /// </summary>
    /// <remarks>
    /// Meter los extras lo subiría sin que nadie hubiera tocado una tarifa, y
    /// dejaría de poder compararse con el del año pasado.
    /// </remarks>
    [Fact]
    public void Adr_ignores_the_extras()
    {
        var kpis = Make(revenue: 150_000m, lodging: 90_000m, sold: 30);

        Assert.Equal(3_000m, kpis.Adr);
    }

    [Fact]
    public void Without_sold_nights_there_is_no_average_to_divide()
    {
        var kpis = Make(lodging: 0m, sold: 0);

        Assert.Equal(0m, kpis.Adr);
        Assert.False(kpis.HasNights);
    }

    [Fact]
    public void Without_available_nights_occupancy_and_revpar_stay_at_zero()
    {
        var kpis = Make(available: 0);

        Assert.Equal(0d, kpis.OccupancyPct);
        Assert.Equal(0m, kpis.RevPar);
    }

    [Fact]
    public void The_delta_against_the_previous_period_is_a_percentage()
    {
        Assert.Equal(25d, Make(revenue: 100_000m, previous: 80_000m).DeltaPct);
        Assert.Equal(-50d, Make(revenue: 40_000m, previous: 80_000m).DeltaPct);
    }

    /// <summary>
    /// Crecer desde cero no es un porcentaje.
    /// </summary>
    /// <remarks>
    /// Devolver 100 % pintaría una flecha verde que sugiere una tendencia
    /// donde solo hay un primer dato. La tarjeta se calla cuando esto es
    /// <c>null</c>.
    /// </remarks>
    [Fact]
    public void A_previous_period_of_zero_yields_no_delta()
    {
        Assert.Null(Make(revenue: 50_000m, previous: 0m).DeltaPct);
    }

    [Fact]
    public void The_direct_share_counts_bookings_not_money()
    {
        var kpis = Make(directBookings: 4, totalBookings: 10, directRevenue: 90_000m);

        Assert.Equal(40d, kpis.DirectPct);
    }

    [Fact]
    public void The_commission_saved_is_fifteen_percent_of_the_direct_revenue()
    {
        var kpis = Make(directRevenue: 40_000m);

        Assert.Equal(0.15m, ReportKpis.OtaCommission);
        Assert.Equal(6_000m, kpis.CommissionSaved);
    }

    [Fact]
    public void An_empty_period_produces_no_percentages()
    {
        var kpis = ReportKpis.Empty;

        Assert.Equal(0d, kpis.OccupancyPct);
        Assert.Equal(0d, kpis.DirectPct);
        Assert.Equal(0m, kpis.Adr);
        Assert.Equal(0m, kpis.RevPar);
        Assert.Null(kpis.DeltaPct);
    }

    // ───────────────────────── filas de unidad ─────────────────────────

    private static UnitPerformance Unit(
        string name = "Cabaña Marea",
        int sold = 15,
        int bookings = 5,
        int blocked = 0,
        int available = 30,
        decimal lodging = 30_000m,
        decimal addons = 3_000m,
        decimal discount = 1_000m) =>
        new(Guid.NewGuid(), name, "Cabaña frente al mar",
            sold, bookings, blocked, available, lodging, addons, discount);

    [Fact]
    public void A_units_revenue_adds_extras_and_subtracts_its_share_of_the_coupon()
    {
        var unit = Unit(lodging: 30_000m, addons: 3_000m, discount: 1_000m);

        Assert.Equal(32_000m, unit.Revenue);
    }

    /// <summary>
    /// Las noches bloqueadas no bajan el denominador.
    /// </summary>
    /// <remarks>
    /// Descontarlas maquillaría la ocupación: una unidad bloqueada medio mes
    /// saldría al 100 % por vender las pocas noches que quedaban. El
    /// denominador es el inventario completo, así que el bloqueo se ve como
    /// lo que costó.
    /// </remarks>
    [Fact]
    public void Blocked_nights_do_not_shrink_the_available_nights()
    {
        var withBlock = Unit(sold: 15, blocked: 10, available: 30);
        var without = Unit(sold: 15, blocked: 0, available: 30);

        Assert.Equal(without.OccupancyPct, withBlock.OccupancyPct);
        Assert.Equal(50d, withBlock.OccupancyPct);
    }

    /// <summary>Verde, ámbar y rojo con los cortes de la industria.</summary>
    [Fact]
    public void The_occupancy_bar_changes_colour_at_fifty_and_seventy_five()
    {
        Assert.Equal("bg-danger", Unit(sold: 14, available: 30).BarClass);
        Assert.Equal("bg-warning", Unit(sold: 15, available: 30).BarClass);
        Assert.Equal("bg-warning", Unit(sold: 22, available: 30).BarClass);
        Assert.Equal("bg-success", Unit(sold: 23, available: 30).BarClass);
    }

    [Fact]
    public void A_unit_that_sold_nothing_still_has_a_row_with_zeros()
    {
        var unit = Unit(sold: 0, bookings: 0, lodging: 0m, addons: 0m, discount: 0m);

        Assert.Equal(0m, unit.Adr);
        Assert.Equal(0m, unit.Revenue);
        Assert.Equal(0d, unit.OccupancyPct);
    }

    [Fact]
    public void The_totals_row_adds_up_every_unit()
    {
        var rows = new[]
        {
            Unit(sold: 15, bookings: 5, blocked: 2, available: 30, lodging: 30_000m, addons: 3_000m, discount: 1_000m),
            Unit(sold: 9, bookings: 3, blocked: 0, available: 30, lodging: 18_000m, addons: 1_000m, discount: 0m)
        };

        var totals = UnitTotals.From(rows);

        Assert.Equal(24, totals.NightsSold);
        Assert.Equal(8, totals.Bookings);
        Assert.Equal(2, totals.NightsBlocked);
        Assert.Equal(60, totals.NightsAvailable);
        Assert.Equal(48_000m, totals.Lodging);
        Assert.Equal(51_000m, totals.Revenue);
        Assert.Equal(40d, totals.OccupancyPct);
        Assert.Equal(2_000m, totals.Adr);
    }

    [Fact]
    public void An_empty_inventory_gives_zeroed_totals()
    {
        var totals = UnitTotals.From([]);

        Assert.Equal(0, totals.NightsSold);
        Assert.Equal(0d, totals.OccupancyPct);
        Assert.Equal(0m, totals.Adr);
    }

    // ───────────────────────── noche y canal ─────────────────────────

    [Fact]
    public void A_night_nets_its_lodging_plus_extras_minus_its_share_of_the_coupon()
    {
        var night = new StayNight(
            new DateOnly(2026, 11, 5), Guid.NewGuid(), "Loft Salina",
            Guid.NewGuid(), "Loft", BookingSource.WebDirect,
            Guid.NewGuid(), 2_000m, 300m, 100m);

        Assert.Equal(2_200m, night.Net);
    }

    [Fact]
    public void Only_an_ota_channel_carries_a_commission()
    {
        var direct = new ChannelPerformance(BookingSource.WebDirect, 5, 12, 40_000m);
        var ota = new ChannelPerformance(BookingSource.BookingIcal, 5, 12, 40_000m);

        Assert.Equal(0m, direct.Commission);
        Assert.Equal(6_000m, ota.Commission);
    }

    // ───────────────────────── hoja del día ─────────────────────────

    private static ArrivalRow Arrival(decimal balance) =>
        new("AUR-2026-0001", "Leo Salazar", "Loft Salina", 2, 0, balance, null, []);

    [Fact]
    public void An_arrival_with_no_balance_reads_as_settled()
    {
        Assert.True(Arrival(0m).IsSettled);
        Assert.Equal("Liquidado", Arrival(0m).BalanceLabel);
        Assert.False(Arrival(1_500m).IsSettled);
    }

    [Fact]
    public void The_party_label_hides_children_when_there_are_none()
    {
        var alone = new ArrivalRow("AUR-1", "Ana", "Suite", 1, 0, 0m, null, []);
        var family = new ArrivalRow("AUR-2", "Ana", "Suite", 2, 3, 0m, null, []);

        Assert.Equal("1 adulto", alone.PartyLabel);
        Assert.Contains("3 menores", family.PartyLabel);
    }

    [Fact]
    public void The_sheet_adds_up_only_what_is_still_owed()
    {
        var sheet = new DaySheet(
            new DateOnly(2026, 11, 27),
            [Arrival(0m), Arrival(1_500m), Arrival(500m)],
            [],
            []);

        Assert.Equal(2_000m, sheet.ArrivalsPending);
        Assert.False(sheet.IsQuiet);
    }

    [Fact]
    public void A_day_with_nothing_on_it_is_quiet()
    {
        Assert.True(DaySheet.Empty(new DateOnly(2026, 11, 27)).IsQuiet);
    }

    // ───────────────────────── barras de la gráfica ─────────────────────────

    [Fact]
    public void A_bucket_totals_lodging_plus_extras()
    {
        var bucket = new RevenueBucket("10 nov", "Semana del 10 de noviembre", 20_000m, 2_500m);

        Assert.Equal(22_500m, bucket.Total);
    }

    [Fact]
    public void The_cash_summary_nets_the_refunds_out_of_what_came_in()
    {
        var finance = new FinanceSummary(
            Collected: 100_000m, Refunded: 5_000m, Outstanding: 30_000m,
            Discounts: 2_000m, CouponBookings: 3);

        Assert.Equal(95_000m, finance.NetCollected);
    }
}
