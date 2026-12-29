using AuraStay.Web.Common.Ui.Forms;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Availability;

public sealed class AppDatePickerTests
{
    [Theory]
    [InlineData("2026-12-10", false, true)]
    [InlineData("2026-12-11", false, true)]
    [InlineData("2026-12-12", false, false)]
    [InlineData("2026-11-30", false, false)]
    [InlineData("fecha inválida", false, false)]
    [InlineData("2026-12-10", true, false)]
    public async Task Date_selection_respects_bounds_and_the_disabled_state(string raw, bool disabled, bool accepted)
    {
        using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        Harness? picker = null;
        DateOnly? selected = null;
        var parameters = new Dictionary<string, object?>
        {
            ["Id"] = "test-day", ["Label"] = "Día", ["Value"] = new DateOnly(2026, 12, 11),
            ["Min"] = new DateOnly(2026, 12, 1), ["Max"] = new DateOnly(2026, 12, 11), ["Disabled"] = disabled,
            ["Capture"] = (Action<Harness>)(value => picker = value),
            ["ValueChanged"] = EventCallback.Factory.Create<DateOnly>(new object(), (DateOnly value) => selected = value)
        };
        await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<Harness>(ParameterView.FromDictionary(parameters)));
        await renderer.Dispatcher.InvokeAsync(() => picker!.SelectAsync(raw));
        Assert.Equal(accepted, selected.HasValue);
        if (accepted) Assert.Equal(DateOnly.Parse(raw), selected);
    }

    /// <summary>Un día de la semana cerrado no se puede elegir aunque llegue desde el navegador.</summary>
    [Fact]
    public async Task A_closed_weekday_is_never_selected()
    {
        using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        Harness? picker = null;
        var selected = new List<DateOnly>();
        var parameters = new Dictionary<string, object?>
        {
            ["Id"] = "test-day", ["Label"] = "Día", ["Inline"] = true, ["ClosedDays"] = new[] { DayOfWeek.Monday },
            ["Capture"] = (Action<Harness>)(value => picker = value),
            ["ValueChanged"] = EventCallback.Factory.Create<DateOnly>(new object(), selected.Add)
        };
        await renderer.Dispatcher.InvokeAsync(() => renderer.RenderComponentAsync<Harness>(ParameterView.FromDictionary(parameters)));
        await renderer.Dispatcher.InvokeAsync(() => picker!.SelectAsync("2026-12-28"));
        await renderer.Dispatcher.InvokeAsync(() => picker!.SelectAsync("2026-12-29"));
        Assert.Equal([new DateOnly(2026, 12, 29)], selected);
    }

    public sealed class Harness : AppDatePicker
    {
        [Parameter] public Action<Harness>? Capture { get; set; }
        protected override void OnInitialized() => Capture?.Invoke(this);
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => ValueTask.FromResult(default(TValue)!);
    }
}
