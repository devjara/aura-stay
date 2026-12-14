using System.Net;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Dashboard;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Hospitality.Wristbands.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Wristbands;

/// <summary>
/// Las pulseras sin base de datos: cómo se reconoce una lectura, a quién se
/// le pueden poner y cómo las enseña el panel.
/// </summary>
public sealed class WristbandRulesTests
{
    private static readonly DateOnly Today = new(2026, 12, 11);

    /// <summary>
    /// El lector puede teclear el UID con o sin dos puntos y en minúsculas; el
    /// código impreso también se reconoce.
    /// </summary>
    [Theory]
    [InlineData("04:A2:9F:1C:8B:41:D7")]
    [InlineData("04a29f1c8b41d7")]
    [InlineData(" 04-A2-9F-1C-8B-41-D7 ")]
    [InlineData("pul-007")]
    public void A_read_matches_the_chip_uid_or_the_printed_code(string read) =>
        Assert.True(WristbandRules.Matches(read, "PUL-007", "04:A2:9F:1C:8B:41:D7"));

    /// <summary>Una lectura vacía o de otro chip no coincide.</summary>
    [Fact]
    public void An_empty_or_foreign_read_does_not_match()
    {
        Assert.False(WristbandRules.Matches("   ", "PUL-007", null));
        Assert.False(WristbandRules.Matches("04A29F1C8B41D8", "PUL-007", "04:A2:9F:1C:8B:41:D7"));
    }

    /// <summary>Solo las reservas confirmadas o en casa reciben pulseras.</summary>
    [Fact]
    public void Only_confirmed_or_in_house_stays_take_wristbands()
    {
        Assert.True(WristbandRules.AcceptsWristbands(BookingStatus.Confirmed));
        Assert.True(WristbandRules.AcceptsWristbands(BookingStatus.CheckedIn));
        Assert.False(WristbandRules.AcceptsWristbands(BookingStatus.Pending));
        Assert.False(WristbandRules.AcceptsWristbands(BookingStatus.CheckedOut));
    }

    /// <summary>
    /// Con pulseras en el inventario, la ficha de la puerta dice cuántas lleva
    /// de cuántas personas; sin inventario solo dice cuántas personas son.
    /// </summary>
    [Fact]
    public async Task Doors_show_worn_of_people_only_when_the_property_uses_wristbands()
    {
        var stay = new DoorStay(Guid.NewGuid(), "AUR-1", "Laura Esquivel", BookingStatus.CheckedIn, 2, 1, Today, Today.AddDays(2), 0m, true, 2);
        var unit = new DoorUnit(Guid.NewGuid(), "Cabaña 1", "Jardín", DoorStyle.Standard,
            [.. Enumerable.Range(0, 7).Select(i => new DoorDay(Today.AddDays(i), i == 0 ? DoorState.Occupied : DoorState.Free, i == 0 ? stay : null))]);

        var with = await RenderAsync<DashboardDoors>(new() { ["Doors"] = new DashboardDoorMap(Today, [unit], UsesWristbands: true) });
        var without = await RenderAsync<DashboardDoors>(new() { ["Doors"] = new DashboardDoorMap(Today, [unit]) });

        Assert.Contains("2 de 3 puestas", with);
        Assert.DoesNotContain("puestas", without);
        Assert.Contains("3 personas", without);
    }

    /// <summary>La tarjeta de accesos cuenta las libres y las puestas, o avisa que no hay inventario.</summary>
    [Fact]
    public async Task The_access_card_counts_free_and_worn_wristbands()
    {
        var html = await RenderAsync<DashboardAccessCard>(new() { ["Access"] = new DashboardAccess(3, 2, 1, 0, 12, [], 5, 20) });
        var empty = await RenderAsync<DashboardAccessCard>(new() { ["Access"] = new DashboardAccess(0, 0, 0, 0, 0, []) });

        Assert.Contains("Pulseras libres", html);
        Assert.Contains("5 puestas ahora", html);
        Assert.Contains("Sin pulseras en el inventario", empty);
    }

    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            ValueTask.FromException<TValue>(new InvalidOperationException("El render estático no ejecuta JavaScript."));
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);
    }
}
