using AuraStay.Tests.Support.Fixtures;
using System.Net;
using System.Reflection;
using AuraStay.Web.Features.Luggage.LostProperty;
using AuraStay.Web.Features.Luggage.LostProperty.Models;
using AuraStay.Web.Features.Luggage.LostProperty.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.Web.HtmlRendering;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Luggage;

/// <summary>La captura del hallazgo conserva fecha y minutos y valida antes de guardar.</summary>
public sealed class PropertyEditorTests
{
    private static LostPropertyCard Draft => new() { Description = "Lentes", Category = LostTags.Clothing, FoundBy = "Ana Torres", Location = "Villa Arena", FoundAt = DateTime.Now.AddDays(-1).Date.AddHours(15).AddMinutes(37) };

    [Theory]
    [InlineData(-1440, true)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    [InlineData(2, false)]
    public void Found_time_preserves_existing_clock_tolerance(int minutes, bool valid)
    {
        var now = new DateTime(2026, 12, 17, 12, 0, 0);
        Assert.Equal(valid, LostPropertyRules.ValidateFoundAt(now.AddMinutes(minutes), now) is null);
    }

    [Fact]
    public void Empty_and_future_dates_are_rejected_by_normalization()
    {
        foreach (var date in new[] { default(DateTime), DateTime.Now.AddDays(1) })
            Assert.Throws<InvalidOperationException>(() => LostPropertyRules.Normalize(Draft with { FoundAt = date }, ["Villa Arena"], DateTime.Now));
    }

    [Fact]
    public async Task Editor_uses_panel_calendar_and_separate_hour_and_minute_controls()
    {
        await using var host = new Host();
        await host.Render(Draft);
        var html = await host.Html();
        Assert.Contains("app-date-picker", html);
        Assert.Contains("lost-found-hour", html);
        Assert.Contains("lost-found-minute", html);
        Assert.DoesNotContain("datetime-local", html);
        Assert.DoesNotContain("type=\"time\"", html);
        Assert.Contains("form=\"lost-editor-form\"", html);
    }

    [Fact]
    public async Task Date_and_time_changes_preserve_the_other_parts_and_reject_invalid_values()
    {
        var draft = Draft;
        await using var host = new Host();
        await host.Render(draft);
        var day = DateOnly.FromDateTime(DateTime.Now.AddDays(-3));
        await host.Invoke("SetFoundDate", day);
        Assert.Equal(day, DateOnly.FromDateTime(draft.FoundAt));
        Assert.Equal(new TimeOnly(15, 37), TimeOnly.FromDateTime(draft.FoundAt));
        await host.Invoke("SetFoundHour", new ChangeEventArgs { Value = "23" });
        await host.Invoke("SetFoundMinute", new ChangeEventArgs { Value = "59" });
        Assert.Equal(new TimeOnly(23, 59), TimeOnly.FromDateTime(draft.FoundAt));
        var before = draft.FoundAt;
        await host.Invoke("SetFoundDate", DateOnly.FromDateTime(DateTime.Now.AddDays(1)));
        await host.Invoke("SetFoundHour", new ChangeEventArgs { Value = "24" });
        await host.Invoke("SetFoundMinute", new ChangeEventArgs { Value = "-1" });
        Assert.Equal(before, draft.FoundAt);
    }

    [Fact]
    public async Task Invalid_fields_and_future_time_never_reach_the_save_callback()
    {
        await using var host = new Host();
        var called = false;
        var draft = Draft with { FoundAt = DateTime.Now.AddDays(1) };
        await host.Render(draft, _ => { called = true; return Task.CompletedTask; });
        await host.Invoke("Submit");
        Assert.False(called);
        Assert.Contains("no pueden estar en el futuro", await host.Html());
        draft.FoundAt = DateTime.Now.AddDays(-1);
        draft.Description = "";
        await host.Invoke("Submit");
        Assert.False(called);
        Assert.Contains("Completa descripción", await host.Html());
    }

    [Fact]
    public async Task Pending_save_blocks_duplicates_and_a_rejection_allows_retry()
    {
        await using var host = new Host();
        var pending = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var calls = 0;
        await host.Render(Draft, _ => { calls++; return calls == 1 ? pending.Task : Task.CompletedTask; });
        var saving = host.Invoke("Submit");
        await host.Invoke("Submit");
        Assert.Equal(1, calls);
        pending.SetException(Record.Exception((Action)(() => throw new InvalidOperationException("No se pudo guardar el objeto.")))!);
        await saving;
        Assert.Contains("No se pudo guardar", await host.Html());
        await host.Invoke("Submit");
        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task Changing_place_type_updates_choices_and_clears_the_guest_link()
    {
        var draft = Draft with { StayCode = "AUR-0087", GuestName = "María", Email = "maria@example.com", Phone = "8112345678" };
        await using var host = new Host();
        await host.Render(draft);
        await host.Invoke("ChangePlaceType", new ChangeEventArgs { Value = "common" });
        Assert.True(draft.CommonArea);
        Assert.Equal(PropertyOptions.Areas[0], draft.Location);
        Assert.Null(draft.StayCode);
        Assert.Null(draft.GuestName);
        Assert.Null(draft.Email);
        Assert.Null(draft.Phone);
        Assert.Contains("Spa", await host.Html());
        await host.Invoke("ChangePlaceType", new ChangeEventArgs { Value = "unit" });
        Assert.False(draft.CommonArea);
        Assert.Equal("Villa Arena", draft.Location);
    }

    private sealed class Host : IAsyncDisposable, IComponentActivator
    {
        private readonly ServiceProvider _services;
        private readonly HtmlRenderer _renderer;
        private HtmlRootComponent _root;
        private PropertyEditor _editor = null!;
        public Host()
        {
            _services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(this).AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
            _renderer = new(_services, _services.GetRequiredService<ILoggerFactory>());
        }
        public IComponent CreateInstance(Type type)
        {
            var component = (IComponent)Activator.CreateInstance(type)!;
            if (component is PropertyEditor editor) _editor = editor;
            return component;
        }
        public Task Render(LostPropertyCard draft, Func<LostPropertyCard, Task>? save = null) => _renderer.Dispatcher.InvokeAsync(async () =>
            _root = await _renderer.RenderComponentAsync<PropertyEditor>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Draft"] = draft, ["Units"] = new[] { "Villa Arena" },
                ["OnSave"] = EventCallback.Factory.Create(this, save ?? (_ => Task.CompletedTask))
            })));
        public Task Invoke(string method, params object[] args) => _renderer.Dispatcher.InvokeAsync(async () =>
        {
            var result = typeof(PropertyEditor).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_editor, args);
            if (result is Task task) await task;
            typeof(ComponentBase).GetMethod("StateHasChanged", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(_editor, null);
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
