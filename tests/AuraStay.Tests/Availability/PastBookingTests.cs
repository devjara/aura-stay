using AuraStay.Tests.Support.Fixtures;
using System.Net;
using System.Reflection;
using AuraStay.Web.Features.Hospitality.Availability;
using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Availability;

public sealed class PastBookingTests
{
    [Theory]
    [InlineData(-90, -89, false)]
    [InlineData(-1, 1, false)]
    [InlineData(0, 1, true)]
    [InlineData(90, 91, true)]
    [InlineData(0, 0, false)]
    [InlineData(1, 0, false)]
    public void New_stays_start_today_or_later_and_require_a_later_departure(int start, int end, bool allowed)
    {
        var today = new DateOnly(2026, 12, 7);
        Assert.Equal(allowed, BookingDateRules.CanCreate(today.AddDays(start), today.AddDays(end), today));
        if (allowed)
            BookingDateRules.RequireNewStay(today.AddDays(start), today.AddDays(end), today);
        else
            Assert.Throws<InvalidOperationException>(() => BookingDateRules.RequireNewStay(today.AddDays(start), today.AddDays(end), today));
    }

    [Theory]
    [InlineData(-88, false)]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public async Task The_unit_grid_hides_creation_for_past_days_and_guards_the_callback(int offset, bool allowed)
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var today = new DateOnly(2026, 12, 7);
            var day = today.AddDays(offset);
            var calls = 0;
            var blockCalls = 0;
            var root = await renderer.RenderComponentAsync<TestChart>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Today"] = today,
                ["Data"] = new TapeChartData([new DayColumn(day, offset == 0, offset < 0, 0, 1)],
                    [new TapeRow { Unit = new Unit("Suite", "Suite", 1000m), Segments = [] }], AvailabilitySummary.Empty),
                ["OnCreateHere"] = EventCallback.Factory.Create<(string UnitName, DateOnly From, DateOnly To)>(this, _ => calls++),
                ["OnBlockHere"] = EventCallback.Factory.Create<(string UnitName, DateOnly From, DateOnly To)>(this, _ => blockCalls++)
            }));
            var chart = TestChart.Current;
            await chart.OnRangeSelected(new TapeChart.RangeSelection("Suite", 0, 0, false, 0, 0, 48, 40));
            var html = WebUtility.HtmlDecode(root.ToHtmlString());
            Assert.Equal(allowed, html.Contains("Crear reserva aquí"));
            Assert.Equal(allowed, html.Contains("Bloquear fechas"));
            Assert.Equal(!allowed, html.Contains("No se pueden crear reservas en fechas pasadas."));
            await chart.CreateAsync(new TapeChart.PendingRange("Suite", day, day.AddDays(1), [], 0, 48));
            Assert.Equal(allowed ? 1 : 0, calls);
            await chart.BlockAsync(new TapeChart.PendingRange("Suite", day, day.AddDays(1), [], 0, 48));
            Assert.Equal(allowed ? 1 : 0, blockCalls);
        });
    }

    [Fact]
    public async Task The_store_rejects_past_stays_without_adding_a_booking()
    {
        var store = new BookingMockService();
        var count = store.Snapshot.Count;
        var draft = store.Snapshot.First() with { CheckIn = store.Today.AddDays(-1), CheckOut = store.Today.AddDays(1) };
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.CreateAsync(draft));
        Assert.Equal(count, store.Snapshot.Count);
    }

    public sealed class TestChart : TapeChart
    {
        public static TestChart Current { get; private set; } = null!;
        protected override void OnInitialized() { base.OnInitialized(); Current = this; }
        public Task CreateAsync(PendingRange range) =>
            (Task)typeof(TapeChart).GetMethod("RaiseCreateAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, [range])!;
        public Task BlockAsync(PendingRange range) =>
            (Task)typeof(TapeChart).GetMethod("RaiseBlockAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, [range])!;
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            ValueTask.FromException<TValue>(new InvalidOperationException("El render estático no ejecuta JavaScript."));
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) =>
            InvokeAsync<TValue>(identifier, args);
    }
}
