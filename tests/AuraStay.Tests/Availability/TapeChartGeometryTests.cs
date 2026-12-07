using AuraStay.Web.Features.Hospitality.Availability.Models;
using Xunit;

namespace AuraStay.Tests.Availability;

/// <summary>
/// La colocación de barras es la única parte de la vista con aritmética de
/// verdad, y la que rompe el calendario si se equivoca en medio día.
/// </summary>
public class TapeChartGeometryTests
{
    private static readonly DateOnly Window = new(2026, 11, 24);
    private const int Days = 14;

    private static (double Offset, double Width, bool ClippedStart, bool ClippedEnd) Place(
        int fromOffset, int toOffset, int days = Days)
    {
        var geo = TapeSegment.Place(
            Window.AddDays(fromOffset), Window.AddDays(toOffset), Window, days);

        Assert.NotNull(geo);
        return geo!.Value;
    }

    [Fact]
    public void A_stay_starts_and_ends_at_half_a_cell()
    {
        var geo = Place(3, 6);

        Assert.Equal(3.5, geo.Offset);
        Assert.Equal(3.0, geo.Width);
        Assert.False(geo.ClippedStart);
        Assert.False(geo.ClippedEnd);
    }

    [Fact]
    public void Check_in_and_check_out_the_same_day_touch_without_overlapping()
    {
        var saliente = Place(3, 6);
        var entrante = Place(6, 9);

        var finDelSaliente = saliente.Offset + saliente.Width;

        Assert.Equal(finDelSaliente, entrante.Offset);
        Assert.Equal(6.5, entrante.Offset);
    }

    [Fact]
    public void A_single_night_spans_one_full_column_astride()
    {
        var geo = Place(5, 6);

        Assert.Equal(5.5, geo.Offset);
        Assert.Equal(1.0, geo.Width);
    }

    [Fact]
    public void What_starts_before_the_window_is_clipped_on_the_left()
    {
        var geo = Place(-5, 2);

        Assert.Equal(0, geo.Offset);
        Assert.Equal(2.5, geo.Width);
        Assert.True(geo.ClippedStart);
        Assert.False(geo.ClippedEnd);
    }

    [Fact]
    public void What_ends_after_the_window_is_clipped_on_the_right()
    {
        var geo = Place(11, 20);

        Assert.Equal(11.5, geo.Offset);
        Assert.Equal(Days - 11.5, geo.Width);
        Assert.False(geo.ClippedStart);
        Assert.True(geo.ClippedEnd);
    }

    [Fact]
    public void A_stay_crossing_the_whole_window_is_clipped_on_both_sides()
    {
        var geo = Place(-10, 30);

        Assert.Equal(0, geo.Offset);
        Assert.Equal(Days, geo.Width);
        Assert.True(geo.ClippedStart);
        Assert.True(geo.ClippedEnd);
    }

    [Theory]
    [InlineData(-30, -10)]
    [InlineData(40, 50)]
    public void What_never_touches_the_window_is_not_drawn(int from, int to) =>
        Assert.Null(TapeSegment.Place(Window.AddDays(from), Window.AddDays(to), Window, Days));

    [Fact]
    public void A_check_out_on_the_first_visible_day_peeks_half_a_cell()
    {
        var geo = Place(-3, 0);

        Assert.Equal(0, geo.Offset);
        Assert.Equal(0.5, geo.Width);
        Assert.True(geo.ClippedStart);
    }

    [Fact]
    public void A_check_in_on_the_last_visible_day_peeks_half_a_cell()
    {
        var geo = Place(Days - 1, Days + 3);

        Assert.Equal(Days - 0.5, geo.Offset);
        Assert.Equal(0.5, geo.Width);
        Assert.True(geo.ClippedEnd);
    }

    [Fact]
    public void A_span_without_nights_is_not_drawn()
    {
        Assert.Null(TapeSegment.Place(Window.AddDays(4), Window.AddDays(4), Window, Days));
    }

    [Fact]
    public void A_check_out_right_as_the_window_opens_leaves_no_trace()
    {
        Assert.Null(TapeSegment.Place(Window.AddDays(-4), Window.AddDays(-1), Window, Days));
    }

    [Theory]
    [InlineData(7)]
    [InlineData(14)]
    [InlineData(30)]
    public void The_width_never_escapes_the_window(int days)
    {
        for (var from = -40; from < days + 40; from++)
        {
            for (var length = 1; length <= 45; length++)
            {
                var geo = TapeSegment.Place(
                    Window.AddDays(from), Window.AddDays(from + length), Window, days);

                if (geo is null)
                    continue;

                Assert.True(geo.Value.Offset >= 0, $"offset {geo.Value.Offset} < 0");
                Assert.True(geo.Value.Width > 0, $"ancho {geo.Value.Width} <= 0");
                Assert.True(
                    geo.Value.Offset + geo.Value.Width <= days,
                    $"[{from}, {from + length}) se sale: {geo.Value.Offset}+{geo.Value.Width} > {days}");
            }
        }
    }
}
