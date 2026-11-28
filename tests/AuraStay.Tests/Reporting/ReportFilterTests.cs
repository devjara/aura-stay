using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using Xunit;

namespace AuraStay.Tests.Reporting;

/// <summary>
/// El periodo del reporte y el tramo de noches que produce.
/// </summary>
/// <remarks>
/// Es la pieza de la que cuelga todo lo demás: si el tramo está mal, la
/// ocupación, el ADR y la comparación contra el periodo anterior están mal a
/// la vez y de una forma que parece plausible. Por eso se prueba contra un
/// «hoy» fijo y no contra el reloj.
/// </remarks>
public class ReportFilterTests
{
    /// <summary>Un viernes, a mitad de mes, para que ningún borde salga por casualidad.</summary>
    private static readonly DateOnly Today = new(2026, 11, 13);

    [Fact]
    public void The_default_filter_is_this_month_and_does_not_count_as_a_filter()
    {
        var filter = new ReportFilter();

        Assert.Equal(ReportPeriod.ThisMonth, filter.Period);
        Assert.False(filter.HasAnyFilter);
    }

    [Fact]
    public void Any_criterion_set_turns_on_the_clear_button()
    {
        Assert.True(new ReportFilter { Period = ReportPeriod.Today }.HasAnyFilter);
        Assert.True(new ReportFilter { CategoryId = Guid.NewGuid() }.HasAnyFilter);
        Assert.True(new ReportFilter { Channel = BookingSource.AirbnbIcal }.HasAnyFilter);
    }

    [Fact]
    public void Today_is_a_single_night()
    {
        var range = new ReportFilter { Period = ReportPeriod.Today }.Resolve(Today);

        Assert.Equal(Today, range.From);
        Assert.Equal(Today, range.To);
        Assert.Equal(1, range.Nights);
    }

    [Fact]
    public void The_last_seven_days_include_today_and_add_up_to_seven()
    {
        var range = new ReportFilter { Period = ReportPeriod.Last7Days }.Resolve(Today);

        Assert.Equal(new DateOnly(2026, 11, 7), range.From);
        Assert.Equal(Today, range.To);
        Assert.Equal(7, range.Nights);
    }

    [Fact]
    public void This_month_starts_on_the_first_and_stops_today()
    {
        var range = new ReportFilter { Period = ReportPeriod.ThisMonth }.Resolve(Today);

        Assert.Equal(new DateOnly(2026, 11, 1), range.From);
        Assert.Equal(Today, range.To);
        Assert.Equal(13, range.Nights);
    }

    /// <summary>
    /// El mes en curso no se asoma al futuro.
    /// </summary>
    /// <remarks>
    /// Si llegara al día 30 el denominador de la ocupación contaría noches
    /// que todavía no se han podido dormir, y el porcentaje saldría bajo
    /// todos los días del mes menos el último.
    /// </remarks>
    [Fact]
    public void This_month_does_not_reach_into_the_future()
    {
        var range = new ReportFilter { Period = ReportPeriod.ThisMonth }.Resolve(Today);

        Assert.True(range.To <= Today);
    }

    [Fact]
    public void Last_month_is_the_whole_previous_month()
    {
        var range = new ReportFilter { Period = ReportPeriod.LastMonth }.Resolve(Today);

        Assert.Equal(new DateOnly(2026, 10, 1), range.From);
        Assert.Equal(new DateOnly(2026, 10, 31), range.To);
        Assert.Equal(31, range.Nights);
    }

    /// <summary>En enero el mes anterior cambia de año.</summary>
    [Fact]
    public void Last_month_crosses_the_year_boundary()
    {
        var range = new ReportFilter { Period = ReportPeriod.LastMonth }
            .Resolve(new DateOnly(2027, 1, 9));

        Assert.Equal(new DateOnly(2026, 12, 1), range.From);
        Assert.Equal(new DateOnly(2026, 12, 31), range.To);
    }

    /// <summary>Febrero de un bisiesto mide 29 y no 28.</summary>
    [Fact]
    public void Last_month_knows_about_leap_years()
    {
        var range = new ReportFilter { Period = ReportPeriod.LastMonth }
            .Resolve(new DateOnly(2028, 3, 5));

        Assert.Equal(29, range.Nights);
    }

    [Fact]
    public void The_last_ninety_days_add_up_to_ninety()
    {
        var range = new ReportFilter { Period = ReportPeriod.Last90Days }.Resolve(Today);

        Assert.Equal(90, range.Nights);
        Assert.Equal(Today, range.To);
    }

    [Fact]
    public void A_custom_range_is_honoured_as_typed()
    {
        var range = new ReportFilter
        {
            Period = ReportPeriod.Custom,
            CustomFrom = new DateOnly(2026, 3, 1),
            CustomTo = new DateOnly(2026, 3, 10)
        }.Resolve(Today);

        Assert.Equal(new DateOnly(2026, 3, 1), range.From);
        Assert.Equal(new DateOnly(2026, 3, 10), range.To);
        Assert.Equal(10, range.Nights);
    }

    /// <summary>
    /// Tecleando «hasta» antes que «desde» se pasa por un estado cruzado.
    /// </summary>
    /// <remarks>
    /// Se endereza en vez de devolver un tramo vacío: parpadear a cero
    /// mientras se escribe la fecha es peor que enseñar lo que el usuario
    /// claramente quiere decir.
    /// </remarks>
    [Fact]
    public void A_backwards_custom_range_is_straightened_instead_of_emptied()
    {
        var range = new ReportFilter
        {
            Period = ReportPeriod.Custom,
            CustomFrom = new DateOnly(2026, 5, 20),
            CustomTo = new DateOnly(2026, 5, 4)
        }.Resolve(Today);

        Assert.Equal(new DateOnly(2026, 5, 4), range.From);
        Assert.Equal(new DateOnly(2026, 5, 20), range.To);
        Assert.Equal(17, range.Nights);
    }

    /// <summary>La personalizada es la única que puede mirar adelante.</summary>
    [Fact]
    public void A_custom_range_may_look_into_the_future()
    {
        var range = new ReportFilter
        {
            Period = ReportPeriod.Custom,
            CustomFrom = Today.AddDays(10),
            CustomTo = Today.AddDays(20)
        }.Resolve(Today);

        Assert.True(range.From > Today);
        Assert.Equal(11, range.Nights);
    }

    [Fact]
    public void A_range_counts_both_ends_as_nights()
    {
        var range = new DateRange(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 3));

        Assert.Equal(3, range.Nights);
        Assert.True(range.Contains(new DateOnly(2026, 1, 1)));
        Assert.True(range.Contains(new DateOnly(2026, 1, 3)));
        Assert.False(range.Contains(new DateOnly(2026, 1, 4)));
    }

    /// <summary>
    /// El tramo de comparación mide lo mismo y termina justo antes.
    /// </summary>
    /// <remarks>
    /// Sin la misma longitud la variación compararía peras con manzanas: un
    /// mes de 30 días contra uno de 31 ya sale un 3 % peor sin que nada haya
    /// cambiado.
    /// </remarks>
    [Fact]
    public void The_previous_range_has_the_same_length_and_ends_the_day_before()
    {
        var range = new DateRange(new DateOnly(2026, 11, 10), new DateOnly(2026, 11, 16));
        var previous = range.Previous;

        Assert.Equal(range.Nights, previous.Nights);
        Assert.Equal(new DateOnly(2026, 11, 9), previous.To);
        Assert.Equal(new DateOnly(2026, 11, 3), previous.From);
    }

    [Fact]
    public void The_previous_range_of_a_single_night_is_the_night_before()
    {
        var previous = new DateRange(Today, Today).Previous;

        Assert.Equal(1, previous.Nights);
        Assert.Equal(Today.AddDays(-1), previous.From);
    }

    [Fact]
    public void The_two_ranges_never_share_a_night()
    {
        var range = new DateRange(new DateOnly(2026, 11, 1), new DateOnly(2026, 11, 30));
        var previous = range.Previous;

        Assert.True(previous.To < range.From);
    }

    [Fact]
    public void Every_period_has_its_own_label_and_a_file_safe_slug()
    {
        var periods = Enum.GetValues<ReportPeriod>();

        Assert.Equal(periods.Length, periods.Select(p => p.Label()).Distinct().Count());
        Assert.Equal(periods.Length, periods.Select(p => p.Slug()).Distinct().Count());

        foreach (var slug in periods.Select(p => p.Slug()))
        {
            Assert.Matches("^[a-z0-9-]+$", slug);
        }
    }

    /// <summary>
    /// Los cuatro canales se distinguen, y solo las OTAs cobran comisión.
    /// </summary>
    /// <remarks>
    /// Manual no es una OTA: es recepción tecleando, y no hay intermediario.
    /// Si contara como comisionable, el ahorro de la venta directa saldría
    /// más bajo de lo que es.
    /// </remarks>
    [Fact]
    public void Only_the_two_otas_charge_commission()
    {
        Assert.False(BookingSource.WebDirect.ChargesCommission());
        Assert.False(BookingSource.Manual.ChargesCommission());
        Assert.True(BookingSource.BookingIcal.ChargesCommission());
        Assert.True(BookingSource.AirbnbIcal.ChargesCommission());
    }

    [Fact]
    public void The_four_channels_differ_in_label_icon_and_colour()
    {
        Assert.Equal(4, ChannelText.All.Count);
        Assert.Equal(4, ChannelText.All.Select(c => c.Label()).Distinct().Count());
        Assert.Equal(4, ChannelText.All.Select(c => c.Icon()).Distinct().Count());
        Assert.Equal(4, ChannelText.All.Select(c => c.BarClass()).Distinct().Count());
    }
}
