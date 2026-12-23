using System.Net;
using System.Reflection;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Dashboard;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Dashboard.Services;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Dashboard;

/// <summary>
/// La vista Restaurante sin base de datos: los indicadores, la forma y el
/// acomodo de las mesas, quién ve la vista y cómo se pintan el salón y la mesa.
/// </summary>
public sealed class RestaurantViewTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);
    private static readonly Guid Place = Guid.NewGuid();
    private static readonly TimeOnly Lunch = new(14, 30);
    private static readonly TimeOnly Dinner = new(20, 30);

    /// <summary>
    /// Ocupación, confirmadas, no-shows y hospedados salen de las mesas del
    /// día; un no-show cuenta en su indicador pero no ocupa lugar.
    /// </summary>
    [Fact]
    public void Restaurant_kpis_come_from_the_day_tables()
    {
        var floor = Floor(
            Table(Lunch, 4, TableStatus.Seated, unit: "Cabaña 3"),
            Table(Lunch, 2, TableStatus.Confirmed),
            Table(Dinner, 2, TableStatus.Pending),
            Table(Dinner, 2, TableStatus.NoShow));

        var kpis = FloorRules.Kpis(floor).ToDictionary(k => k.Key);

        Assert.Equal(10m, kpis["restaurant_occupancy"].Actual);
        Assert.Equal(66.7m, kpis["tables_confirmed"].Actual);
        Assert.Equal(25m, kpis["no_shows"].Actual);
        Assert.Equal(50m, kpis["in_house_covers"].Actual);
        Assert.Equal(GoalStatus.OffTarget, kpis["no_shows"].Status);
        Assert.Equal(GoalStatus.Achieved, kpis["in_house_covers"].Status);
    }

    /// <summary>Un día sin mesas no divide entre cero: todo queda en cero y sin tope rebasado.</summary>
    [Fact]
    public void A_day_without_tables_keeps_the_kpis_at_zero()
    {
        var kpis = FloorRules.Kpis(Floor());
        Assert.All(kpis, k => Assert.Equal(0m, k.Actual));
        Assert.Equal(GoalStatus.Achieved, kpis.Single(k => k.Key == "no_shows").Status);
    }

    /// <summary>Dos van en mesa redonda, cuatro en cuadrada y desde cinco en mesa larga, con una silla por persona.</summary>
    [Fact]
    public void The_table_shape_follows_the_party()
    {
        Assert.Equal(20, FloorRules.Shape(2).R);
        Assert.Equal(44, FloorRules.Shape(4).W);
        Assert.Equal(4, FloorRules.Shape(4).Chairs.Count);
        Assert.Equal(8, FloorRules.Shape(8).Chairs.Count);
        Assert.True(FloorRules.Shape(14).W > FloorRules.Shape(6).W);
    }

    /// <summary>
    /// Las mesas largas van primero y, cuando ya no caben a lo ancho, saltan
    /// de fila: ninguna se sale del salón.
    /// </summary>
    [Fact]
    public void Tables_wrap_into_rows_inside_the_floor()
    {
        var tables = Enumerable.Range(0, 9).Select(i => Table(Lunch, i == 4 ? 8 : 2, TableStatus.Confirmed, guest: $"Mesa {i}")).ToList();

        var (placed, height) = FloorRules.Layout(tables);

        Assert.Equal(8, placed[0].Table.Party);
        Assert.All(placed, p =>
        {
            Assert.InRange(p.X + p.Shape.X - 40, 0, FloorRules.Width);
            Assert.InRange(p.X + p.Shape.X + p.Shape.W + 40, 0, FloorRules.Width);
        });
        Assert.True(placed.Select(p => p.Y).Distinct().Count() > 1);
        Assert.True(height > placed.Max(p => p.Y) + 40);
    }

    /// <summary>
    /// Solo Restaurante abre Restaurante; con Reservas también sale en el
    /// selector, y la dirección puede pedirla.
    /// </summary>
    [Fact]
    public void The_restaurant_view_comes_from_its_permission()
    {
        Assert.Equal([DashboardView.Restaurant], DashboardViews.Available(reports: false, bookings: false, restaurant: true));
        Assert.Equal([DashboardView.Reservations, DashboardView.Restaurant], DashboardViews.Available(reports: false, bookings: true, restaurant: true));
        Assert.Equal(
            [DashboardView.Management, DashboardView.Reservations, DashboardView.Restaurant],
            DashboardViews.Available(reports: true, bookings: true, restaurant: true));
        Assert.Equal(DashboardView.Restaurant, DashboardViews.Pick(DashboardViews.Available(true, false, true), "restaurante"));
    }

    /// <summary>
    /// El salón abre en el turno que está por servirse, enseña sus mesas con
    /// enlace a cada una y la lista del servicio.
    /// </summary>
    [Fact]
    public async Task The_floor_opens_on_the_coming_turn_with_its_tables()
    {
        var early = Table(Lunch, 2, TableStatus.Seated, guest: "Lucía Méndez");
        var late = Table(Dinner, 4, TableStatus.Confirmed, guest: "Sara Molina", unit: "Cabaña 6", diet: "Alergia a frutos secos");

        var html = await RenderAsync<DashboardFloor>(new() { ["Floor"] = Floor(early, late), ["Now"] = new TimeOnly(19, 0) });

        Assert.Contains("turno de las 20:30", html);
        Assert.Contains("Sara Molina", html);
        Assert.DoesNotContain("Lucía Méndez", html);
        Assert.Contains($"/inicio/mesa/{late.Id}", html);
        Assert.Contains("Hospedado · Cabaña 6", html);
        Assert.Contains("Alergia a frutos secos", html);
        Assert.Contains("4 de 40 cubiertos", html);
    }

    /// <summary>Sin restaurantes, el salón pide darlo de alta en vez de quedar en blanco.</summary>
    [Fact]
    public async Task Without_restaurants_the_floor_asks_for_one()
    {
        var html = await RenderAsync<DashboardFloor>(new() { ["Floor"] = new RestaurantFloor(Today, [], [], []) });
        Assert.Contains("Aún no hay restaurantes", html);
        Assert.Contains("/restaurant/menus", html);
    }

    /// <summary>Cubiertos y atención cuentan lo mismo que el salón: por confirmar, alergias y el turno más lleno.</summary>
    [Fact]
    public async Task Covers_and_attention_summarize_the_day()
    {
        var floor = Floor(
            Table(Lunch, 30, TableStatus.Seated),
            Table(Dinner, 2, TableStatus.Pending, diet: "Sin gluten"),
            Table(Dinner, 2, TableStatus.NoShow));

        var covers = await RenderAsync<DashboardCovers>(new() { ["Floor"] = floor });
        var attention = await RenderAsync<DashboardFloorAttention>(new() { ["Floor"] = floor, ["Now"] = new TimeOnly(15, 0) });

        Assert.Contains("32 de 80 lugares", covers);
        Assert.Contains("Mesas por confirmar", attention);
        Assert.Contains("Desde las 20:30", attention);
        Assert.Contains("Mesas con alergia o dieta", attention);
        Assert.Contains("Turno más lleno: 14:30", attention);
        Assert.Contains("Quedan 10 lugares", attention);
    }

    /// <summary>
    /// El detalle de la mesa sienta a quien reservó y a su gente, numera a los
    /// que no tienen nombre y deja a la vista la alergia.
    /// </summary>
    [Fact]
    public async Task The_table_detail_seats_people_and_shows_the_diet()
    {
        var table = Table(Dinner, 4, TableStatus.Seated, guest: "Grupo Ríos", unit: "Cabaña 7", diet: "Sin gluten");
        var detail = new DashboardTableToday(table, "La Palapa", "AUR-1234",
            [new("Grupo Ríos", StayPersonRole.Holder), new("Carla Ríos", StayPersonRole.Companion), new("Comensal 3", StayPersonRole.Unnamed), new("Comensal 4", StayPersonRole.Unnamed)],
            [table, Table(Dinner, 2, TableStatus.Confirmed, guest: "Diego Paz")]);

        var html = await RenderAsync<DashboardTableDetail>(new() { ["Table"] = detail });

        Assert.Contains("Carla Ríos", html);
        Assert.Contains("2 comensales sin nombre", html);
        Assert.Contains("Sin gluten", html);
        Assert.Contains("Hospedado · Cabaña 7", html);
        Assert.Contains("/hospitality/bookings?buscar=AUR-1234", html);
        Assert.Contains("Diego Paz", html);
        Assert.Contains("Todavía no pide", html);
    }

    /// <summary>
    /// Con comanda, el detalle enseña lo que pidió cada silla, cuánto va y
    /// avisa del platillo que choca con una alergia.
    /// </summary>
    [Fact]
    public async Task The_table_detail_shows_the_order_by_seat()
    {
        var table = Table(Dinner, 2, TableStatus.Seated, guest: "Diego Paz");
        var detail = new DashboardTableToday(table, "La Palapa", null,
            [new("Diego Paz", StayPersonRole.Holder), new("Comensal 2", StayPersonRole.Unnamed)], [table]);
        var now = DateTime.UtcNow;
        var order = new TableView(table.Id, Place, "La Palapa", Dinner, null, "Diego Paz", 2, TableStatus.Seated, null,
            new Dictionary<int, IReadOnlyList<DietFlag>> { [2] = [DietFlag.Shellfish] },
            [
                new(Guid.NewGuid(), 1, null, "Arrachera", 410m, 1, TableLineState.Served, null, null, [], now, now, now),
                new(Guid.NewGuid(), 2, null, "Tacos de camarón", 260m, 1, TableLineState.InKitchen, null, null, [DietFlag.Shellfish], now, now, null)
            ],
            []);

        var html = await RenderAsync<DashboardTableDetail>(new() { ["Table"] = detail, ["Order"] = order });

        Assert.Contains("Arrachera", html);
        Assert.Contains("Servido", html);
        Assert.Contains("Tacos de camarón", html);
        Assert.Contains("En cocina", html);
        Assert.Contains("Consumo $670", html);
        Assert.Contains("choca con una alergia", html);
        Assert.Contains($"/restaurant/checks/{table.Id}", html);
        Assert.DoesNotContain("Todavía no pide", html);
    }

    [Theory]
    [InlineData(2, "round")]
    [InlineData(4, "square")]
    [InlineData(12, "long")]
    public async Task The_detail_uses_the_table_family_and_keeps_the_real_guest_count(int party, string shape)
    {
        var table = Table(Lunch, party, TableStatus.Pending, guest: "Camila Gallardo");
        var detail = new DashboardTableToday(table, "Brasa & Mar", null, [new("Camila Gallardo", StayPersonRole.Holder)], [table]);
        var html = await RenderAsync<DashboardTableDetail>(new() { ["Table"] = detail });
        Assert.Contains($"/assets/images/restaurant/table-{shape}.webp", html);
        Assert.Contains($"{party} personas", html);
        Assert.Contains("La mesa aún no llega.", html);
        Assert.Contains($"/restaurant/service?mesa={table.Id}", html);
        Assert.DoesNotContain("<svg", html.Replace("<svg class=\"empty-state__scene\"", ""));
        Assert.DoesNotContain("Ver la cuenta", html);
    }

    [Fact]
    public async Task The_detail_never_shows_an_order_from_another_reservation()
    {
        var table = Table(Lunch, 2, TableStatus.Pending);
        var detail = new DashboardTableToday(table, "Brasa & Mar", null, [], [table]);
        var now = DateTime.UtcNow;
        var order = new TableView(Guid.NewGuid(), Place, "Brasa & Mar", Lunch, null, "Otra mesa", 2, TableStatus.Seated, null,
            new Dictionary<int, IReadOnlyList<DietFlag>>(), [new(Guid.NewGuid(), 1, null, "Pedido ajeno", 410m, 1, TableLineState.Pending, null, null, [], now, null, null)], []);
        var html = await RenderAsync<DashboardTableDetail>(new() { ["Table"] = detail, ["Order"] = order });
        Assert.DoesNotContain("Pedido ajeno", html);
        Assert.DoesNotContain("Consumo", html);
        Assert.Contains("Todavía no pide", html);
    }

    [Fact]
    public async Task Cancelled_lines_do_not_show_in_the_order_or_raise_allergy_warnings()
    {
        var table = Table(Lunch, 2, TableStatus.Seated);
        var detail = new DashboardTableToday(table, "Brasa & Mar", null, [], [table]);
        var now = DateTime.UtcNow;
        var order = new TableView(table.Id, Place, "Brasa & Mar", Lunch, null, table.Guest, 2, TableStatus.Seated, null,
            new Dictionary<int, IReadOnlyList<DietFlag>>(), [new(Guid.NewGuid(), 1, null, "Agua", 60m, 2, TableLineState.Served, "Sin hielo", null, [], now, now, now), new(Guid.NewGuid(), 2, null, "Pulpo cancelado", 620m, 1, TableLineState.Cancelled, null, null, [DietFlag.Shellfish], now, null, null)], []);
        var html = await RenderAsync<DashboardTableDetail>(new() { ["Table"] = detail, ["Order"] = order });
        Assert.Contains("2 × Agua", html);
        Assert.Contains("Sin hielo", html);
        Assert.Contains("Consumo $120", html);
        Assert.DoesNotContain("Pulpo cancelado", html);
        Assert.DoesNotContain("choca con una alergia", html);
        Assert.Contains("La mesa ya está sentada.", html);
    }

    /// <summary>La paginación mantiene la selección visible y se reinicia al buscar, cambiar tamaño o reducir los datos.</summary>
    [Fact]
    public async Task The_directory_pages_large_turns_and_keeps_the_detail_inside_the_results()
    {
        var tables = Enumerable.Range(1, 19).Select(i => Table(Lunch, 2, TableStatus.Confirmed, guest: $"Comensal {i:00}")).ToArray();
        await WithFloorAsync(Floor(tables), async (component, html) =>
        {
            Assert.Contains("1–8 de 19", html());
            Assert.DoesNotContain("Comensal 09", html());
            await component.ActAsync("GoTo", 3);
            Assert.Contains("17–19 de 19", html());
            Assert.DoesNotContain("Comensal 01", html());
            await component.ActAsync("Search", "Comensal 02");
            Assert.Contains("1–1 de 1", html());
            Assert.Contains($"/inicio/mesa/{tables[1].Id}", html());
            Assert.DoesNotContain($"/inicio/mesa/{tables[16].Id}", html());
            await component.ActAsync("ClearFilters");
            await component.ActAsync("ResizePage", new ChangeEventArgs { Value = "16" });
            Assert.Contains("1–16 de 19", html());
            await component.ActAsync("GoTo", 2);
            await component.ReplaceAsync(Floor(tables[..2]));
            Assert.Contains("1–2 de 2", html());
            Assert.DoesNotContain("Comensal 17", html());
        });
    }

    /// <summary>Nombre, unidad y notas se buscan sin acentos; un vacío nunca conserva una mesa anterior.</summary>
    [Fact]
    public async Task Searching_and_status_filters_preserve_diet_notes_without_a_stale_selection()
    {
        var guest = Table(Lunch, 4, TableStatus.Seated, guest: "Lucía Méndez", unit: "Cabaña Azul", diet: "Alergia a mariscos");
        var waiting = Table(Lunch, 2, TableStatus.Pending, guest: "Camila Gallardo");
        var absent = Table(Lunch, 2, TableStatus.NoShow, guest: "Diego Paz");
        await WithFloorAsync(Floor(guest, waiting, absent), async (component, html) =>
        {
            Assert.Contains("6 de 40 cubiertos", html());
            await component.ActAsync("Search", "lucia");
            Assert.Contains("1–1 de 1", html());
            Assert.Contains("Lucía Méndez", html());
            await component.ActAsync("Filter", TableStatus.Pending);
            Assert.Contains("No encontramos reservas", html());
            Assert.DoesNotContain($"/inicio/mesa/{guest.Id}", html());
            await component.ActAsync("ClearFilters");
            await component.ActAsync("Search", "azul");
            Assert.Contains("1–1 de 1", html());
            await component.ActAsync("Search", "MARISCOS");
            Assert.Contains("Alergia a mariscos", html());
            Assert.Contains("Comparte esta nota con cocina", html());
            await component.ActAsync("ClearFilters");
            await component.ActAsync("Filter", TableStatus.NoShow);
            Assert.Contains("Diego Paz", html());
            Assert.DoesNotContain("Lucía Méndez", html());
            Assert.Contains("6 de 40 cubiertos", html());
        });
    }

    /// <summary>Turno y restaurante reinician los filtros sin mezclar comensales de otro salón.</summary>
    [Fact]
    public async Task Switching_restaurants_and_turns_clears_filters_and_handles_an_empty_venue()
    {
        var early = Table(Lunch, 2, TableStatus.Pending, guest: "Lucía Méndez");
        var late = Table(Dinner, 4, TableStatus.Confirmed, guest: "Sara Molina");
        var empty = Guid.NewGuid();
        var floor = Floor(early, late);
        floor = floor with { Restaurants = [.. floor.Restaurants, new(empty, "Restaurante vacío", 30, [])] };
        await WithFloorAsync(floor, async (component, html) =>
        {
            await component.ActAsync("PickTurn", Dinner);
            await component.ActAsync("Search", "Sara");
            await component.ActAsync("Filter", TableStatus.Confirmed);
            Assert.Contains("Sara Molina", html());
            await component.ActAsync("PickTurn", Lunch);
            Assert.Contains("Lucía Méndez", html());
            Assert.DoesNotContain("Sara Molina", html());
            await component.ActAsync("PickRestaurant", empty);
            Assert.Contains("Hoy no hay mesas reservadas en Restaurante vacío", html());
            Assert.DoesNotContain("Lucía Méndez", html());
            Assert.Contains($"/restaurant/service?restaurante={empty}", html());
            await component.ReplaceAsync(new(Today, [], [], []));
            Assert.Contains("Aún no hay restaurantes", html());
            Assert.DoesNotContain($"restaurante={empty}", html());
        });
    }

    private sealed class InteractiveFloor : DashboardFloor
    {
        public static InteractiveFloor Current { get; private set; } = null!;
        protected override void OnInitialized() => Current = this;
        public Task ActAsync(string method, params object?[] arguments) => InvokeAsync(() =>
        {
            typeof(DashboardFloor).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, arguments);
            StateHasChanged();
        });
        public Task ReplaceAsync(RestaurantFloor floor) => InvokeAsync(() =>
        {
            Floor = floor;
            base.OnParametersSet();
            StateHasChanged();
        });
    }

    private static async Task WithFloorAsync(RestaurantFloor floor, Func<InteractiveFloor, Func<string>, Task> check)
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<InteractiveFloor>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Floor"] = floor }));
            await check(InteractiveFloor.Current, () => WebUtility.HtmlDecode(root.ToHtmlString()));
        });
    }

    private static RestaurantFloor Floor(params FloorTable[] tables) =>
        new(Today,
            [new FloorRestaurant(Place, "La Palapa", 40, tables.Select(t => t.Time).Distinct().Order().ToList())],
            tables,
            []);

    private static FloorTable Table(TimeOnly time, int party, TableStatus status, string guest = "Mesa de prueba", string? unit = null, string? diet = null) =>
        new(Guid.NewGuid(), Place, time, guest, party, status, unit is null ? null : Guid.NewGuid(), unit, diet);

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromResult(default(TValue)!);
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
}
