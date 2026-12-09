using AuraStay.Tests.Support.Fixtures;
using System.Reflection;
using AuraStay.Web.Features.Hospitality.Bookings;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Bookings;

public sealed class BookingCancellationTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("\r\n\t")]
    public void Empty_cancellation_reasons_are_rejected(string? reason)
        => Assert.Throws<InvalidOperationException>(() => BookingCancellationRules.RequireReason(reason));

    [Fact]
    public async Task The_store_requires_a_valid_reason_before_cancelling()
    {
        var store = new BookingMockService();
        var booking = store.Snapshot.First(b => b.Status == BookingStatus.Confirmed);
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.TransitionAsync(booking.Id, BookingStatus.Cancelled));
        await Assert.ThrowsAsync<InvalidOperationException>(async () => await store.TransitionAsync(booking.Id, BookingStatus.Cancelled, reason: new string('x', 301)));
        Assert.Equal(BookingStatus.Confirmed, (await store.FindByIdAsync(booking.Id))!.Status);
        Assert.Equal(300, BookingCancellationRules.RequireReason(new string('x', 300)).Length);
        Assert.Equal(BookingStatus.Cancelled, (await store.TransitionAsync(booking.Id, BookingStatus.Cancelled, reason: "Solicitud del huésped"))!.Status);
    }

    [Fact]
    public async Task The_dialog_requires_both_a_reason_and_explicit_confirmation_and_preserves_rejected_drafts()
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var booking = new BookingMockService().Snapshot.First(b => b.Status == BookingStatus.Confirmed);
        var calls = 0;
        var closes = 0;
        string? submitted = null;
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<InteractiveCancellation>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Booking"] = booking,
                ["OnConfirm"] = (Func<string, Task<string?>>)(reason =>
                {
                    calls++;
                    submitted = reason;
                    return Task.FromResult<string?>(calls == 1 ? "No se pudo cancelar." : null);
                }),
                ["OnClose"] = EventCallback.Factory.Create(new object(), () => closes++)
            }));
            var modal = InteractiveCancellation.Current;
            await modal.SubmitAsync("Solicitud del huésped", false);
            await modal.SubmitAsync("  ", true);
            Assert.Equal(0, calls);
            await modal.SubmitAsync("  Solicitud del huésped  ", true);
            Assert.Equal(1, calls);
            Assert.Equal("Solicitud del huésped", submitted);
            Assert.Equal(0, closes);
            Assert.Contains("No se pudo cancelar.", root.ToHtmlString());
            Assert.Contains("Solicitud del huésped", System.Net.WebUtility.HtmlDecode(root.ToHtmlString()));
            await modal.SubmitAsync("Solicitud del huésped", true);
            Assert.Equal(2, calls);
            Assert.Equal(1, closes);
        });
    }

    public sealed class InteractiveCancellation : BookingCancellationModal
    {
        public static InteractiveCancellation Current { get; private set; } = null!;
        protected override void OnInitialized() { base.OnInitialized(); Current = this; }
        public async Task SubmitAsync(string reason, bool confirmed)
        {
            var type = typeof(BookingCancellationModal);
            type.GetField("_reason", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(this, reason);
            type.GetField("_confirmed", BindingFlags.Instance | BindingFlags.NonPublic)!.SetValue(this, confirmed);
            await (Task)type.GetMethod("SubmitAsync", BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, null)!;
            StateHasChanged();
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
