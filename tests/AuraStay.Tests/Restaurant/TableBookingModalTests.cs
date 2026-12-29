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
    private static readonly Venue Restaurant = new(Guid.NewGuid(), "Brasa", "Parrilla", "Casual", 20, null, true, [], false);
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
            await (Task)typeof(TableBookingModal).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_modal, args)!;
            typeof(ComponentBase).GetMethod("StateHasChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_modal, null);
        });

        public Task<string> Html() => _renderer.Dispatcher.InvokeAsync(() => WebUtility.HtmlDecode(_root.ToHtmlString()));
        public async ValueTask DisposeAsync() { await _renderer.DisposeAsync(); await _services.DisposeAsync(); }
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<T> InvokeAsync<T>(string identifier, object?[]? args) => ValueTask.FromResult(default(T)!);
        public ValueTask<T> InvokeAsync<T>(string identifier, CancellationToken token, object?[]? args) => ValueTask.FromResult(default(T)!);
    }
}
