using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;
using Xunit;

namespace AuraStay.Tests.Services;

/// <summary>Lo que el Inicio del portal le dice al huésped de su estancia, sus pedidos y el restaurante.</summary>
public sealed class PortalHomeTests
{
    private static readonly DateOnly Arrival = new(2026, 12, 28);

    private static InHouseStay Stay(int nights) => new(Guid.NewGuid(), "Olivo", "Ana", "AUR-1", Arrival, Arrival.AddDays(nights),
        new DateTimeOffset(Arrival.AddDays(nights).ToDateTime(new TimeOnly(12, 0))), "");

    [Theory]
    [InlineData(4, 0, "Sales el viernes 1 de enero", "Noche 1 de 4")]
    [InlineData(4, 2, "Sales el viernes 1 de enero", "Noche 3 de 4")]
    [InlineData(4, 3, "Sales mañana", "Noche 4 de 4")]
    [InlineData(4, 4, "Sales hoy", "4 noches")]
    [InlineData(1, 1, "Sales hoy", "1 noche")]
    [InlineData(0, 0, "Sales hoy", null)]
    public void The_stay_says_when_the_guest_leaves(int nights, int day, string title, string? caption)
    {
        var view = PortalStay.Of(Stay(nights), Arrival.AddDays(day));

        Assert.Equal((title, "12:00", caption), (view.Title, view.CheckoutTime, view.Caption));
        Assert.InRange(view.Night, 0, view.Nights);
    }

    private static CareOrderRow Order(string code, CareState state, int hoursAgo, CareChannel channel = CareChannel.Portal) =>
        new(Guid.NewGuid(), code, Guid.NewGuid(), Noon.AddHours(-hoursAgo), channel, CareBilling.Free, [], "",
            State: state, DeliveredAt: state == CareState.Delivered ? Noon.AddHours(-hoursAgo) : null);

    private static readonly DateTimeOffset Noon = new(new DateTime(2026, 12, 30, 12, 0, 0, DateTimeKind.Local));

    /// <summary>Lo de ayer, lo anulado y lo que recepción levantó por teléfono no ocupan el Inicio.</summary>
    [Fact]
    public void Home_shows_open_orders_and_only_the_last_one_finished_today()
    {
        CareOrderRow[] orders =
        [
            Order("OPEN-OLD", CareState.InProgress, 30), Order("OPEN-NEW", CareState.Received, 1),
            Order("DONE-EARLY", CareState.Delivered, 5), Order("DONE-LAST", CareState.Delivered, 2),
            Order("YESTERDAY", CareState.Delivered, 20), Order("VOID", CareState.Reversed, 1),
            Order("PHONE", CareState.Received, 1, CareChannel.Phone)
        ];

        var shown = PortalOrders.ForHome(orders, new DateOnly(2026, 12, 30));

        Assert.Equal(["OPEN-NEW", "OPEN-OLD", "DONE-LAST"], shown.Select(o => o.Code));
    }

    /// <summary>Un pedido cancelado se dice, pero sin una barra que prometa una entrega.</summary>
    [Fact]
    public void A_cancelled_order_has_no_step()
    {
        Assert.Null(PortalOrders.Step(CareState.Cancelled));
        Assert.Equal("Pedido cancelado", PortalOrders.Title(CareState.Cancelled));
        Assert.Equal(PortalOrders.Steps.Count - 1, PortalOrders.Step(CareState.Delivered));
    }

    [Theory]
    [InlineData("Spa y bienestar", "ri-leaf-line")]
    [InlineData("Parrillas", "ri-fire-line")]
    [InlineData("Romántico", "ri-heart-3-line")]
    [InlineData("Espacios", "ri-hand-heart-line")]
    [InlineData("Tours", "ri-hand-heart-line")]
    public void A_category_gets_an_icon_even_if_its_name_is_unknown(string name, string icon) =>
        Assert.Equal(icon, PortalCategoryIcon.For(new CategoryTag(Guid.NewGuid(), name, CategoryTone.Blue)));

    [Fact]
    public void Food_always_uses_the_restaurant_icon() =>
        Assert.Equal("ri-restaurant-2-line", PortalCategoryIcon.For(CareFood.Category));

    [Theory]
    [InlineData(DayOfWeek.Monday, "Hoy, 13:00–16:30 y 18:30–23:00")]
    [InlineData(DayOfWeek.Tuesday, "Hoy, 13:00–16:30")]
    [InlineData(DayOfWeek.Sunday, "Hoy no abre")]
    public void A_venue_tells_its_hours_for_the_day(DayOfWeek day, string text)
    {
        VenueSchedule[] shifts =
        [
            new(CategoryTag.None, [DayOfWeek.Monday], new(18, 30), new(23, 0)),
            new(CategoryTag.None, [DayOfWeek.Monday, DayOfWeek.Tuesday], new(13, 0), new(16, 30))
        ];
        Assert.Equal(text, VenueHours.Today(new Venue(Guid.NewGuid(), "Brasa", "", "", 10, null, true, shifts, false), day));
    }

    /// <summary>Sin horarios no se inventa ninguno.</summary>
    [Fact]
    public void A_venue_without_shifts_sends_the_guest_to_reception() =>
        Assert.Equal("Consulta el horario en recepción",
            VenueHours.Today(new Venue(Guid.NewGuid(), "Brasa", "", "", 10, null, true, [], false), DayOfWeek.Monday));
}
