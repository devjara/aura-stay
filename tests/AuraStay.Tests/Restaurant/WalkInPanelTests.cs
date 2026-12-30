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

    /// <summary>Quien sigue sentado ocupa lugar aunque llegara antes; de las reservas por llegar solo cuentan las del horario en curso.</summary>
    [Fact]
    public void The_room_counts_everyone_still_seated_and_the_arrivals_of_now()
    {
        var room = SeatingRoom.At(Restaurant, Tuesday,
        [
            new(new(19, 30), 6, TableStatus.Confirmed),
            new(new(19, 52), 4, TableStatus.Seated),
            new(new(18, 30), 3, TableStatus.Seated),
            new(new(18, 30), 9, TableStatus.Released),
            new(new(18, 30), 9, TableStatus.Confirmed),
            new(new(20, 30), 9, TableStatus.Pending),
            new(new(19, 30), 9, TableStatus.Cancelled)
        ]);

        Assert.Equal((new TimeOnly(19, 30), 7, 6, 7), (room.Seating, room.Seated, room.Expected, room.Free));
        Assert.Null(room.Refuse(7));
        Assert.Equal("Quedan 7 lugares y son 8.", room.Refuse(8));
    }

    /// <summary>Fuera de horario no se sienta a nadie, y se dice por qué. Solo se espera si hoy todavía abre.</summary>
    [Fact]
    public void Outside_the_schedule_nobody_is_seated()
    {
        var room = SeatingRoom.At(Restaurant, Tuesday.Date.AddHours(16), []);

        Assert.False(room.IsOpen);
        Assert.Equal(new TimeOnly(18, 30), room.Opens);
        Assert.Equal("Brasa abre a las 18:30.", room.Refuse(2));
        Assert.True(room.CanWait(2));
        Assert.False(room.CanWait(21));

        var late = SeatingRoom.At(Restaurant, Tuesday.Date.AddHours(23), []);
        Assert.Equal("Brasa ya cerró por hoy.", late.Refuse(2));
        Assert.False(late.CanWait(2));

        var dayOff = SeatingRoom.At(Restaurant, Tuesday.AddDays(1), []);
        Assert.Equal("Brasa no tiene horario hoy.", dayOff.Refuse(2));
        Assert.False(dayOff.CanWait(2));
    }

    /// <summary>Quien llega no se salta a los que esperan; el que esperaba sí se sienta si cabe.</summary>
    [Fact]
    public void A_queue_goes_before_new_arrivals()
    {
        var room = new SeatingRoom("Brasa", new(19, 30), 20, 4, 6) { Queue = [new(Guid.NewGuid(), "Soto", 4, Tuesday)] };

        Assert.Equal("Hay 1 grupo esperando antes.", room.Refuse(2));
        Assert.Null(room.RefuseWaiting(4));
        Assert.True(room.CanWait(2));
    }

    [Fact]
    public async Task The_panel_shows_the_room_and_stops_a_group_that_does_not_fit()
    {
        var html = await RenderAsync(new("Brasa", new(19, 30), 20, 4, 6));
        Assert.Contains("Quedan 10 de 20 lugares", html);
        Assert.Matches("Reservados por llegar <b[^>]*>6</b>", html);
        Assert.Contains("Escribe el nombre: queda en el historial.", html);
        Assert.True(IsSeatDisabled(html));

        html = await RenderAsync(new("Brasa", new(19, 30), 20, 19, 0));
        Assert.Contains("Queda 1 lugar y son 2.", html);
        Assert.Contains("Mandar a espera", html);
        Assert.True(IsSeatDisabled(html));

        Assert.True(IsSeatDisabled(await RenderAsync(null)));
    }

    /// <summary>
    /// Cerrado, el aviso dice qué pasa y cuándo vuelve a abrir, y no deja un
    /// formulario que no sirve. Si abre más tarde, se puede apuntar en espera.
    /// </summary>
    [Fact]
    public async Task A_closed_restaurant_says_when_it_opens_again()
    {
        var html = await RenderAsync(SeatingRoom.At(Restaurant, Tuesday.Date.AddHours(23.5), []));
        Assert.Contains("Brasa ya cerró por hoy", html);
        Assert.Contains("Hoy atendió de ", html);
        Assert.Contains("Vuelve a abrir el martes ", html);
        Assert.Contains("Reservar para otro día", html);
        Assert.DoesNotContain("<form", html);

        html = await RenderAsync(SeatingRoom.At(Restaurant, Tuesday.Date.AddDays(6).AddHours(12), []));
        Assert.Contains("Hoy Brasa no abre", html);
        Assert.Contains("Vuelve a abrir mañana a las ", html);

        html = await RenderAsync(SeatingRoom.At(Restaurant with { Schedules = [] }, Tuesday, []));
        Assert.Contains("Brasa todavía no tiene horarios", html);
        Assert.Contains("Poner horarios", html);

        html = await RenderAsync(SeatingRoom.At(Restaurant, Tuesday.Date.AddHours(17), []));
        Assert.Contains("Brasa abre a las 18:30", html);
        Assert.Contains("Mandar a espera", html);
    }

    /// <summary>Con más de cuatro personas se proponen las mesas que hay que juntar; con pocas no se pregunta.</summary>
    [Fact]
    public async Task A_large_group_is_offered_several_tables()
    {
        var html = await RenderAsync<LargeGroup>(new("Brasa", new(19, 30), 20, 4, 0));
        Assert.Contains("12 personas en 3 mesas", html);
        Assert.Contains("Proponemos una mesa por cada 4 personas", html);
        Assert.DoesNotContain("Mesas juntas", await RenderAsync(new("Brasa", new(19, 30), 20, 4, 0)));
    }

    public sealed class LargeGroup : WalkInPanel
    {
        protected override void OnInitialized() =>
            typeof(WalkInPanel).GetField("_people", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.SetValue(this, 12);
    }

    private static bool IsSeatDisabled(string html) => html.Split("type=\"submit\"")[1].Split('>')[0].Contains("disabled");

    private static Task<string> RenderAsync(SeatingRoom? room) => RenderAsync<WalkInPanel>(room);

    private static async Task<string> RenderAsync<T>(SeatingRoom? room) where T : WalkInPanel
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode(
            (await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Room"] = room }))).ToHtmlString()));
    }
}
