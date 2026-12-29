using System.Net;
using System.Reflection;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Dashboard;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Dashboard.Services;
using AuraStay.Web.Features.Hospitality.Cleaning.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Dashboard;

/// <summary>
/// La vista Reservas sin base de datos: la forma de cada puerta, lo que dice
/// cada día, quién ve qué vista y cómo se pintan las puertas y el detalle.
/// </summary>
public sealed class ReceptionViewTests
{
    private static readonly DateOnly Today = new(2026, 12, 10);

    /// <summary>Una sola categoría no presume de suite: todas sus puertas son estándar.</summary>
    [Fact]
    public void A_single_category_gets_standard_doors()
    {
        var only = Guid.NewGuid();
        var styles = DoorRules.Styles([new(only, 1800m, 0)]);
        Assert.Equal(DoorStyle.Standard, styles[only]);
    }

    /// <summary>La más barata es estándar, la más cara suite y las de en medio premium.</summary>
    [Fact]
    public void Categories_take_their_door_from_their_price_order()
    {
        Guid cheap = Guid.NewGuid(), mid = Guid.NewGuid(), upper = Guid.NewGuid(), top = Guid.NewGuid();
        var styles = DoorRules.Styles([new(top, 6000m, 0), new(cheap, 1500m, 3), new(upper, 3200m, 1), new(mid, 2400m, 2)]);

        Assert.Equal(DoorStyle.Standard, styles[cheap]);
        Assert.Equal(DoorStyle.Premium, styles[mid]);
        Assert.Equal(DoorStyle.Premium, styles[upper]);
        Assert.Equal(DoorStyle.Suite, styles[top]);
    }

    /// <summary>Con dos categorías no hay suite: la cara es premium.</summary>
    [Fact]
    public void Two_categories_make_standard_and_premium()
    {
        Guid cheap = Guid.NewGuid(), dear = Guid.NewGuid();
        var styles = DoorRules.Styles([new(dear, 3000m, 0), new(cheap, 1500m, 1)]);
        Assert.Equal((DoorStyle.Standard, DoorStyle.Premium), (styles[cheap], styles[dear]));
    }

    /// <summary>
    /// La puerta elegida a mano manda sobre el precio; las que no la tienen siguen la regla de siempre.
    /// </summary>
    [Fact]
    public void A_door_chosen_by_hand_overrides_the_price_rule()
    {
        Guid cheap = Guid.NewGuid(), mid = Guid.NewGuid(), top = Guid.NewGuid();
        var styles = DoorRules.Styles([new(cheap, 1500m, 0, DoorStyle.Suite), new(mid, 2400m, 1), new(top, 6000m, 2)]);
        Assert.Equal((DoorStyle.Suite, DoorStyle.Premium, DoorStyle.Suite), (styles[cheap], styles[mid], styles[top]));
    }

    /// <summary>
    /// El mismo día que uno sale y otro llega la puerta dice las dos cosas, y
    /// enseña a quien llega.
    /// </summary>
    [Fact]
    public void A_departure_and_an_arrival_on_the_same_day_is_a_turnover()
    {
        var leaving = Stay(Today.AddDays(-2), Today, BookingStatus.CheckedIn);
        var coming = Stay(Today, Today.AddDays(3), BookingStatus.Confirmed);

        var door = DoorRules.Resolve(Today, Today, false, false, [leaving, coming]);

        Assert.Equal(DoorState.Turnover, door.State);
        Assert.Equal(coming.BookingId, door.Stay!.BookingId);
    }

    /// <summary>Quien ya registró su llegada hoy ocupa la puerta; quien no, todavía llega.</summary>
    [Fact]
    public void A_checked_in_arrival_today_is_occupied()
    {
        Assert.Equal(DoorState.Occupied, DoorRules.Resolve(Today, Today, false, false, [Stay(Today, Today.AddDays(2), BookingStatus.CheckedIn)]).State);
        Assert.Equal(DoorState.Arriving, DoorRules.Resolve(Today, Today, false, false, [Stay(Today, Today.AddDays(2), BookingStatus.Confirmed)]).State);
    }

    /// <summary>Una salida ya registrada libera la puerta: se puede volver a vender.</summary>
    [Fact]
    public void A_registered_departure_frees_the_door()
    {
        var door = DoorRules.Resolve(Today, Today, false, false, [Stay(Today.AddDays(-2), Today, BookingStatus.CheckedOut)]);
        Assert.Equal(DoorState.Free, door.State);
        Assert.Null(door.Stay);
    }

    /// <summary>Mantenimiento y bloqueo mandan sobre cualquier estancia.</summary>
    [Fact]
    public void Maintenance_and_blocks_win_over_stays()
    {
        var stay = Stay(Today.AddDays(-1), Today.AddDays(2), BookingStatus.CheckedIn);
        Assert.Equal(DoorState.Maintenance, DoorRules.Resolve(Today, Today, true, true, [stay]).State);
        Assert.Equal(DoorState.Blocked, DoorRules.Resolve(Today, Today, false, true, [stay]).State);
        Assert.Equal(DoorState.Occupied, DoorRules.Resolve(Today, Today, false, false, [stay]).State);
    }

    /// <summary>
    /// Reportes abre Dirección y puede cambiar a Reservas; Reservas sin Reportes
    /// abre directo en su vista.
    /// </summary>
    [Fact]
    public void The_view_comes_from_the_permissions()
    {
        Assert.Equal([DashboardView.Management, DashboardView.Reservations], DashboardViews.Available(reports: true, bookings: true, restaurant: false));
        Assert.Equal([DashboardView.Reservations], DashboardViews.Available(reports: false, bookings: true, restaurant: false));
        Assert.Equal([DashboardView.Management], DashboardViews.Available(reports: false, bookings: false, restaurant: false));
        Assert.Equal([DashboardView.Cleaning], DashboardViews.Available(reports: false, bookings: false, restaurant: false, cleaning: true));
        Assert.Equal([DashboardView.Management, DashboardView.Reservations, DashboardView.Restaurant, DashboardView.Cleaning], DashboardViews.Available(true, true, true, true));
        Assert.All(DashboardViews.Available(true, true, true, true), v => Assert.Equal(v, DashboardViews.Pick(DashboardViews.Available(true, true, true, true), DashboardViews.Slug(v))));
    }

    /// <summary>Pedir en la dirección una vista sin permiso abre la que sí se puede.</summary>
    [Fact]
    public void Asking_for_a_forbidden_view_opens_the_allowed_one()
    {
        var both = DashboardViews.Available(true, true, false);
        Assert.Equal(DashboardView.Reservations, DashboardViews.Pick(both, "reservas"));
        Assert.Equal(DashboardView.Management, DashboardViews.Pick(both, null));
        Assert.Equal(DashboardView.Management, DashboardViews.Pick(DashboardViews.Available(true, false, false), "reservas"));
        Assert.Equal(DashboardView.Reservations, DashboardViews.Pick(DashboardViews.Available(false, true, false), "direccion"));
    }

    /// <summary>
    /// Cada unidad sale como puerta con su nombre; la elegida por omisión es la
    /// primera con huésped y su ficha enlaza al detalle y a la reserva.
    /// </summary>
    [Fact]
    public async Task The_door_map_draws_every_unit_and_opens_the_first_with_a_guest()
    {
        var free = Unit("Cabaña 1", DoorStyle.Standard, DoorState.Free, null);
        var guest = Stay(Today.AddDays(-1), Today.AddDays(2), BookingStatus.CheckedIn) with { Guest = "Laura Esquivel", PortalActive = true };
        var busy = Unit("Suite Mar", DoorStyle.Suite, DoorState.Occupied, guest);

        var html = await RenderAsync<DashboardDoors>(new() { ["Doors"] = new DashboardDoorMap(Today, [free, busy]) });

        Assert.Contains("Cabaña 1", html);
        Assert.Contains("Suite Mar", html);
        Assert.Contains("Categoría · Suite", html);
        Assert.Contains("Laura Esquivel", html);
        Assert.Contains($"/inicio/unidad/{busy.Id}", html);
        Assert.Contains($"/hospitality/bookings?buscar={guest.Code}", html);
        Assert.Contains("Portal del huésped activo", html);
        Assert.Contains("1 de 2 ocupadas esa noche", html);
    }

    /// <summary>Hoy una cabaña libre solo dice «Lista para reservar» si ya se limpió; de mañana no se sabe y no se dice nada.</summary>
    [Fact]
    public async Task A_free_cabin_is_ready_to_book_only_when_it_is_clean()
    {
        var unit = Unit("Cabaña 1", DoorStyle.Standard, DoorState.Free, null) with { Cleaning = CleaningState.Dirty };
        unit = unit with { Days = [unit.Days[0], new(Today.AddDays(1), DoorState.Free, null)] };
        await WithDoorsAsync(new(Today, [unit]), async (component, html) =>
        {
            Assert.Contains("Por limpiar", html());
            Assert.Contains("Falta limpiarla", html());
            Assert.DoesNotContain("Lista para reservar", html());
            await component.ActAsync("ChangeDay", 1);
            Assert.DoesNotContain("Por limpiar", html());
            Assert.Contains("Lista para reservar", html());
        });
    }

    /// <summary>Sin unidades, el plano pide darlas de alta en vez de quedar en blanco.</summary>
    [Fact]
    public async Task Without_units_the_door_map_asks_for_them()
    {
        var html = await RenderAsync<DashboardDoors>(new() { ["Doors"] = new DashboardDoorMap(Today, []) });
        Assert.Contains("Aún no hay unidades", html);
        Assert.Contains("/hospitality/units", html);
    }

    /// <summary>Una propiedad grande se recorre por páginas y buscar desde la última vuelve al primer resultado.</summary>
    [Fact]
    public async Task Rooms_page_without_losing_the_visible_selection_and_search_resets_the_page()
    {
        var units = Enumerable.Range(1, 19).Select(i => Unit($"Cuarto {i:00}", DoorStyle.Standard, DoorState.Free, null)).ToArray();
        await WithDoorsAsync(new(Today, units), async (component, html) =>
        {
            Assert.Contains("1–8 de 19", html());
            Assert.DoesNotContain("Cuarto 09", html());
            await component.ActAsync("ChangePage", 2);
            Assert.Contains("9–16 de 19", html());
            Assert.Contains("Cuarto 09", html());
            Assert.DoesNotContain("Cuarto 01", html());
            await component.ActAsync("ChangePage", 3);
            Assert.Contains("17–19 de 19", html());
            await component.ActAsync("ChangeSearch", "Cuarto 02");
            Assert.Contains("1–1 de 1", html());
            Assert.Contains("Cuarto 02", html());
            Assert.DoesNotContain("Cuarto 17", html());
            await component.ActAsync("ClearFilters");
            await component.ActAsync("ChangePageSize", new ChangeEventArgs { Value = "16" });
            Assert.Contains("1–16 de 19", html());
            Assert.DoesNotContain("Cuarto 17", html());
        });
    }

    /// <summary>Los filtros combinados no dejan visible la ficha de un cuarto que ya no pertenece al resultado.</summary>
    [Fact]
    public async Task Room_filters_clear_a_hidden_detail_and_find_guests_without_accents()
    {
        var guest = Stay(Today, Today.AddDays(2), BookingStatus.Confirmed) with { Guest = "Julián Salazar", Code = "AUR-TEST-010" };
        var arriving = Unit("Suite del Mar", DoorStyle.Suite, DoorState.Arriving, guest) with { Category = "Suite" };
        var free = Unit("Cabaña Jardín", DoorStyle.Standard, DoorState.Free, null) with { Category = "Jardín" };
        await WithDoorsAsync(new(Today, [arriving, free]), async (component, html) =>
        {
            await component.ActAsync("ChangeSearch", "julian");
            Assert.Contains("Julián Salazar", html());
            Assert.Contains("1–1 de 1", html());
            await component.ActAsync("ChangeSearch", "aur-test-010");
            Assert.Contains("1–1 de 1", html());
            await component.ActAsync("ChangeState", DoorState.Free);
            Assert.Contains("No encontramos cabañas", html());
            Assert.DoesNotContain("Folio: AUR-TEST-010", html());
            await component.ActAsync("ClearFilters");
            await component.ActAsync("ChangeCategory", new ChangeEventArgs { Value = "Jardín" });
            Assert.Contains("Cabaña Jardín", html());
            Assert.DoesNotContain("Julián Salazar", html());
            Assert.Contains("Nueva reserva", html());
        });
    }

    /// <summary>Quien solo ve Reservas revisa los cuartos libres, sin el botón que no podría guardar. La fecha lleva una sola mayúscula.</summary>
    [Fact]
    public async Task View_only_people_browse_free_rooms_without_the_booking_button()
    {
        await WithDoorsAsync(new(Today, [Unit("Cabaña Jardín", DoorStyle.Standard, DoorState.Free, null)]), async (component, html) =>
        {
            await component.ActAsync("ChangeState", DoorState.Free);
            Assert.DoesNotContain("Nueva reserva", html());
            Assert.Contains("Consultar calendario", html());
            Assert.Contains(DashboardText.LongDay(Today), html());
        }, canBook: false);
    }

    /// <summary>La ficha del futuro corresponde al día elegido y no abre por error el detalle de hoy.</summary>
    [Fact]
    public async Task Future_days_use_their_own_stay_and_refresh_clamps_the_page()
    {
        var todayStay = Stay(Today.AddDays(-1), Today.AddDays(1), BookingStatus.CheckedIn) with { Guest = "Huésped de hoy" };
        var futureStay = Stay(Today.AddDays(1), Today.AddDays(3), BookingStatus.Confirmed) with { Guest = "Huésped de mañana" };
        var unit = Unit("Cuarto cambiante", DoorStyle.Standard, DoorState.Occupied, todayStay);
        unit = unit with { Days = [unit.Days[0], new(Today.AddDays(1), DoorState.Arriving, futureStay)] };
        await WithDoorsAsync(new(Today, [unit]), async (component, html) =>
        {
            await component.ActAsync("ChangeDay", 1);
            Assert.Contains("Huésped de mañana", html());
            Assert.DoesNotContain("Huésped de hoy", html());
            Assert.DoesNotContain("/inicio/unidad/", html());
            Assert.Contains($"buscar={futureStay.Code}", html());
            await component.ReplaceAsync(new(Today, []));
            Assert.Contains("Aún no hay unidades", html());
            Assert.DoesNotContain("Huésped de mañana", html());
        });
    }

    private sealed class InteractiveDoors : DashboardDoors
    {
        public static InteractiveDoors Current { get; private set; } = null!;
        protected override void OnInitialized() => Current = this;
        public Task ActAsync(string method, params object?[] arguments) => InvokeAsync(() =>
        {
            typeof(DashboardDoors).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, arguments);
            StateHasChanged();
        });
        public Task ReplaceAsync(DashboardDoorMap doors) => InvokeAsync(() =>
        {
            Doors = doors;
            base.OnParametersSet();
            StateHasChanged();
        });
    }

    private static async Task WithDoorsAsync(DashboardDoorMap doors, Func<InteractiveDoors, Func<string>, Task> check, bool canBook = true)
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().AddCascadingValue("CanBook", _ => canBook).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<InteractiveDoors>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Doors"] = doors }));
            await check(InteractiveDoors.Current, () => WebUtility.HtmlDecode(root.ToHtmlString()));
        });
    }

    /// <summary>
    /// El detalle enseña a cada persona, marca los nombres que faltan y lista
    /// los pedidos a la habitación con su estado.
    /// </summary>
    [Fact]
    public async Task The_unit_detail_lists_people_missing_names_and_room_orders()
    {
        var stay = Stay(Today.AddDays(-1), Today.AddDays(2), BookingStatus.CheckedIn) with { Guest = "Grupo Ríos", Adults = 3, Children = 1 };
        var people = new List<StayPerson>
        {
            new("Grupo Ríos", StayPersonRole.Holder),
            new("Carla Ríos", StayPersonRole.Companion),
            new("Sara Ríos", StayPersonRole.Child),
            new("Sin nombre", StayPersonRole.Unnamed)
        };
        var order = new StayOrder(Guid.NewGuid(), "SRV-0146", DateTime.UtcNow, ServiceOrderChannel.Portal, ServiceOrderState.Delivered, 590m, true,
            [new("Pulpo a las brasas", 1, 420m, "Alimentos"), new("Cerveza artesanal", 2, 170m, "Alimentos")]);
        var unit = new DashboardUnitToday(Guid.NewGuid(), "Cabaña 7", "Suite familiar", DoorStyle.Suite, Today, DoorState.Occupied,
            new UnitStay(stay, people, [order]), []);

        var html = await RenderAsync<DashboardUnitDetail>(new() { ["Unit"] = unit });

        Assert.Contains("Carla Ríos", html);
        Assert.Contains("Menor", html);
        Assert.Contains("1 nombre por capturar", html);
        Assert.Contains("SRV-0146", html);
        Assert.Contains("Entregado · cargado", html);
        Assert.Contains("2× Cerveza artesanal", html);
        Assert.Contains($"/services/guest-care?bookingId={stay.BookingId}", html);
    }

    /// <summary>Sin pedidos, la tarjeta conserva su encabezado y dice cómo puede pedir el huésped.</summary>
    [Theory]
    [InlineData(true, "desde su portal o por teléfono")]
    [InlineData(false, "aún no tiene acceso al portal")]
    public async Task A_stay_without_orders_says_how_they_arrive(bool portal, string expected)
    {
        var stay = Stay(Today.AddDays(-1), Today.AddDays(2), BookingStatus.CheckedIn) with { PortalActive = portal };
        var unit = new DashboardUnitToday(Guid.NewGuid(), "Cabaña 1", "Jardín", DoorStyle.Standard, Today, DoorState.Occupied,
            new UnitStay(stay, [new(stay.Guest, StayPersonRole.Holder)], []), []);

        var html = await RenderAsync<DashboardUnitDetail>(new() { ["Unit"] = unit });

        Assert.Contains("Nada pedido en esta estancia", html);
        Assert.Contains(expected, html);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "Atención al huésped</a>"));
    }

    /// <summary>Sin estancia hoy, el detalle lo dice y ofrece vender la unidad libre.</summary>
    [Fact]
    public async Task A_free_unit_detail_offers_a_new_booking()
    {
        var unit = new DashboardUnitToday(Guid.NewGuid(), "Cabaña 4", "Jardín", DoorStyle.Standard, Today, DoorState.Free, null, []);
        var html = await RenderAsync<DashboardUnitDetail>(new() { ["Unit"] = unit });
        Assert.Contains("Hoy no hay estancia en Cabaña 4", html);
        Assert.Contains("/hospitality/bookings?nueva=1&unidad=Caba%C3%B1a%204&entrada=2026-12-10", html);
        Assert.DoesNotContain("nueva=1", await RenderAsync<DashboardUnitDetail>(new() { ["Unit"] = unit }, canBook: false));
    }

    /// <summary>Cada anillo toma la regla de las metas: un tope rebasado queda fuera de meta.</summary>
    [Fact]
    public async Task Kpi_rings_use_the_goal_rules()
    {
        List<DashboardKpi> kpis =
        [
            new("occupancy", "Ocupación esta noche", "%", GoalRule.Minimum, 82m, 80m),
            new("chat", "Respuesta en chat", "min", GoalRule.Maximum, 20m, 10m)
        ];

        var html = await RenderAsync<DashboardKpiRings>(new() { ["Title"] = "Indicadores de Recepción", ["HeadingId"] = "kpi", ["Kpis"] = kpis });

        Assert.Contains("1 de 2 en meta.", html);
        Assert.Contains("Cumplido", html);
        Assert.Contains("Fuera de meta", html);
        Assert.Contains("Tope 10 min", html);
    }

    private static DoorStay Stay(DateOnly checkIn, DateOnly checkOut, BookingStatus status) =>
        new(Guid.NewGuid(), $"AUR-{Random.Shared.Next(1000, 9999)}", "Huésped de prueba", status, 2, 0, checkIn, checkOut, 0m, false);

    private static DoorUnit Unit(string name, DoorStyle style, DoorState state, DoorStay? stay) =>
        new(Guid.NewGuid(), name, "Categoría", style,
            Enumerable.Range(0, ReceptionBoardService.DoorDays).Select(i => new DoorDay(Today.AddDays(i), i == 0 ? state : DoorState.Free, i == 0 ? stay : null)).ToList());

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromResult(default(TValue)!);
    }

    private static async Task<string> RenderAsync<T>(Dictionary<string, object?> parameters, bool canBook = true) where T : IComponent
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().AddCascadingValue("CanBook", _ => canBook).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }
}
