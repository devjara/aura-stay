using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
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

public sealed class ServiceWorkspaceTests
{
    private static readonly Guid Reservation = Guid.NewGuid();
    private static readonly DateTime Created = new(2026, 12, 11, 19, 0, 0, DateTimeKind.Utc);
    private static TableLineView Line(int seat, string name, TableLineState state, params DietFlag[] clashes) => new(Guid.NewGuid(), seat, null, name, 100m, 1, state, null, null, clashes, Created, null, null);
    private static TableView Table(TableStatus status = TableStatus.Seated) => new(Reservation, Guid.NewGuid(), "Brasa & Mar", new(13, 0), null, "Camila Gallardo", 2, status, null, new Dictionary<int, IReadOnlyList<DietFlag>> { [2] = [DietFlag.Shellfish] }, [Line(1, "Rib eye", TableLineState.Pending), Line(2, "Pulpo", TableLineState.InKitchen, DietFlag.Shellfish), Line(2, "Cancelado de prueba", TableLineState.Cancelled)], []);
    private static readonly DishOption[] Menu = [new(Guid.NewGuid(), "Pulpo", 620m, true, [DietTag.Shellfish]), new(Guid.NewGuid(), "Pesca agotada", 1150m, false, [DietTag.GlutenFree]), new(Guid.NewGuid(), "Ensalada de maíz", 190m, true, [DietTag.Vegetarian])];

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reading_permissions_gate_ordering_and_allergy_controls(bool canEdit)
    {
        await RenderAsync(Table(), canEdit, 2, async (html, _, _) =>
        {
            Assert.Contains("Camila Gallardo", html());
            Assert.Contains("Choca con: Mariscos", html());
            Assert.Contains($"/restaurant/checks/{Reservation}", html());
            Assert.Equal(canEdit, html().Contains("Mandar a cocina"));
            Assert.Equal(canEdit, html().Contains("Alergias de la mesa</button>"));
            Assert.Equal(canEdit, html().Contains("Agregar Pulpo a Silla 2"));
            Assert.Equal(canEdit, html().Contains(">Servido</button>"));
            Assert.DoesNotContain("Cancelado de prueba", html());
            await Task.CompletedTask;
        });
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Waiting_tables_keep_the_menu_readable_and_cannot_order(bool canEdit)
    {
        await RenderAsync(Table(TableStatus.Pending), canEdit, 1, async (html, _, _) =>
        {
            Assert.Contains("La mesa aún no llega", html());
            Assert.Equal(canEdit, html().Contains(">Sentar</button>"));
            Assert.DoesNotContain("Mandar a cocina", html());
            Assert.DoesNotContain("Silla que está pidiendo", html());
            if (canEdit) Assert.Contains("disabled", Button(html(), "Agregar Pulpo a Silla 1"));
            Assert.Contains("Sienta la mesa para pedir.", html());
            await Task.CompletedTask;
        });
    }

    [Fact]
    public async Task All_seat_clashes_stay_visible_and_the_bulk_action_does_not_serve_them()
    {
        await RenderAsync(Table(), true, 1, async (html, _, _) =>
        {
            Assert.Contains("Revisa también las otras sillas", html());
            Assert.Contains("Silla 2: Pulpo", html());
            Assert.Contains("aria-labelledby=\"service-seat-title-2\"", html());
            Assert.Equal(2, Regex.Matches(html(), "class=\"service-active-seat\"").Count);
            Assert.DoesNotContain("Servir lo de cocina", html());
            Assert.DoesNotContain("Ya confirmé, servir", html());
            await Task.CompletedTask;
        });
    }

    [Fact]
    public async Task Confirmation_replaces_the_serve_action_only_for_the_requested_line()
    {
        var table = Table();
        await RenderAsync(table, true, 2, async (html, harness, renderer) =>
        {
            await renderer.Dispatcher.InvokeAsync(() => harness.Confirm(table.Lines[1].Id));
            Assert.Contains("Ya confirmé, servir", html());
            Assert.DoesNotContain(">Servido</button>", html());
            Assert.Contains("Confirma con el comensal antes de servir.", html());
        });
    }

    [Fact]
    public async Task Search_ignores_accents_and_resets_when_the_reservation_changes()
    {
        await RenderAsync(Table(), true, 2, async (html, harness, renderer) =>
        {
            Assert.Contains("disabled", Button(html(), "Agregar Pesca agotada a Silla 2"));
            Assert.Contains("Choca con su alergia (Mariscos)", html());
            await renderer.Dispatcher.InvokeAsync(() => harness.SearchFor("MAIZ"));
            Assert.Contains("Ensalada de maíz", html());
            Assert.DoesNotContain("Agregar Pulpo", html());
            await renderer.Dispatcher.InvokeAsync(() => harness.SearchFor("sin coincidencia"));
            Assert.Contains("No encontramos ese platillo.", html());
            await renderer.Dispatcher.InvokeAsync(() => harness.ReplaceView(Table() with { ReservationId = Guid.NewGuid(), PartySize = 1 }));
            Assert.Contains("Agregar Pulpo a Silla 1", html());
            Assert.DoesNotContain("No encontramos ese platillo.", html());
        });
    }

    private static string Button(string html, string label) => Regex.Match(html, $"<button[^>]*aria-label=\"{Regex.Escape(label)}\"[^>]*>").Value;

    private static async Task RenderAsync(TableView view, bool canEdit, int seat, Func<Func<string>, Harness, HtmlRenderer, Task> check)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        Harness? harness = null;
        var root = await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<Harness>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["View"] = view, ["Menu"] = Menu, ["CanEdit"] = canEdit, ["Seat"] = seat, ["Capture"] = (Action<Harness>)(value => harness = value) })));
        await renderer.Dispatcher.InvokeAsync(() => check(() => WebUtility.HtmlDecode(root.ToHtmlString()), harness!, renderer));
    }

    public sealed class Harness : ServiceWorkspace
    {
        [Parameter] public Action<Harness>? Capture { get; set; }
        protected override void OnInitialized() => Capture?.Invoke(this);
        public void SearchFor(string term) { typeof(ServiceWorkspace).GetMethod("Search", BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(this, [new ChangeEventArgs { Value = term }]); StateHasChanged(); }
        public void Confirm(Guid line) { ConfirmLine = line; StateHasChanged(); }
        public void ReplaceView(TableView view) { View = view; OnParametersSet(); StateHasChanged(); }
    }
}
