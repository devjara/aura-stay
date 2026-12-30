using AuraStay.Tests.Support.Fixtures;
using System.Net;
using System.Reflection;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.TableBookings;
using AuraStay.Web.Features.Restaurant.TableBookings.Models;
using AuraStay.Web.Features.Restaurant.TableBookings.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Restaurant;

/// <summary>El calendario y el cupo se validan antes de enviar una mesa; una consulta pendiente o fallida nunca autoriza guardar.</summary>
public sealed class TableBookingModalTests
{
    private static readonly DateOnly Today = new(2026, 12, 17);
    private static readonly Venue Restaurant = new(Guid.NewGuid(), "Brasa", "Parrilla", "Casual", 20, null, true, [new(MealTags.Dinner, [DayOfWeek.Thursday, DayOfWeek.Friday], new(19, 0), new(20, 30))], false);
    private static readonly SlotCapacity Available = new(new(19, 0), MealTags.Dinner, 16, 20);
    private static TableBooking Booking => new(Guid.NewGuid(), Restaurant.Id, Today, Available.Slot, 2, "Camila Toledo", null, null, null, TableStatus.Pending, DateTime.UtcNow);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(365, true)]
    public void New_reservations_start_today(int offset, bool valid) =>
        Assert.Equal(valid, TableBookingRules.ValidateDate(Today.AddDays(offset), Today) is null);

    [Theory]
    [InlineData(-4, false)]
    [InlineData(-3, true)]
    [InlineData(-2, true)]
    [InlineData(1, true)]
    public void Historical_corrections_keep_the_original_lower_bound(int offset, bool valid) =>
        Assert.Equal(valid, TableBookingRules.ValidateDate(Today.AddDays(offset), Today, Today.AddDays(-3)) is null);

    [Theory]
    [InlineData(4, TableStatus.Pending, true)]
    [InlineData(5, TableStatus.Pending, false)]
    [InlineData(5, TableStatus.Confirmed, false)]
    [InlineData(5, TableStatus.Seated, false)]
    [InlineData(5, TableStatus.Cancelled, true)]
    [InlineData(5, TableStatus.NoShow, true)]
    [InlineData(0, TableStatus.Cancelled, false)]
    public void Availability_uses_party_size_and_whether_the_status_occupies_capacity(int party, TableStatus status, bool fits) =>
        Assert.Equal(fits, TableBookingRules.Fits(Available, party, status));

    [Fact]
    public async Task Calendar_replaces_native_date_and_rejects_a_date_before_its_bound()
    {
        await using var host = new Host();
        var contexts = new List<DateOnly>();
        await host.Render(new()
        {
            ["DefaultDate"] = Today.AddDays(-2),
            ["OnContextChanged"] = EventCallback.Factory.Create<(Guid VenueId, DateOnly Date)>(this, value => contexts.Add(value.Date))
        });
        Assert.DoesNotContain("type=\"date\"", await host.Html());
        Assert.Contains("app-date-picker", await host.Html());
        Assert.Equal(new[] { Today }, contexts);
        await host.Invoke("OnDateChanged", Today.AddDays(-1));
        Assert.Single(contexts);
        Assert.Contains("La fecha debe ser", await host.Html());
        await host.Invoke("OnDateChanged", Today.AddDays(1));
        Assert.Equal(new[] { Today, Today.AddDays(1) }, contexts);
    }

    [Theory]
    [InlineData(5, true)]
    [InlineData(2, false)]
    public async Task Invalid_capacity_or_a_missing_slot_cannot_call_the_submit_callback(int party, bool hasSlots)
    {
        await using var host = new Host();
        var called = false;
        await host.Render(new()
        {
            ["Editing"] = Booking with { PartySize = party },
            ["Slots"] = hasSlots ? new[] { Available } : Array.Empty<SlotCapacity>(),
            ["OnSubmit"] = (Func<TableBooking, Task<string?>>)(_ => { called = true; return Task.FromResult<string?>(null); })
        });
        await host.Invoke("SubmitAsync");
        Assert.False(called);
    }

    [Fact]
    public async Task A_cancelled_table_can_be_saved_even_when_the_slot_is_full()
    {
        await using var host = new Host();
        TableBooking? saved = null;
        await host.Render(new()
        {
            ["Editing"] = Booking with { PartySize = 6, Status = TableStatus.Cancelled },
            ["Slots"] = new[] { Available with { Booked = 20 } },
            ["OnSubmit"] = (Func<TableBooking, Task<string?>>)(value => { saved = value; return Task.FromResult<string?>(null); })
        });
        await host.Invoke("SubmitAsync");
        Assert.NotNull(saved);
        Assert.Equal(TableStatus.Cancelled, saved.Status);
    }

    [Fact]
    public async Task Failed_availability_requires_a_successful_retry_before_saving()
    {
        await using var host = new Host();
        var fail = true;
        var called = false;
        await host.Render(new()
        {
            ["Editing"] = Booking,
            ["OnContextChanged"] = EventCallback.Factory.Create<(Guid VenueId, DateOnly Date)>(this, _ => fail ? Task.FromException(new InvalidOperationException("Consulta fallida")) : Task.CompletedTask),
            ["OnSubmit"] = (Func<TableBooking, Task<string?>>)(_ => { called = true; return Task.FromResult<string?>(null); })
        });
        await host.Invoke("SubmitAsync");
        Assert.False(called);
        Assert.Contains("No pudimos cargar los horarios", await host.Html());
        Assert.Contains("Reintentar", await host.Html());
        fail = false;
        await host.Invoke("RefreshContextAsync");
        await host.Invoke("SubmitAsync");
        Assert.True(called);
    }

    [Fact]
    public async Task An_inflight_availability_query_blocks_saving()
    {
        await using var host = new Host();
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var delay = false;
        var called = false;
        await host.Render(new()
        {
            ["Editing"] = Booking,
            ["OnContextChanged"] = EventCallback.Factory.Create<(Guid VenueId, DateOnly Date)>(this, _ => delay ? pending.Task : Task.CompletedTask),
            ["OnSubmit"] = (Func<TableBooking, Task<string?>>)(_ => { called = true; return Task.FromResult<string?>(null); })
        });
        delay = true;
        var refresh = host.Invoke("RefreshContextAsync");
        await host.Invoke("SubmitAsync");
        Assert.False(called);
        pending.SetResult();
        await refresh;
        await host.Invoke("SubmitAsync");
        Assert.True(called);
    }

    [Fact]
    public async Task A_server_rejection_refreshes_availability_and_keeps_its_message()
    {
        await using var host = new Host();
        var queries = 0;
        await host.Render(new()
        {
            ["Editing"] = Booking,
            ["OnContextChanged"] = EventCallback.Factory.Create<(Guid VenueId, DateOnly Date)>(this, _ => queries++),
            ["OnSubmit"] = (Func<TableBooking, Task<string?>>)(_ => Task.FromResult<string?>("El cupo acaba de cambiar."))
        });
        await host.Invoke("SubmitAsync");
        Assert.Equal(2, queries);
        Assert.Contains("El cupo acaba de cambiar.", await host.Html());
    }

    [Fact]
    public async Task A_stale_stay_link_must_be_corrected_before_saving()
    {
        await using var host = new Host();
        var called = false;
        await host.Render(new()
        {
            ["Editing"] = Booking with { BookingId = Guid.NewGuid() },
            ["OnSubmit"] = (Func<TableBooking, Task<string?>>)(_ => { called = true; return Task.FromResult<string?>(null); })
        });
        await host.Invoke("SubmitAsync");
        Assert.False(called);
        Assert.Contains("Elige una estancia vigente", await host.Html());
    }

    /// <summary>Un minuto intermedio usa el cupo del horario en curso y se guarda tal cual.</summary>
    [Fact]
    public async Task An_arrival_between_seatings_is_saved_to_the_minute()
    {
        await using var host = new Host();
        TableBooking? saved = null;
        await host.Render(new()
        {
            ["Editing"] = Booking,
            ["OnSubmit"] = (Func<TableBooking, Task<string?>>)(value => { saved = value; return Task.FromResult<string?>(null); })
        });
        await host.Invoke("OnTimeChanged", new TimeOnly(19, 17));
        Assert.Contains("Quedan 4 de 20 lugares", await host.Html());
        await host.Invoke("SubmitAsync");
        Assert.Equal(new TimeOnly(19, 17), saved?.Slot);
    }

    /// <summary>Una hora fuera del servicio dice entre qué horas se recibe y no se guarda.</summary>
    [Fact]
    public async Task A_time_outside_the_service_explains_itself_and_is_not_saved()
    {
        await using var host = new Host();
        var called = false;
        await host.Render(new()
        {
            ["Editing"] = Booking,
            ["OnSubmit"] = (Func<TableBooking, Task<string?>>)(_ => { called = true; return Task.FromResult<string?>(null); })
        });
        await host.Invoke("OnTimeChanged", new TimeOnly(19, 45));
        Assert.Contains("Brasa recibe de 19:00 a 19:30.", await host.Html());
        await host.Invoke("SubmitAsync");
        Assert.False(called);
    }

    /// <summary>Un alta dice lo que falta, no pide estado y tiene el botón apagado hasta tenerlo todo.</summary>
    [Fact]
    public async Task A_new_booking_names_what_is_missing_and_keeps_the_button_off()
    {
        await using var host = new Host();
        await host.Render([]);
        Assert.Contains("Falta elegir la hora.", await host.Html());
        Assert.DoesNotContain("tb-status", await host.Html());
        await host.Invoke("OnTimeChanged", new TimeOnly(19, 10));
        Assert.Contains("Escribe el nombre de quien llega.", await host.Html());
        Assert.True(await host.IsSubmitDisabled());
        await host.Invoke("OnNameChanged", "Camila Toledo");
        Assert.False(await host.IsSubmitDisabled());
        await host.Invoke("OnPhoneChanged", "123");
        Assert.True(await host.IsSubmitDisabled());
        await host.Invoke("OnPhoneChanged", "9841234567");
        await host.Invoke("OnEmailChanged", "camila@");
        Assert.True(await host.IsSubmitDisabled());
        await host.Invoke("OnEmailChanged", "camila@ejemplo.com");
        Assert.False(await host.IsSubmitDisabled());
    }

    /// <summary>Un servicio que este restaurante no da sale apagado, no desaparece.</summary>
    [Fact]
    public async Task A_service_the_venue_does_not_offer_is_shown_off()
    {
        await using var host = new Host();
        var terrace = Restaurant with { Id = Guid.NewGuid(), Name = "Terraza", Schedules = [new(MealTags.Breakfast, [DayOfWeek.Thursday], new(7, 0), new(11, 0))] };
        await host.Render(new() { ["Venues"] = new[] { Restaurant, terrace } });
        var html = await host.Html();
        Assert.Matches($"aria-disabled=\"true\"[^>]*>{MealTags.Breakfast.Name}<", html);
        Assert.DoesNotMatch($"aria-disabled=\"true\"[^>]*>{MealTags.Dinner.Name}<", html);
    }

    /// <summary>Un día que no abre se marca y suelta la hora elegida.</summary>
    [Fact]
    public async Task A_closed_day_is_flagged_and_drops_the_time()
    {
        await using var host = new Host();
        await host.Render(new() { ["DefaultDate"] = Today.AddDays(2), ["DefaultSlot"] = Available.Slot });
        Assert.Contains("Brasa no abre los sábados. Elige otro día.", await host.Html());
        Assert.Contains("Sin hora", await host.Html());
        Assert.True(await host.IsSubmitDisabled());
    }

    /// <summary>«Reservar» en la hora en curso propone la siguiente marca, no una que ya pasó.</summary>
    [Fact]
    public async Task The_seating_under_way_opens_on_the_next_mark()
    {
        await using var host = new Host();
        await host.Render(new() { ["DefaultSlot"] = Available.Slot, ["Now"] = Today.ToDateTime(new(19, 12)) });
        Assert.Contains(">19:15</strong>", await host.Html());
    }

    private sealed class Host : IAsyncDisposable, IComponentActivator
    {
        private readonly ServiceProvider _services;
        private readonly HtmlRenderer _renderer;
        private HtmlRootComponent _root;
        private TableBookingModal _modal = null!;

        public Host()
        {
            _services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(this).AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
            _renderer = new(_services, _services.GetRequiredService<ILoggerFactory>());
        }

        public IComponent CreateInstance(Type type)
        {
            var component = (IComponent)Activator.CreateInstance(type)!;
            if (component is TableBookingModal modal) _modal = modal;
            return component;
        }

        public Task Render(Dictionary<string, object?> extra) => _renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = new Dictionary<string, object?> { ["IsOpen"] = true, ["Today"] = Today, ["DefaultDate"] = Today, ["Venues"] = new[] { Restaurant }, ["Slots"] = new[] { Available } };
            foreach (var pair in extra) parameters[pair.Key] = pair.Value;
            _root = await _renderer.RenderComponentAsync<TableBookingModal>(ParameterView.FromDictionary(parameters));
        });

        public Task Invoke(string method, params object[] args) => _renderer.Dispatcher.InvokeAsync(async () =>
        {
            await (typeof(TableBookingModal).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_modal, args) as Task ?? Task.CompletedTask);
            typeof(ComponentBase).GetMethod("StateHasChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_modal, null);
        });

        public async Task<bool> IsSubmitDisabled() => (await Html()).Split("btn btn-primary\"")[^1].Split('>')[0].Contains("disabled");

        public Task<string> Html() => _renderer.Dispatcher.InvokeAsync(() => WebUtility.HtmlDecode(_root.ToHtmlString()));
        public async ValueTask DisposeAsync() { await _renderer.DisposeAsync(); await _services.DisposeAsync(); }
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => ValueTask.FromResult(default(T)!);
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken token, object?[]? args) => ValueTask.FromResult(default(T)!);
    }
}
