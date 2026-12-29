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
using Microsoft.JSInterop;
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
            ["Venues"] = new[] { Restaurant }, ["CanEdit"] = canEdit, ["Now"] = new DateTime(2026, 12, 29, 14, 10, 0)
        });
        AssertVenueActions(html, canEdit);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Venue_sheet_offers_every_action_and_gates_writes(bool canEdit)
    {
        var html = await RenderAsync<VenueSheet>(new()
        {
            ["Venue"] = Restaurant, ["CanEdit"] = canEdit, ["Now"] = new DateTime(2026, 12, 29, 14, 10, 0)
        });
        AssertVenueActions(html, canEdit);
    }

    /// <summary>Un restaurante nuevo no trae turnos ni horas inventadas, y el botón dice por qué no guarda.</summary>
    [Fact]
    public async Task A_new_venue_starts_without_invented_hours()
    {
        var html = await RenderAsync<VenueModal>(new() { ["IsOpen"] = true, ["StartOnSchedules"] = true, ["Services"] = MealOptions });

        Assert.Contains("Aún no hay turnos", html);
        Assert.Contains("Escribe el nombre del restaurante.", html);
        Assert.Matches(@"disabled[^>]*>\s*Crear restaurante", html);
    }

    /// <summary>El selector enseña la lista de Categorías, también lo que dio de alta el negocio.</summary>
    [Fact]
    public async Task The_shift_offers_the_services_of_the_business()
    {
        var venue = Restaurant with { Schedules = [new(MealTags.Lunch, WeekDays.MondayFirst, new(13, 0), new(16, 0))] };
        var html = await RenderAsync<VenueModal>(new() { ["IsOpen"] = true, ["StartOnSchedules"] = true, ["Editing"] = venue, ["Services"] = MealOptions });

        Assert.Contains(">Brunch</option>", html);
        Assert.Matches(@"selected[^>]*>Comida</option>", html);
        Assert.Contains("Agregar servicio", html);
        Assert.DoesNotMatch(@"disabled[^>]*>\s*Guardar cambios", html);
    }

    /// <summary>Las tarjetas y la ficha toman el nombre y el color de la categoría, en el orden del día.</summary>
    [Fact]
    public async Task Cards_and_sheet_use_the_name_and_tone_of_the_service()
    {
        var brunch = new CategoryTag(Guid.NewGuid(), "Brunch", CategoryTone.Pink, 99);
        var venue = Restaurant with { Schedules = [new(MealTags.Dinner, WeekDays.MondayFirst, new(19, 0), new(23, 0)), new(brunch, WeekDays.MondayFirst, new(10, 0), new(13, 0))] };
        var now = new DateTime(2026, 12, 29, 14, 10, 0);

        foreach (var html in new[]
        {
            await RenderAsync<VenueCards>(new() { ["Venues"] = new[] { venue }, ["Now"] = now }),
            await RenderAsync<VenueSheet>(new() { ["Venue"] = venue, ["Now"] = now })
        })
        {
            Assert.Contains("category-tone--pink", html);
            Assert.True(html.IndexOf("Brunch", StringComparison.Ordinal) < html.IndexOf("Cena", StringComparison.Ordinal));
        }
    }

    private static readonly IReadOnlyList<CategoryOption> MealOptions =
        [.. MealTags.All.Append(new(Guid.NewGuid(), "Brunch", CategoryTone.Pink, 99)).Select(t => new CategoryOption(t.Id, t.Name, t.Tone, t.SortOrder, []))];

    private static void AssertVenueActions(string html, bool canEdit)
    {
        AssertButton(html, "Ver la carta de Brasa", true);
        foreach (var action in new[] { "Editar Brasa", "Editar los horarios de Brasa", "Desactivar Brasa", "Eliminar Brasa" })
            AssertButton(html, action, canEdit);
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
        var slots = new[] { new SlotAgenda.SlotGroup(new(Table.Slot, MealTags.Dinner, 2, 30), [Table]) };
        var html = await RenderAsync<SlotAgenda>(new()
        {
            ["Groups"] = new[] { new SlotAgenda.VenueGroup(Restaurant, slots) }, ["CanEdit"] = canEdit
        });
        AssertButton(html, "Nueva reserva en Brasa a las 19:00", canEdit);
        Assert.Equal(canEdit, html.Contains("aria-label=\"Editar la mesa de Comensal\""));
        Assert.Equal(canEdit, html.Contains("aria-label=\"Confirmar la mesa de Comensal\""));
    }

    /// <summary>Con un solo restaurante se reserva desde su ficha: ni en una hora llena, ni en una que ya pasó, ni sin permiso.</summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task A_single_venue_offers_only_the_hours_that_can_be_booked(bool canEdit)
    {
        var html = await RenderAsync<OccupancyStrip>(Strip(canEdit, Occupied("Brasa")));

        AssertButton(html, "Reservar a las 13:00", false);
        AssertButton(html, "Reservar a las 19:00", canEdit);
        AssertButton(html, "Reservar a las 20:00", false);
        Assert.Contains("Ya pasó", html);
        Assert.Contains("Sin lugar", html);
        Assert.DoesNotContain("occupancy-grid", html);
    }

    /// <summary>Con varios, cada tarjeta filtra; el que no abre dice cuándo vuelve.</summary>
    [Fact]
    public async Task Several_venues_become_cards_that_filter()
    {
        var closed = Occupied("Olivo") with { Slots = [], NextOpening = new DateTime(2026, 12, 31, 7, 0, 0) };
        var html = await RenderAsync<OccupancyStrip>(Strip(true, Occupied("Brasa"), closed));

        AssertButton(html, "Ver solo las mesas de Brasa. Lleno a las 20:00", true);
        Assert.Contains("Abre el jueves a las 07:00", html);
        Assert.DoesNotContain("Reservar a las", html);
    }

    private static VenueOccupancy Occupied(string name) => new(Guid.NewGuid(), name, "Parrilla", new("peach", "mesa.webp"), 12, 3,
        [new(new(13, 0), MealTags.Lunch, 2, 10), new(new(19, 0), MealTags.Dinner, 0, 10), new(new(20, 0), MealTags.Dinner, 10, 10)]);

    private static Dictionary<string, object?> Strip(bool canEdit, params VenueOccupancy[] venues) => new()
    {
        ["Occupancy"] = venues, ["CanEdit"] = canEdit, ["Now"] = new TimeOnly(18, 0),
        ["Date"] = new DateOnly(2026, 12, 29), ["Today"] = new DateOnly(2026, 12, 29)
    };

    private static void AssertButton(string html, string label, bool enabled) =>
        Assert.Equal(!enabled, Control(html, "button", label).Contains("disabled"));

    private static string Control(string html, string tag, string label)
    {
        var match = Regex.Match(html, $"<{tag}\\b[^>]*aria-label=\"{Regex.Escape(label)}\"[^>]*>");
        Assert.True(match.Success, $"Falta el control {label}.");
        return match.Value;
    }

    private sealed class SilentScript : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => default;
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => default;
    }

    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime>(new SilentScript()).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var component = await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return WebUtility.HtmlDecode(component.ToHtmlString());
        });
    }
}
