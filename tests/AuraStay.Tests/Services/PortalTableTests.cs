using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Xunit;

namespace AuraStay.Tests.Services;

/// <summary>Lo que el portal ofrece al reservar mesa: días de la estancia y horas con lugar.</summary>
public sealed class PortalTableTests
{
    private static readonly DateOnly Wednesday = new(2026, 12, 30);
    private static readonly DateTime Morning = Wednesday.ToDateTime(new(9, 0));

    private static readonly Venue Brasa = new(Guid.NewGuid(), "Brasa", "", "", 10, null, true,
    [
        new(new CategoryTag(Guid.NewGuid(), "Comida", CategoryTone.Blue), [DayOfWeek.Wednesday], new(13, 0), new(16, 30)),
        new(new CategoryTag(Guid.NewGuid(), "Cena", CategoryTone.Blue), [DayOfWeek.Wednesday], new(18, 30), new(21, 0))
    ], false);

    private static IReadOnlyList<PortalMeal> Meals(int people, DateTime now, int bookedAtTwo = 0, int bookedAtNight = 0, TimeOnly? current = null) =>
        PortalTableRules.Meals(Brasa, Wednesday,
            [.. SlotPlan.For(Brasa, Wednesday).Select(s => new SlotCapacity(s.Slot, s.Service, s.Slot.Hour == 14 ? bookedAtTwo : s.Slot.Hour >= 18 ? bookedAtNight : 0, 10))],
            people, now, current);

    private static string[] Hours(PortalMeal meal) => [.. meal.Times.Select(t => t.Time.ToString("HH:mm"))];

    /// <summary>La última hora es una hora antes del cierre, como en la agenda del restaurante.</summary>
    [Fact]
    public void Each_service_offers_half_hours_until_its_last_table()
    {
        var meals = Meals(2, Morning);

        Assert.Equal(["Comida", "Cena"], meals.Select(m => m.Name));
        Assert.Equal(["13:00", "13:30", "14:00", "14:30", "15:00", "15:30"], Hours(meals[0]));
        Assert.Equal(["18:30", "19:00", "19:30", "20:00"], Hours(meals[1]));
    }

    /// <summary>Lo que no tiene lugar para todo el grupo no se enseña, ni el servicio que se queda sin horas.</summary>
    [Fact]
    public void Only_hours_with_room_for_the_group_are_shown()
    {
        var meals = Meals(4, Morning, bookedAtTwo: 7, bookedAtNight: 10);

        Assert.Equal(["13:00", "13:30", "15:00", "15:30"], Hours(Assert.Single(meals)));
        Assert.Contains(Meals(3, Morning, bookedAtTwo: 7)[0].Times, t => t.Time == new TimeOnly(14, 30) && t.Note == "Quedan 3");
    }

    [Fact]
    public void Hours_already_gone_are_not_shown() =>
        Assert.Equal(["15:30"], Hours(Meals(2, Wednesday.ToDateTime(new(15, 0)))[0]));

    [Fact]
    public void A_closed_day_offers_nothing() =>
        Assert.Empty(PortalTableRules.Meals(Brasa, Wednesday.AddDays(1), [], 2, Morning));

    /// <summary>El restaurante pudo anotar una hora que el portal no ofrece: al cambiarla sigue ahí.</summary>
    [Fact]
    public void The_current_time_of_a_table_stays_selectable() =>
        Assert.Contains("13:45", Hours(Meals(2, Morning, current: new(13, 45))[0]));

    [Theory]
    [InlineData(-2, 2, "Hoy,Mañana,Viernes")]
    [InlineData(-3, 0, "Hoy")]
    [InlineData(1, 2, "Mañana,Viernes")]
    [InlineData(-3, -1, "")]
    public void Days_are_the_ones_left_of_the_stay(int arrival, int departure, string names) =>
        Assert.Equal(names, string.Join(",", PortalTableRules.Days(Wednesday.AddDays(arrival), Wednesday.AddDays(departure), Wednesday).Select(d => d.Name)));

    [Fact]
    public void A_table_says_when_it_is()
    {
        Assert.Equal("Hoy a las 19:30", PortalTableRules.When(Wednesday, new(19, 30), Wednesday));
        Assert.Equal("Viernes 1 de enero a las 14:00", PortalTableRules.When(Wednesday.AddDays(2), new(14, 0), Wednesday));
    }

    [Theory]
    [InlineData(TableStatus.Confirmed, 14, true)]
    [InlineData(TableStatus.Pending, 14, true)]
    [InlineData(TableStatus.Confirmed, 9, false)]
    [InlineData(TableStatus.Seated, 14, false)]
    public void A_table_can_be_changed_until_its_time(TableStatus status, int hour, bool open) =>
        Assert.Equal(open, new PortalTable(Guid.NewGuid(), Brasa.Id, "Brasa", Wednesday, new(hour, 0), 2, null, status).IsOpen(Morning));
}
