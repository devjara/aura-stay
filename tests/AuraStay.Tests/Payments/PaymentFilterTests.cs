using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using Xunit;

using static AuraStay.Tests.Payments.PaymentMovementTests;

namespace AuraStay.Tests.Payments;

/// <summary>
/// El filtro del libro de cobros y la tira de indicadores.
/// </summary>
public class PaymentFilterTests
{
    /// <summary>Un jueves cualquiera, para que los periodos sean comprobables.</summary>
    private static readonly DateOnly Today = new(2026, 11, 26);

    private static PaymentMovement On(
        int year, int month, int day,
        decimal amount = 1000m,
        PaymentProvider provider = PaymentProvider.Cash,
        PaymentType concept = PaymentType.Balance,
        PaymentStatus status = PaymentStatus.Succeeded) =>
        Make(amount: amount, provider: provider, concept: concept, status: status,
             paidAtLocal: new DateTime(year, month, day, 12, 0, 0));

    /// <summary>
    /// Arranca en el mes en curso y eso no cuenta como filtro puesto.
    /// </summary>
    [Fact]
    public void The_default_filter_is_this_month_and_does_not_count_as_a_filter()
    {
        var filter = new PaymentFilter();

        Assert.Equal(PaymentPeriod.ThisMonth, filter.Period);
        Assert.Null(filter.Provider);
        Assert.Null(filter.Concept);
        Assert.Null(filter.Status);
        Assert.False(filter.HasAnyFilter);
    }

    [Fact]
    public void Any_criterion_set_turns_on_the_clear_button()
    {
        Assert.True(new PaymentFilter { Period = PaymentPeriod.All }.HasAnyFilter);
        Assert.True(new PaymentFilter { Period = PaymentPeriod.Today }.HasAnyFilter);
        Assert.True(new PaymentFilter { Search = "AUR" }.HasAnyFilter);
        Assert.True(new PaymentFilter { Provider = PaymentProvider.Stripe }.HasAnyFilter);
        Assert.True(new PaymentFilter { Concept = PaymentType.Refund }.HasAnyFilter);
        Assert.True(new PaymentFilter { Status = PaymentStatus.Failed }.HasAnyFilter);
    }

    [Fact]
    public void Today_is_only_today()
    {
        var filter = new PaymentFilter { Period = PaymentPeriod.Today };

        Assert.True(filter.Matches(On(2026, 11, 26), Today));
        Assert.False(filter.Matches(On(2026, 11, 25), Today));
        Assert.False(filter.Matches(On(2026, 11, 27), Today));
    }

    /// <summary>
    /// «Últimos 7 días» son siete, contando hoy.
    /// </summary>
    [Fact]
    public void The_last_seven_days_include_today_and_add_up_to_seven()
    {
        var filter = new PaymentFilter { Period = PaymentPeriod.Last7Days };

        Assert.True(filter.Matches(On(2026, 11, 26), Today));
        Assert.True(filter.Matches(On(2026, 11, 20), Today));
        Assert.False(filter.Matches(On(2026, 11, 19), Today));

        var days = Enumerable.Range(0, 10)
            .Select(d => Today.AddDays(-d))
            .Count(d => filter.Matches(On(d.Year, d.Month, d.Day), Today));

        Assert.Equal(7, days);
    }

    [Fact]
    public void This_month_starts_on_the_first()
    {
        var filter = new PaymentFilter { Period = PaymentPeriod.ThisMonth };

        Assert.True(filter.Matches(On(2026, 11, 1), Today));
        Assert.True(filter.Matches(On(2026, 11, 26), Today));
        Assert.False(filter.Matches(On(2026, 10, 31), Today));
    }

    /// <summary>
    /// Ningún periodo acotado enseña el futuro, pero «Todo» sí.
    /// </summary>
    [Fact]
    public void Only_the_all_period_shows_a_payment_dated_in_the_future()
    {
        var future = On(2026, 12, 15);

        Assert.False(new PaymentFilter { Period = PaymentPeriod.Today }.Matches(future, Today));
        Assert.False(new PaymentFilter { Period = PaymentPeriod.Last7Days }.Matches(future, Today));
        Assert.False(new PaymentFilter { Period = PaymentPeriod.ThisMonth }.Matches(future, Today));
        Assert.True(new PaymentFilter { Period = PaymentPeriod.All }.Matches(future, Today));
    }

    [Fact]
    public void All_leaves_nothing_out_by_date()
    {
        var filter = new PaymentFilter { Period = PaymentPeriod.All };

        Assert.True(filter.Matches(On(2020, 1, 1), Today));
        Assert.True(filter.Matches(On(2030, 1, 1), Today));
    }

    /// <summary>
    /// El nombre del fichero del corte viaja sin acentos ni espacios.
    /// </summary>
    [Fact]
    public void The_cash_cut_name_is_safe_as_a_filename()
    {
        var periods = Enum.GetValues<PaymentPeriod>();
        var slugs = periods.Select(PaymentPeriodText.Slug).ToList();

        Assert.Equal(periods.Length, slugs.Distinct().Count());

        Assert.All(slugs, slug =>
        {
            Assert.NotEmpty(slug);
            Assert.All(slug, c => Assert.True(
                char.IsAsciiLetterOrDigit(c) || c == '-',
                $"El nombre {slug} trae un caracter que no vale en un fichero: {c}."));
        });

        Assert.Equal("este-mes", PaymentPeriod.ThisMonth.Slug());
        Assert.Equal("ultimos-7-dias", PaymentPeriod.Last7Days.Slug());
    }

    [Fact]
    public void Method_concept_and_status_filter_one_by_one()
    {
        var m = On(2026, 11, 20,
            provider: PaymentProvider.Stripe,
            concept: PaymentType.Deposit,
            status: PaymentStatus.Succeeded);

        var basis = new PaymentFilter { Period = PaymentPeriod.All };

        Assert.True((basis with { Provider = PaymentProvider.Stripe }).Matches(m, Today));
        Assert.False((basis with { Provider = PaymentProvider.Cash }).Matches(m, Today));

        Assert.True((basis with { Concept = PaymentType.Deposit }).Matches(m, Today));
        Assert.False((basis with { Concept = PaymentType.Refund }).Matches(m, Today));

        Assert.True((basis with { Status = PaymentStatus.Succeeded }).Matches(m, Today));
        Assert.False((basis with { Status = PaymentStatus.Failed }).Matches(m, Today));
    }

    [Theory]
    [InlineData("AUR-2026-0087", true)]
    [InlineData("aur-2026-0087", true)]
    [InlineData("  0087  ", true)]
    [InlineData("Lucía", true)]
    [InlineData("TRF-8841", true)]
    [InlineData("trf-8841", true)]
    [InlineData("AUR-2026-0099", false)]
    public void Search_ignores_case_and_whitespace(string search, bool expected)
    {
        var m = Make(paidAtLocal: new DateTime(2026, 11, 20, 12, 0, 0));
        var filter = new PaymentFilter { Period = PaymentPeriod.All, Search = search };

        Assert.Equal(expected, filter.Matches(m, Today));
    }

    /// <summary>
    /// <b>La tira del corte ignora el filtro de método, y solo ese.</b>
    /// </summary>
    [Fact]
    public void The_cash_cut_strip_does_not_obey_the_method_filter()
    {
        var cash = On(2026, 11, 20, provider: PaymentProvider.Cash);

        var filter = new PaymentFilter
        {
            Period = PaymentPeriod.All,
            Provider = PaymentProvider.Stripe
        };

        Assert.False(filter.Matches(cash, Today));

        Assert.True(filter.MatchesExceptProvider(cash, Today));
    }

    /// <summary>La tira sí obedece a los otros cuatro criterios.</summary>
    [Fact]
    public void The_cash_cut_strip_does_obey_period_concept_status_and_search()
    {
        var m = On(2026, 10, 1, concept: PaymentType.Deposit, status: PaymentStatus.Succeeded);

        Assert.False(new PaymentFilter { Period = PaymentPeriod.ThisMonth }
            .MatchesExceptProvider(m, Today));

        Assert.False(new PaymentFilter { Period = PaymentPeriod.All, Concept = PaymentType.Refund }
            .MatchesExceptProvider(m, Today));

        Assert.False(new PaymentFilter { Period = PaymentPeriod.All, Status = PaymentStatus.Failed }
            .MatchesExceptProvider(m, Today));

        Assert.False(new PaymentFilter { Period = PaymentPeriod.All, Search = "no-existe" }
            .MatchesExceptProvider(m, Today));
    }

    /// <summary>
    /// Lo cobrado es neto: cobros exitosos menos reembolsos.
    /// </summary>
    [Fact]
    public void Collected_subtracts_the_refunds()
    {
        List<PaymentMovement> rows =
        [
            On(2026, 11, 20, amount: 5000m),
            On(2026, 11, 21, amount: 3000m),
            On(2026, 11, 22, amount: 1200m, concept: PaymentType.Refund)
        ];

        var kpis = PaymentKpis.From(rows, outstanding: 0m);

        Assert.Equal(8000m, kpis.GrossCollected);
        Assert.Equal(1200m, kpis.Refunded);
        Assert.Equal(6800m, kpis.NetCollected);
    }

    /// <summary>
    /// Lo fallido y lo pendiente no entran en el importe.
    /// </summary>
    [Fact]
    public void Failed_and_pending_are_counted_but_not_added_up()
    {
        List<PaymentMovement> rows =
        [
            On(2026, 11, 20, amount: 5000m),
            On(2026, 11, 21, amount: 9000m, status: PaymentStatus.Failed),
            On(2026, 11, 21, amount: 7000m, status: PaymentStatus.Failed),
            On(2026, 11, 22, amount: 2500m, status: PaymentStatus.Pending)
        ];

        var kpis = PaymentKpis.From(rows, outstanding: 0m);

        Assert.Equal(5000m, kpis.GrossCollected);
        Assert.Equal(5000m, kpis.NetCollected);

        Assert.Equal(2, kpis.FailedCount);
        Assert.Equal(1, kpis.PendingCount);
        Assert.Equal(2500m, kpis.PendingAmount);
        Assert.True(kpis.HasTrouble);
    }

    /// <summary>
    /// Un cobro devuelto entero entró y salió: el neto es cero, como en el corte de caja, y no se resta dos veces.
    /// </summary>
    [Fact]
    public void A_fully_refunded_payment_nets_to_zero()
    {
        List<PaymentMovement> rows =
        [
            On(2026, 11, 20, amount: 4000m, status: PaymentStatus.Refunded),
            On(2026, 11, 20, amount: 4000m, concept: PaymentType.Refund)
        ];

        var kpis = PaymentKpis.From(rows, outstanding: 0m);

        Assert.Equal(4000m, kpis.GrossCollected);
        Assert.Equal(4000m, kpis.Refunded);
        Assert.Equal(0m, kpis.NetCollected);
    }

    /// <summary>
    /// Los dos porcentajes suman cien exactos.
    /// </summary>
    [Theory]
    [InlineData(6500, 3500, 65, 35)]
    [InlineData(1000, 2000, 33, 67)]
    [InlineData(1, 2, 33, 67)]
    [InlineData(5000, 0, 100, 0)]
    [InlineData(0, 5000, 0, 100)]
    public void The_mix_splits_a_hundred_points_with_nothing_left_over(
        decimal gateway, decimal desk, int expectedGateway, int expectedDesk)
    {
        List<PaymentMovement> rows = [];

        if (gateway > 0)
            rows.Add(On(2026, 11, 20, amount: gateway, provider: PaymentProvider.Stripe));

        if (desk > 0)
            rows.Add(On(2026, 11, 20, amount: desk, provider: PaymentProvider.Cash));

        var kpis = PaymentKpis.From(rows, outstanding: 0m);

        Assert.True(kpis.HasMix);
        Assert.Equal(expectedGateway, kpis.GatewayPct);
        Assert.Equal(expectedDesk, kpis.DeskPct);
        Assert.Equal(100, kpis.GatewayPct + kpis.DeskPct);
    }

    /// <summary>
    /// Un reembolso resta del lado por el que salió el dinero.
    /// </summary>
    [Fact]
    public void The_refund_subtracts_from_the_channel_it_left_by()
    {
        List<PaymentMovement> rows =
        [
            On(2026, 11, 20, amount: 8000m, provider: PaymentProvider.Stripe),
            On(2026, 11, 21, amount: 2000m, provider: PaymentProvider.Cash),

            Make(amount: 3000m, provider: PaymentProvider.Stripe,
                 concept: PaymentType.Refund, recordedBy: "Ana Recepción",
                 paidAtLocal: new DateTime(2026, 11, 22, 12, 0, 0))
        ];

        var kpis = PaymentKpis.From(rows, outstanding: 0m);

        Assert.Equal(5000m, kpis.GatewayNet);
        Assert.Equal(2000m, kpis.DeskNet);
    }

    /// <summary>
    /// Sin cobros no se inventa un reparto.
    /// </summary>
    [Fact]
    public void With_no_payments_there_is_no_mix_to_split()
    {
        var kpis = PaymentKpis.From([], outstanding: 0m);

        Assert.False(kpis.HasMix);
        Assert.Equal("—", kpis.MixLabel);
        Assert.Equal(0, kpis.GatewayPct);
        Assert.Equal(0, kpis.DeskPct);
    }

    /// <summary>
    /// Si se devolvió más de lo que entró, tampoco hay reparto.
    /// </summary>
    [Fact]
    public void A_negative_period_produces_no_percentages()
    {
        List<PaymentMovement> rows =
        [
            On(2026, 11, 20, amount: 1000m, provider: PaymentProvider.Stripe),
            On(2026, 11, 21, amount: 4000m, provider: PaymentProvider.Stripe,
               concept: PaymentType.Refund),
            On(2026, 11, 21, amount: 2000m, provider: PaymentProvider.Cash)
        ];

        var kpis = PaymentKpis.From(rows, outstanding: 0m);

        Assert.Equal(-3000m, kpis.GatewayNet);
        Assert.False(kpis.HasMix);
        Assert.Equal("—", kpis.MixLabel);
    }

    /// <summary>
    /// El saldo por cobrar entra desde fuera y no se deduce de los pagos.
    /// </summary>
    [Fact]
    public void The_outstanding_balance_does_not_depend_on_the_movements()
    {
        var withRows = PaymentKpis.From([On(2026, 11, 20, amount: 5000m)], outstanding: 42_000m);
        var empty = PaymentKpis.From([], outstanding: 42_000m);

        Assert.Equal(42_000m, withRows.Outstanding);
        Assert.Equal(42_000m, empty.Outstanding);
    }

    [Fact]
    public void A_strip_with_no_movements_comes_out_at_zero()
    {
        var kpis = PaymentKpis.From([], outstanding: 0m);

        Assert.Equal(PaymentKpis.Empty, kpis);
        Assert.False(kpis.HasTrouble);
    }

    /// <summary>
    /// El origen separa a los externos del restaurante de los hospedados y de las reservas.
    /// </summary>
    [Fact]
    public void The_source_filter_isolates_the_restaurant_outsiders()
    {
        var filter = new PaymentFilter { Source = PaymentSource.RestaurantExternal };
        var outsider = On(2026, 11, 20) with { BookingId = null, Source = PaymentSource.RestaurantExternal };

        Assert.True(filter.HasAnyFilter);
        Assert.True(filter.Matches(outsider, Today));
        Assert.False(filter.Matches(On(2026, 11, 20), Today));
        Assert.False(filter.Matches(outsider with { Source = PaymentSource.RestaurantGuest }, Today));
    }

    /// <summary>El bloque de cada canal enseña su neto y cuántas filas lo forman.</summary>
    [Fact]
    public void A_channel_block_sums_up_net_and_movement_count()
    {
        var cut = new MethodCut(PaymentProvider.Cash, Net: 4800m, Count: 3);

        Assert.Equal("Efectivo", cut.Label);
        Assert.Equal("3 movimientos", cut.CountLabel);

        Assert.Equal("1 movimiento", new MethodCut(PaymentProvider.Cash, 100m, 1).CountLabel);
        Assert.Equal("0 movimientos", new MethodCut(PaymentProvider.Cash, 0m, 0).CountLabel);
    }
}
