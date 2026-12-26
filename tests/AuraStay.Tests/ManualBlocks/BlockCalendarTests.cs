using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
using AuraStay.Web.Features.Hospitality.Availability;
using AuraStay.Web.Features.Hospitality.Availability.Models;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.ManualBlocks;

public sealed class BlockCalendarTests
{
    private static readonly DateOnly Day = new(2027, 5, 10);
    private static readonly BlockCalendarPeriod First = new(Guid.NewGuid(), "Suite", Day, Day.AddDays(2), "Confirmed");
    private static readonly BlockCalendarPeriod Second = new(Guid.NewGuid(), "Suite", Day.AddDays(3), Day.AddDays(5), "Pending");

    [Fact]
    public void A_single_free_night_between_reservations_is_available_but_crossing_them_is_not()
    {
        Assert.False(First.Overlaps(Day.AddDays(2), Day.AddDays(3)));
        Assert.False(Second.Overlaps(Day.AddDays(2), Day.AddDays(3)));
        Assert.True(First.Overlaps(Day.AddDays(1), Day.AddDays(4)));
        Assert.True(Second.Overlaps(Day.AddDays(1), Day.AddDays(4)));
        Assert.False(First.Overlaps(Day, Day));
    }

    [Fact]
    public void Only_selected_units_count_and_editing_excludes_its_own_block()
    {
        var block = new BlockCalendarPeriod(Guid.NewGuid(), "Cabin", Day, Day.AddDays(2), "Blocked");
        Assert.Empty(BlockCalendarRules.ForUnits([First, block], []));
        Assert.Equal([First], BlockCalendarRules.ForUnits([First, block], ["Suite"]));
        Assert.Equal(2, BlockCalendarRules.ForUnits([First, block], ["Suite", "Cabin"]).Count);
        Assert.Equal([First], BlockCalendarRules.ForUnits([First, block], ["Suite", "Cabin"], block.Id));
    }

    [Fact]
    public async Task The_modal_blocks_occupied_ranges_and_allows_the_single_free_night()
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var submitted = new List<QuickBlockModal.BlockRequest>();
        DateOnly? queriedSince = null;
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<TestModal>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["IsOpen"] = true, ["Today"] = Day,
                ["Units"] = new[] { new Unit("Suite", "Suite", 1000m) },
                ["Preset"] = new QuickBlockModal.BlockPreset("Suite", Day, Day.AddDays(1)),
                ["LoadCalendar"] = (Func<DateOnly, Task<IReadOnlyList<BlockCalendarPeriod>>>)(since =>
                { queriedSince = since; return Task.FromResult<IReadOnlyList<BlockCalendarPeriod>>([First, Second]); }),
                ["OnSubmit"] = (Func<QuickBlockModal.BlockRequest, Task<IReadOnlyList<string>>>)(request =>
                { submitted.Add(request); return Task.FromResult<IReadOnlyList<string>>([]); })
            }));
            var modal = TestModal.Current;
            Assert.Equal(Day, queriedSince);
            var html = WebUtility.HtmlDecode(root.ToHtmlString());
            Assert.Contains("Esas fechas no están libres", html);
            Assert.Contains("disabled", Regex.Match(html, "<button[^>]*type=\"submit\"[^>]*>").Value);
            await modal.SubmitAsync();
            Assert.Empty(submitted);
            modal.SelectDates(Day.AddDays(1), Day.AddDays(4));
            await modal.SubmitAsync();
            Assert.Empty(submitted);
            modal.SelectDates(Day.AddDays(2), Day.AddDays(3));
            Assert.DoesNotContain("disabled", Regex.Match(root.ToHtmlString(), "<button[^>]*type=\"submit\"[^>]*>").Value);
            await modal.SubmitAsync();
            var saved = Assert.Single(submitted);
            Assert.Equal(Day.AddDays(2), saved.From);
            Assert.Equal(Day.AddDays(3), saved.To);
        });
    }

    [Fact]
    public async Task A_failed_availability_query_never_enables_saving()
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<TestModal>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["IsOpen"] = true, ["Today"] = Day, ["Units"] = new[] { new Unit("Suite", "Suite", 1000m) },
                ["Preset"] = new QuickBlockModal.BlockPreset("Suite", Day, Day.AddDays(1)),
                ["LoadCalendar"] = (Func<DateOnly, Task<IReadOnlyList<BlockCalendarPeriod>>>)(_ => throw new InvalidOperationException()),
                ["OnSubmit"] = (Func<QuickBlockModal.BlockRequest, Task<IReadOnlyList<string>>>)(_ => throw new Exception("No debe enviarse."))
            }));
            Assert.Contains("No pudimos cargar la disponibilidad", root.ToHtmlString());
            Assert.Contains("disabled", Regex.Match(root.ToHtmlString(), "<button[^>]*type=\"submit\"[^>]*>").Value);
            await TestModal.Current.SubmitAsync();
        });
    }

    public sealed class TestModal : QuickBlockModal
    {
        public static TestModal Current { get; private set; } = null!;
        protected override void OnInitialized() { base.OnInitialized(); Current = this; }
        public Task SubmitAsync() => (Task)typeof(QuickBlockModal).GetMethod("SubmitAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, null)!;
        public void SelectDates(DateOnly from, DateOnly to)
        {
            var dates = new List<DateTimeOffset> { new(from.ToDateTime(TimeOnly.MinValue)), new(to.ToDateTime(TimeOnly.MinValue)) };
            typeof(QuickBlockModal).GetMethod("OnRangeChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, [dates]);
        }
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => ValueTask.FromException<TValue>(new InvalidOperationException("El render estático no ejecuta JavaScript."));
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);
    }
}
