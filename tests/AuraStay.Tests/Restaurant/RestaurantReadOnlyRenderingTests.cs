using AuraStay.Tests.Support.Fixtures;
using System.Net;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableBookings;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Restaurant;

/// <summary>
/// El permiso del servidor también debe reflejarse en el HTML: antes los
/// perfiles de consulta recibían controles de escritura en todas estas vistas.
/// </summary>
public sealed class RestaurantReadOnlyRenderingTests
{
    private static readonly Venue Restaurant = new(Guid.NewGuid(), "Brasa", "Cocina regional", "Casual",
        30, null, true, [], false);
    private static readonly Dish Plate = new(Guid.NewGuid(), Restaurant.Id, "Ensalada", "De temporada",
        DishTags.Starters, 180m, [], null, true);
    private static readonly TableBooking Table = new(Guid.NewGuid(), Restaurant.Id, new(2026, 12, 4),
        new(19, 0), 2, "Comensal", null, null, null, TableStatus.Pending, DateTime.UtcNow);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Venue_table_keeps_reading_available_and_gates_writes(bool canEdit)
    {
        var html = await RenderAsync<VenueTable>(new()
        {
            ["Venues"] = new[] { Restaurant }, ["CanEdit"] = canEdit
        });
        AssertButton(html, "Ver la carta de Brasa", true);
        AssertButton(html, "Editar Brasa", canEdit);
        AssertButton(html, "Editar los horarios de Brasa", canEdit);
        AssertButton(html, "Eliminar Brasa", canEdit);
        Assert.Equal(!canEdit, Control(html, "input", "Activar el restaurante Brasa").Contains("disabled"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Venue_cards_allow_the_menu_but_gate_editing(bool canEdit)
    {
        var html = await RenderAsync<VenueCards>(new()
        {
            ["Venues"] = new[] { Restaurant }, ["CanEdit"] = canEdit
        });
        Assert.Contains("Ver carta", html);
        var edit = Regex.Match(html, "<button[^>]*>\\s*<i[^>]*></i>Editar\\s*</button>").Value;
        Assert.NotEmpty(edit);
        Assert.Equal(!canEdit, edit.Contains("disabled"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Dish_table_gates_edit_duplicate_delete_and_availability(bool canEdit)
    {
        var html = await RenderAsync<DishTable>(new()
        {
            ["Dishes"] = new[] { Plate }, ["VenueName"] = Restaurant.Name, ["CanEdit"] = canEdit
        });
        foreach (var action in new[] { "Editar", "Duplicar", "Eliminar" })
            AssertButton(html, $"{action} Ensalada", canEdit);
        Assert.Equal(!canEdit, Control(html, "input", "Marcar Ensalada como disponible hoy").Contains("disabled"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Table_view_only_offers_transitions_and_editing_to_editors(bool canEdit)
    {
        var html = await RenderAsync<TableBookingTable>(new()
        {
            ["Bookings"] = new[] { Table }, ["Venues"] = new[] { Restaurant }, ["CanEdit"] = canEdit
        });
        Assert.Contains("Comensal", html);
        Assert.Equal(canEdit, html.Contains("aria-label=\"Editar la mesa de Comensal\""));
        Assert.Equal(canEdit, html.Contains("aria-label=\"Confirmar la mesa de Comensal\""));
        Assert.Equal(canEdit, html.Contains("aria-label=\"Cancelar la mesa de Comensal\""));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Agenda_gates_quick_add_and_table_actions(bool canEdit)
    {
        var slots = new[] { new SlotAgenda.SlotGroup(new(Table.Slot, MealPeriod.Dinner, 2, 30), [Table]) };
        var html = await RenderAsync<SlotAgenda>(new()
        {
            ["Groups"] = new[] { new SlotAgenda.VenueGroup(Restaurant, slots) }, ["CanEdit"] = canEdit
        });
        AssertButton(html, "Nueva reserva en Brasa a las 19:00", canEdit);
        Assert.Equal(canEdit, html.Contains("aria-label=\"Editar la mesa de Comensal\""));
        Assert.Equal(canEdit, html.Contains("aria-label=\"Confirmar la mesa de Comensal\""));
    }

    private static void AssertButton(string html, string label, bool enabled) =>
        Assert.Equal(!enabled, Control(html, "button", label).Contains("disabled"));

    private static string Control(string html, string tag, string label)
    {
        var match = Regex.Match(html, $"<{tag}\\b[^>]*aria-label=\"{Regex.Escape(label)}\"[^>]*>");
        Assert.True(match.Success, $"Falta el control {label}.");
        return match.Value;
    }

    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var component = await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return WebUtility.HtmlDecode(component.ToHtmlString());
        });
    }
}
