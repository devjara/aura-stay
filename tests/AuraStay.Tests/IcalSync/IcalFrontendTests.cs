using System.Net;
using System.Reflection;
using AuraStay.Web.Features.Hospitality.IcalSync;
using AuraStay.Web.Features.Hospitality.IcalSync.Models;
using AuraStay.Web.Features.Notifications.Center;
using AuraStay.Web.Features.Notifications.Center.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;
using D = AuraStay.Web.Common.Domain;

namespace AuraStay.Tests.IcalSync;

public sealed class IcalFrontendTests
{
    private static readonly Guid UnitId = Guid.NewGuid();
    private static readonly FeedRow Feed = new(Guid.NewGuid(), UnitId, "Suite Mar", "Suite",
        D.IcalPlatform.Booking, "https://calendar.example/export", true, DateTime.UtcNow,
        D.SyncStatus.Ok, "Choca con AUR-2042: revisa una posible sobreventa.", 3);

    [Fact]
    public async Task Pending_probe_prevents_close_save_and_duplicate_probe_and_keeps_the_url()
    {
        await using var ui = new RenderSession();
        var answer = new TaskCompletionSource<UrlProbe>();
        var entered = new TaskCompletionSource();
        var calls = 0; var closes = 0; var saves = 0;
        string? testedUrl = null;
        var html = await ui.Render<TestModal>(new()
        {
            ["IsOpen"] = true, ["Editing"] = Feed,
            ["OnClose"] = EventCallback.Factory.Create(this, () => closes++),
            ["OnProbe"] = (Func<string, Task<UrlProbe>>)(url => { calls++; testedUrl = url; entered.SetResult(); return answer.Task; }),
            ["OnSubmit"] = (Func<FeedDraft, Task<string?>>)(_ => { saves++; return Task.FromResult<string?>(null); })
        });
        var modal = TestModal.Current;
        var pending = ui.Renderer.Dispatcher.InvokeAsync(() => modal.Trigger("ProbeAsync"));
        await entered.Task;
        await modal.Trigger("SubmitAsync");
        await modal.Trigger("RequestCloseAsync");
        await modal.Trigger("ProbeAsync");
        await modal.Input("https://changed.example");
        var busy = await ui.Html(html);
        Assert.Contains("aria-busy=\"true\"", busy);
        Assert.Contains("<fieldset disabled", busy);
        Assert.Contains("Puede tardar hasta 20 segundos", busy);
        Assert.Equal(0, saves); Assert.Equal(0, closes); Assert.Equal(1, calls);
        Assert.Equal(Feed.Url, testedUrl);
        answer.SetResult(new(true, "Enlace válido", 3));
        await pending;
        var ready = await ui.Html(html);
        Assert.Contains("aria-busy=\"false\"", ready);
        Assert.DoesNotContain("<fieldset disabled", ready);
        Assert.Contains("Enlace válido", ready);
        Assert.Contains(Feed.Url, ready);
        Assert.DoesNotContain("https://changed.example", ready);
        await modal.Trigger("RequestCloseAsync");
        Assert.Equal(1, closes);
    }

    [Theory]
    [InlineData("network")]
    [InlineData("cancel")]
    [InlineData("invalid")]
    public async Task Failed_probe_unlocks_the_form_and_can_be_retried(string failure)
    {
        await using var ui = new RenderSession();
        var calls = 0;
        var html = await ui.Render<TestModal>(new()
        {
            ["IsOpen"] = true, ["Editing"] = Feed,
            ["OnProbe"] = (Func<string, Task<UrlProbe>>)(_ => ++calls == 1
                ? Task.FromException<UrlProbe>(failure switch { "network" => new HttpRequestException(), "cancel" => new OperationCanceledException(), _ => new InvalidOperationException() })
                : Task.FromResult(new UrlProbe(true, "Recuperado", 0)))
        });
        await TestModal.Current.Trigger("ProbeAsync");
        var failed = await ui.Html(html);
        Assert.Contains("No se pudo comprobar", failed);
        Assert.Contains("aria-busy=\"false\"", failed);
        Assert.DoesNotContain("<fieldset disabled", failed);
        await TestModal.Current.Trigger("ProbeAsync");
        Assert.Contains("Recuperado", await ui.Html(html));
    }

    [Fact]
    public async Task Saving_prevents_close_probe_and_duplicate_save()
    {
        await using var ui = new RenderSession();
        var answer = new TaskCompletionSource<string?>(); var entered = new TaskCompletionSource();
        var saves = 0; var probes = 0; var closes = 0;
        var html = await ui.Render<TestModal>(new()
        {
            ["IsOpen"] = true, ["Editing"] = Feed,
            ["OnClose"] = EventCallback.Factory.Create(this, () => closes++),
            ["OnProbe"] = (Func<string, Task<UrlProbe>>)(_ => { probes++; return Task.FromResult(new UrlProbe(true, "OK", 0)); }),
            ["OnSubmit"] = (Func<FeedDraft, Task<string?>>)(_ => { saves++; entered.SetResult(); return answer.Task; })
        });
        var pending = ui.Renderer.Dispatcher.InvokeAsync(() => TestModal.Current.Trigger("SubmitAsync"));
        await entered.Task;
        await TestModal.Current.Trigger("SubmitAsync"); await TestModal.Current.Trigger("ProbeAsync");
        await TestModal.Current.Trigger("RequestCloseAsync");
        Assert.Equal(1, saves); Assert.Equal(0, probes); Assert.Equal(0, closes);
        answer.SetResult("No se pudo guardar"); await pending;
        Assert.Contains("No se pudo guardar", await ui.Html(html));
        Assert.Contains("aria-busy=\"false\"", await ui.Html(html));
    }

    [Fact]
    public async Task Healthy_feed_conflict_is_prominent_and_keeps_the_booking_reference()
    {
        await using var ui = new RenderSession();
        var html = await ui.Render<IcalFeedTable>(new() { ["Feeds"] = new[] { Feed }, ["TotalFeeds"] = 1, ["NowUtc"] = DateTime.UtcNow });
        var text = await ui.Html(html);
        Assert.Contains("Sincronizado", text);
        Assert.Contains("ical-overbooking-callout", text);
        Assert.Contains("Posible sobreventa", text);
        Assert.Contains("AUR-2042", text);
    }

    [Fact]
    public async Task Inbox_distinguishes_overbooking_from_network_failure_for_the_same_event()
    {
        await using var ui = new RenderSession();
        var conflict = new AlertCard { Title = "Posible sobreventa · Suite Mar", EventKey = "ical.sync_error", Message = "Revisa AUR-2042", Module = "Sincronización iCal", Priority = AlertPriority.Critical };
        var failure = conflict with { Id = Guid.NewGuid(), Title = "No se pudo sincronizar Booking · Suite Mar" };
        var html = await ui.Render<AlertInbox>(new() { ["Alerts"] = new[] { conflict, failure } });
        var text = await ui.Html(html);
        Assert.True(conflict.IsOverbooking); Assert.False(failure.IsOverbooking);
        Assert.NotEqual(conflict.Icon, failure.Icon);
        Assert.Contains("notification-overbooking", text);
        Assert.Contains("Revisar sobreventa", text);
        Assert.Contains("Acción requerida", text);
        Assert.Contains("Revisa AUR-2042", text);
        Assert.False((conflict with { EventKey = "booking.confirmed" }).IsOverbooking);
    }

    // Ejecuta los manejadores sobre el dispatcher y fuerza el render como lo haría un evento.
    public sealed class TestModal : IcalFeedModal
    {
        public static TestModal Current { get; private set; } = null!;
        protected override void OnInitialized() { base.OnInitialized(); Current = this; }
        public Task Trigger(string name) => InvokeAsync(async () =>
        {
            var task = (Task)typeof(IcalFeedModal).GetMethod(name, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, null)!;
            StateHasChanged(); await task; StateHasChanged();
        });
        public Task Input(string value) => InvokeAsync(() => typeof(IcalFeedModal)
            .GetMethod("OnUrlInput", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, [new ChangeEventArgs { Value = value }]));
    }

    private sealed class RenderSession : IAsyncDisposable
    {
        private readonly ServiceProvider _services = new ServiceCollection().AddLogging()
            .AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        public HtmlRenderer Renderer { get; }
        public RenderSession() => Renderer = new(_services, _services.GetRequiredService<ILoggerFactory>());
        public Task<Microsoft.AspNetCore.Components.Web.HtmlRendering.HtmlRootComponent> Render<T>(Dictionary<string, object?> parameters) where T : IComponent
            => Renderer.Dispatcher.InvokeAsync(() => Renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters)));
        public Task<string> Html(Microsoft.AspNetCore.Components.Web.HtmlRendering.HtmlRootComponent root)
            => Renderer.Dispatcher.InvokeAsync(() => WebUtility.HtmlDecode(root.ToHtmlString()));
        public async ValueTask DisposeAsync() { await Renderer.DisposeAsync(); await _services.DisposeAsync(); }
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => ValueTask.FromException<TValue>(new InvalidOperationException("El render estático no ejecuta JavaScript."));
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);
    }
}
