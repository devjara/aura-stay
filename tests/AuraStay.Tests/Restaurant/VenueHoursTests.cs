using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using Xunit;

namespace AuraStay.Tests.Restaurant;

public sealed class VenueHoursTests
{
    private static readonly DayOfWeek[] Weekend = [DayOfWeek.Friday, DayOfWeek.Saturday];
    private static readonly DayOfWeek[] ClosedMondayAndTuesday =
        [DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    private static Venue With(bool active, params VenueSchedule[] schedules) =>
        new(Guid.NewGuid(), "Brasa", "Parrilla", "Casual", 30, null, active, schedules, false);

    private static VenueSchedule Shift(CategoryTag service, int from, int to, params DayOfWeek[] days) =>
        new(service, days, new TimeOnly(from, 0), new TimeOnly(to, 0));

    /// <summary>El 29 de diciembre de 2026 es martes.</summary>
    [Theory]
    [InlineData(12, 59, false, "Abre hoy a las 13:00")]
    [InlineData(13, 0, true, "Abierto: comida hasta las 16:00")]
    [InlineData(16, 0, false, "Abre hoy a las 19:00")]
    [InlineData(19, 30, true, "Abierto: cena hasta las 23:00")]
    [InlineData(23, 0, false, "Cerró por hoy. Mañana, desde las 13:00")]
    public void The_status_follows_the_shifts_of_the_day(int hour, int minute, bool open, string text)
    {
        var venue = With(true, Shift(MealTags.Dinner, 19, 23, WeekDays.MondayFirst), Shift(MealTags.Lunch, 13, 16, WeekDays.MondayFirst));
        Assert.Equal(new VenueStatus(open, text), VenueHours.StatusAt(venue, new DateTime(2026, 12, 29, hour, minute, 0)));
    }

    [Fact]
    public void A_closed_day_says_when_it_opens_again()
    {
        var now = new DateTime(2026, 12, 29, 14, 10, 0);
        Assert.Equal("Hoy no abre. Mañana, desde las 19:00", VenueHours.StatusAt(With(true, Shift(MealTags.Dinner, 19, 23, ClosedMondayAndTuesday)), now).Text);
        Assert.Equal("Hoy no abre. El viernes, desde las 19:00", VenueHours.StatusAt(With(true, Shift(MealTags.Dinner, 19, 23, Weekend)), now).Text);
        Assert.Equal("Cerró por hoy. El martes, desde las 08:00", VenueHours.StatusAt(With(true, Shift(MealTags.Breakfast, 8, 11, DayOfWeek.Tuesday)), now).Text);
    }

    [Fact]
    public void Inactive_and_unscheduled_venues_are_never_open()
    {
        var now = new DateTime(2026, 12, 29, 14, 10, 0);
        Assert.Equal(new VenueStatus(false, "Inactivo: no admite reservas"), VenueHours.StatusAt(With(false, Shift(MealTags.Lunch, 13, 16, WeekDays.MondayFirst)), now));
        Assert.Equal(new VenueStatus(false, "Sin horarios"), VenueHours.StatusAt(With(true), now));
    }

    [Fact]
    public void Days_are_described_by_what_is_shorter()
    {
        Assert.Equal("Todos los días", VenueHours.DescribeDays(WeekDays.MondayFirst));
        Assert.Equal("Cierra lunes y martes", VenueHours.DescribeDays(ClosedMondayAndTuesday));
        Assert.Equal("Abre viernes y sábado", VenueHours.DescribeDays(Weekend));
        Assert.Equal("Sin días", VenueHours.DescribeDays([]));
    }

    /// <summary>Filtrar la lista no cambia el color ni la mesa de un restaurante.</summary>
    [Fact]
    public void The_look_depends_on_the_whole_catalog()
    {
        Venue[] catalog = [With(true), With(true), With(true)];
        Assert.Equal(new VenueLook("lilac", "/assets/images/restaurant/table-long.webp"), VenueLook.Of(catalog[2], catalog));
        Assert.NotEqual(VenueLook.Of(catalog[0], catalog), VenueLook.Of(catalog[1], catalog));
    }
}
