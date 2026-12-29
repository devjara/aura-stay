using System.Net;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableService;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Restaurant;

/// <summary>Los lugares al sentar sin reserva: la cuenta y lo que enseña el panel.</summary>
public sealed class WalkInPanelTests
{
    private static readonly DateTime Tuesday = new(2026, 12, 29, 20, 10, 0);

    private static readonly Venue Restaurant = new(Guid.NewGuid(), "Brasa", "Parrilla", "", 20, null, true,
        [new(MealTags.Dinner, [DayOfWeek.Tuesday], new(18, 30), new(23, 0))], false);

    /// <summary>Solo cuenta el horario en curso: sentados por un lado y reservados por llegar por otro.</summary>
    [Fact]
    public void The_room_counts_only_the_seating_under_way()
    {
        var room = SeatingRoom.At(Restaurant, Tuesday,
        [
            new(new(19, 30), 6, TableStatus.Confirmed),
            new(new(19, 52), 4, TableStatus.Seated),
            new(new(18, 30), 9, TableStatus.Seated),
            new(new(20, 30), 9, TableStatus.Pending),
            new(new(19, 30), 9, TableStatus.Cancelled)
        ]);

        Assert.Equal((new TimeOnly(19, 30), 4, 6, 10), (room.Seating, room.Seated, room.Expected, room.Free));
        Assert.Null(room.Refuse(10));
        Assert.Equal("Quedan 10 lugares y son 11.", room.Refuse(11));
    }

    /// <summary>Fuera de horario no hay cupo que respetar, y se dice cuándo abre.</summary>
    [Fact]
    public void Outside_the_schedule_there_is_no_limit()
    {
        var room = SeatingRoom.At(Restaurant, Tuesday.Date.AddHours(16), []);

        Assert.False(room.IsOpen);
        Assert.Equal(new TimeOnly(18, 30), room.Opens);
        Assert.Null(room.Refuse(30));
        Assert.Null(SeatingRoom.At(Restaurant, Tuesday.Date.AddHours(23), []).Opens);
    }

    [Fact]
    public async Task The_panel_shows_the_room_and_stops_a_group_that_does_not_fit()
    {
        var html = await RenderAsync(new("Brasa", new(19, 30), 20, 4, 6));
        Assert.Contains("Quedan 10 de 20 lugares", html);
        Assert.Matches("Reservados por llegar <b[^>]*>6</b>", html);
        Assert.False(IsSeatDisabled(html));

        html = await RenderAsync(new("Brasa", new(19, 30), 20, 19, 0));
        Assert.Contains("Queda 1 lugar y son 2.", html);
        Assert.True(IsSeatDisabled(html));

        Assert.True(IsSeatDisabled(await RenderAsync(null)));
    }

    private static bool IsSeatDisabled(string html) => html.Split("type=\"submit\"")[1].Split('>')[0].Contains("disabled");

    private static async Task<string> RenderAsync(SeatingRoom? room)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode(
            (await renderer.RenderComponentAsync<WalkInPanel>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Room"] = room }))).ToHtmlString()));
    }
}
