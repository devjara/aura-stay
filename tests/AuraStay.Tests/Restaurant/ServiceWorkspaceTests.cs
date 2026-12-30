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
    private static TableLineView Line(int seat, string name, TableLineState state, params DietFlag[] clashes) =>
        new(Guid.NewGuid(), seat, null, name, 100m, 1, state, null, null, clashes, Created, state == TableLineState.InKitchen ? Created : null, null);
    private static TableView Table(TableStatus status = TableStatus.Seated) => new(Reservation, Guid.NewGuid(), "Brasa & Mar", new(13, 0), null, "Camila Gallardo", 2, status, null, new Dictionary<int, IReadOnlyList<DietFlag>> { [2] = [DietFlag.Shellfish] }, [Line(1, "Rib eye", TableLineState.Pending), Line(2, "Pulpo", TableLineState.InKitchen, DietFlag.Shellfish), Line(2, "Cancelado de prueba", TableLineState.Cancelled)], []);
    private static readonly DishOption[] Menu = [new(Guid.NewGuid(), "Pulpo", 620m, true, [DietTag.Shellfish], []), new(Guid.NewGuid(), "Pesca agotada", 1150m, false, [DietTag.GlutenFree], []), new(Guid.NewGuid(), "Ensalada de maíz", 190m, true, [DietTag.Vegetarian], [])];

    /// <summary>
    /// Quien solo puede ver lee la comanda entera, pero no encuentra botones
    /// para pedir, mandar, servir ni tocar alergias.
    /// </summary>
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Reading_permissions_gate_ordering_and_allergy_controls(bool canEdit)
    {
        await RenderAsync(Table(), canEdit, 2, async (html, _, _) =>
        {
            Assert.Contains("Camila Gallardo", html());
            Assert.Contains("Choca con: Mariscos de Silla 2.", html());
            Assert.Contains($"/restaurant/checks/{Reservation}", html());
            Assert.Equal(canEdit, html().Contains("Mandar a cocina"));
            Assert.Equal(canEdit, html().Contains("Alergias de la mesa</button>"));
            Assert.Equal(canEdit, html().Contains("Agregar Ensalada de maíz a Silla 2"));
            Assert.Equal(canEdit, html().Contains(">Servido<span"));
            Assert.Contains("Pidiendo: Silla 2", html());
            Assert.DoesNotContain("Cancelado de prueba", html());
            await Task.CompletedTask;
        });
    }

    /// <summary>
    /// Pagada, la mesa ya es de quien sigue: se lee la comanda, pero no queda
    /// ningún botón para pedir ni cambiar alergias.
    /// </summary>
    [Fact]
    public async Task A_released_table_cannot_order_anything_else()
    {
        var check = Guid.NewGuid();
        var paid = Table() with
        {
            Lines = [Line(1, "Rib eye", TableLineState.Served) with { CheckId = check }],
            Checks = [new(check, "CHK-0001", "Silla 1", [1], 100m, 0m, 0m, TableCheckBilling.Cash, null, Created)]
        };

        foreach (var view in new[] { paid, paid with { Status = TableStatus.Released } })
        {
            Assert.True(view.IsReleased);
            await RenderAsync(view, true, 1, async (html, _, _) =>
            {
                Assert.Contains("la mesa ya está libre", html());
                Assert.Contains("Rib eye", html());
                Assert.DoesNotContain("Agregar ", html());
                Assert.DoesNotContain("Alergias de la mesa", html());
                Assert.DoesNotContain("+ Alergia", html());
                await Task.CompletedTask;
            });
        }
    }

    /// <summary>
    /// Una mesa que no ha llegado deja leer la carta, pero no se puede pedir
    /// hasta sentarla.
    /// </summary>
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
            Assert.DoesNotContain("Sillas de la mesa", html());
            if (canEdit) Assert.Contains("disabled", Button(html(), "Agregar Pulpo a Silla 1"));
            Assert.Contains("Sienta la mesa para pedir.", html());
            await Task.CompletedTask;
        });
    }

    /// <summary>
    /// La comanda se agrupa como se trabaja: por mandar, en cocina y servido.
    /// Lo que está en cocina dice cuánto lleva esperando.
    /// </summary>
    [Fact]
    public async Task Lines_are_grouped_by_state_and_kitchen_lines_show_their_wait()
    {
        await RenderAsync(Table(), true, 1, async (html, _, _) =>
        {
            var pending = html().IndexOf("aria-label=\"Por mandar a cocina\"", StringComparison.Ordinal);
            var kitchen = html().IndexOf("aria-label=\"En cocina\"", StringComparison.Ordinal);
            var served = html().IndexOf("aria-label=\"Servido\"", StringComparison.Ordinal);
            Assert.True(pending >= 0 && pending < kitchen && kitchen < served);
            Assert.InRange(html().IndexOf("Rib eye", StringComparison.Ordinal), pending, kitchen);
            Assert.InRange(html().IndexOf("Pulpo</strong>", StringComparison.Ordinal), kitchen, served);
            Assert.Contains("Mandado hace 9 min", html());
            Assert.Contains("Todavía no se ha servido nada.", html());
            Assert.Contains("Total de la mesa · 2 platillos", html());
            await Task.CompletedTask;
        }, Created.AddMinutes(9));
    }

    /// <summary>
    /// Al elegir una silla solo se ven sus platillos, pero el choque de otra
    /// silla sigue a la vista y «servir todo» no lo sirve.
    /// </summary>
    [Fact]
    public async Task A_seat_tab_shows_its_lines_and_keeps_other_clashes_visible()
    {
        await RenderAsync(Table(), true, 1, async (html, harness, renderer) =>
        {
            await renderer.Dispatcher.InvokeAsync(() => harness.PickSeatTab(1));
            Assert.Matches("class=\"service-seat-tag\"[^>]*>S1<", html());
            Assert.DoesNotMatch("class=\"service-seat-tag\"[^>]*>S2<", html());
            Assert.Contains("Revisa también las otras sillas", html());
            Assert.Contains("Silla 2: Pulpo", html());
            Assert.Matches("\\+ Alergia<span class=\"visually-hidden\"[^>]*> a Silla 1</span>", html());
            Assert.DoesNotContain("Servir lo de cocina", html());
            Assert.DoesNotContain("Ya confirmé, servir", html());
        });
    }

    /// <summary>Tocar otra vez la silla elegida vuelve a la mesa entera, y en unas mesas juntas se puede ver una sola.</summary>
    [Fact]
    public async Task A_chair_toggles_and_a_joined_table_filters_its_lines()
    {
        var joined = Table() with { PartySize = 8, TableSizes = "4,4", Lines = [Line(1, "Rib eye", TableLineState.Pending), Line(6, "Pulpo", TableLineState.Pending)] };

        await RenderAsync(joined, true, 1, async (html, harness, renderer) =>
        {
            Assert.Contains("2 mesas juntas", html());
            Assert.Contains("Mandar a cocina (2)", html());
            await renderer.Dispatcher.InvokeAsync(() => harness.PickSeatTab(1));
            Assert.DoesNotContain("Pulpo</strong>", Lines(html()));
            await renderer.Dispatcher.InvokeAsync(() => harness.PickSeatTab(1));
            Assert.Contains("Pulpo</strong>", Lines(html()));
            await renderer.Dispatcher.InvokeAsync(() => harness.PickTablePart(1));
            Assert.Contains("Pulpo</strong>", Lines(html()));
            Assert.DoesNotContain("Rib eye</strong>", Lines(html()));
            Assert.Contains("Mandar toda la mesa (2)", html());
        });

        static string Lines(string html) => html.Split("class=\"service-groups\"")[1].Split("<footer")[0];
    }

    /// <summary>
    /// El segundo toque para servir un platillo que choca solo cambia el botón
    /// de ese platillo.
    /// </summary>
    [Fact]
    public async Task Confirmation_replaces_the_serve_action_only_for_the_requested_line()
    {
        var table = Table();
        await RenderAsync(table, true, 2, async (html, harness, renderer) =>
        {
            await renderer.Dispatcher.InvokeAsync(() => harness.Confirm(table.Lines[1].Id));
            Assert.Contains("Ya confirmé, servir", html());
            Assert.DoesNotContain(">Servido<span", html());
            Assert.Contains("Confirma con el comensal antes de servir.", html());
        });
    }

    /// <summary>
    /// La carta oculta de entrada lo que choca con la silla que pide y dice
    /// cuántos platillos escondió; al apagar la casilla vuelven con su aviso.
    /// </summary>
    [Fact]
    public async Task Clashing_dishes_are_hidden_until_the_waiter_asks_to_see_them()
    {
        await RenderAsync(Table(), true, 2, async (html, harness, renderer) =>
        {
            Assert.DoesNotContain("Agregar Pulpo a Silla 2", html());
            Assert.Contains("1 oculto por alergia", html());
            Assert.Contains("Ocultar lo que choca con sus alergias", html());
            await renderer.Dispatcher.InvokeAsync(() => harness.ShowClashes());
            Assert.Contains("Agregar Pulpo a Silla 2", html());
            Assert.Contains("Choca con su alergia (Mariscos)", html());
            Assert.DoesNotContain("oculto por alergia", html());
        });
    }

    /// <summary>Los filtros de dieta de la carta se suman a la búsqueda.</summary>
    [Fact]
    public async Task Diet_filters_narrow_the_menu()
    {
        await RenderAsync(Table(), true, 1, async (html, harness, renderer) =>
        {
            Assert.Contains("Agregar Pulpo a Silla 1", html());
            await renderer.Dispatcher.InvokeAsync(() => harness.FilterDiet("no-shellfish"));
            Assert.DoesNotContain("Agregar Pulpo", html());
            await renderer.Dispatcher.InvokeAsync(() => harness.FilterDiet("vegetarian"));
            Assert.Contains("Agregar Ensalada de maíz a Silla 1", html());
            Assert.DoesNotContain("Pesca agotada", html());
        });
    }

    /// <summary>
    /// La búsqueda ignora acentos, y cambiar de mesa limpia la búsqueda, los
    /// filtros y la pestaña de silla.
    /// </summary>
    [Fact]
    public async Task Search_ignores_accents_and_resets_when_the_reservation_changes()
    {
        await RenderAsync(Table(), true, 1, async (html, harness, renderer) =>
        {
            Assert.Contains("disabled", Button(html(), "Agregar Pesca agotada a Silla 1"));
            await renderer.Dispatcher.InvokeAsync(() => harness.SearchFor("MAIZ"));
            Assert.Contains("Ensalada de maíz", html());
            Assert.DoesNotContain("Agregar Pulpo", html());
            await renderer.Dispatcher.InvokeAsync(() => harness.SearchFor("sin coincidencia"));
            Assert.Contains("Ningún platillo coincide", html());
            await renderer.Dispatcher.InvokeAsync(() => harness.PickSeatTab(1));
            Assert.Contains("Ver toda la mesa", html());
            await renderer.Dispatcher.InvokeAsync(() => harness.ReplaceView(Table() with { ReservationId = Guid.NewGuid(), PartySize = 1, Flags = new Dictionary<int, IReadOnlyList<DietFlag>>() }));
            Assert.Contains("Agregar Pulpo a Silla 1", html());
            Assert.DoesNotContain("Ningún platillo coincide", html());
            Assert.DoesNotContain("Ver toda la mesa", html());
        });
    }

    /// <summary>
    /// Cocina marca «Listo» y no ve «Servido» hasta entonces; lo listo dice desde cuándo y se sirve aparte de lo que falta.
    /// </summary>
    [Fact]
    public async Task The_kitchen_marks_dishes_ready_before_they_are_served()
    {
        var waiting = Line(1, "Rib eye", TableLineState.InKitchen);
        var ready = Line(2, "Sopa", TableLineState.InKitchen) with { ReadyAtUtc = Created.AddMinutes(7) };

        await RenderAsync(Table() with { Lines = [waiting, ready] }, true, 1, async (html, _, _) =>
        {
            Assert.Single(Regex.Matches(html(), ">Listo<span"));
            Assert.Single(Regex.Matches(html(), ">Servido<span"));
            Assert.Contains("Listo hace 2 min", html());
            Assert.Contains("Servir lo listo (1)", html());
            Assert.True(html().IndexOf("Sopa</strong>", StringComparison.Ordinal) < html().IndexOf("Rib eye</strong>", StringComparison.Ordinal));
            await Task.CompletedTask;
        }, Created.AddMinutes(9), canCook: true);

        await RenderAsync(Table() with { Lines = [waiting, ready] }, true, 1, async (html, _, _) =>
        {
            Assert.DoesNotContain(">Listo<span", html());
            Assert.Equal(2, Regex.Matches(html(), ">Servido<span").Count);
            await Task.CompletedTask;
        });
    }

    private static string Button(string html, string label) => Regex.Match(html, $"<button[^>]*aria-label=\"{Regex.Escape(label)}\"[^>]*>").Value;

    private static async Task RenderAsync(TableView view, bool canEdit, int seat, Func<Func<string>, Harness, HtmlRenderer, Task> check, DateTime? utcNow = null, bool canCook = false)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        Harness? harness = null;
        var root = await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<Harness>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["View"] = view, ["Menu"] = Menu, ["CanEdit"] = canEdit, ["CanCook"] = canCook, ["Seat"] = seat, ["UtcNow"] = utcNow ?? Created, ["Capture"] = (Action<Harness>)(value => harness = value) })));
        await renderer.Dispatcher.InvokeAsync(() => check(() => WebUtility.HtmlDecode(root.ToHtmlString()), harness!, renderer));
    }

    public sealed class Harness : ServiceWorkspace
    {
        private static readonly BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Instance;
        [Parameter] public Action<Harness>? Capture { get; set; }
        protected override void OnInitialized() => Capture?.Invoke(this);
        public void SearchFor(string term) { typeof(ServiceWorkspace).GetMethod("Search", Private)!.Invoke(this, [new ChangeEventArgs { Value = term }]); StateHasChanged(); }
        public void ShowClashes() { typeof(ServiceWorkspace).GetMethod("ToggleHide", Private)!.Invoke(this, [new ChangeEventArgs { Value = false }]); StateHasChanged(); }
        public void FilterDiet(string key) { typeof(ServiceWorkspace).GetField("_diet", Private)!.SetValue(this, key); StateHasChanged(); }
        public void PickSeatTab(int seat) { typeof(ServiceWorkspace).GetMethod("PickTab", Private)!.Invoke(this, [seat]); StateHasChanged(); }
        public void PickTablePart(int table) { typeof(ServiceWorkspace).GetMethod("PickPart", Private)!.Invoke(this, [table]); StateHasChanged(); }
        public void Confirm(Guid line) { ConfirmLine = line; StateHasChanged(); }
        public void ReplaceView(TableView view) { View = view; OnParametersSet(); StateHasChanged(); }
    }
}
