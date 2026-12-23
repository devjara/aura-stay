using AuraStay.Tests.Support.Fixtures;
using System.Net;
using System.Reflection;
using System.Text.RegularExpressions;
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

public sealed class BookingDetailPanelTests
{
    [Theory]
    [InlineData(BookingStatus.Confirmed, 0, "Registrar Check-in", true)]
    [InlineData(BookingStatus.Confirmed, 100, "Registrar Check-in", true)]
    [InlineData(BookingStatus.Confirmed, 1000, "Registrar Check-in", false)]
    [InlineData(BookingStatus.CheckedIn, 0, "Registrar Check-out", true)]
    [InlineData(BookingStatus.CheckedIn, 100, "Registrar Check-out", true)]
    [InlineData(BookingStatus.CheckedIn, 1000, "Registrar Check-out", false)]
    public async Task The_detail_and_table_gate_arrival_and_departure_by_payments(BookingStatus status, int paid, string label, bool blocked)
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var booking = (await SampleAsync(status)) with
        {
            RoomSubtotal = 1000m, TaxRate = 0m, CouponPercent = 0m, LongStayPercent = 0m, Addons = [], ServicesTotal = 0m,
            Payments = paid == 0 ? [] : [new BookingPayment(Guid.NewGuid(), DateOnly.FromDateTime(DateTime.Today), paid, PaymentMethod.Transfer, null)]
        };
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var detail = await renderer.RenderComponentAsync<BookingDetailPanel>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Booking"] = booking }));
            var table = await renderer.RenderComponentAsync<BookingTable>(ParameterView.FromDictionary(new Dictionary<string, object?> { ["Bookings"] = new[] { booking } }));
            foreach (var html in new[] { detail.ToHtmlString(), table.ToHtmlString() })
            {
                var buttons = Regex.Matches(html, "<button\\b[^>]*>.*?</button>", RegexOptions.Singleline)
                    .Cast<Match>().Where(m => m.Value.Contains(label)).ToArray();
                Assert.NotEmpty(buttons);
                Assert.All(buttons, button => Assert.Equal(blocked, button.Value.Contains("disabled")));
            }
            if (blocked) Assert.Contains("sección Pagos", WebUtility.HtmlDecode(detail.ToHtmlString()));
        });
    }

    [Theory]
    [InlineData(BookingStatus.Pending, false)]
    [InlineData(BookingStatus.Confirmed, false)]
    [InlineData(BookingStatus.Cancelled, true)]
    public async Task Cancelled_bookings_disable_payment_and_remove_the_whatsapp_link(BookingStatus status, bool disabled)
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var booking = await SampleAsync(status);
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<BookingDetailPanel>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Booking"] = booking
            }));
            var html = WebUtility.HtmlDecode(root.ToHtmlString());
            var payment = Regex.Match(html, "<button[^>]*>\\s*<i[^>]*></i>Registrar pago en recepción\\s*</button>").Value;
            Assert.NotEmpty(payment);
            Assert.Equal(disabled, payment.Contains("disabled"));
            Assert.Equal(!disabled, html.Contains("https://wa.me/"));
        });
    }

    [Fact]
    public async Task Cancelling_with_the_payment_form_open_removes_the_form_and_blocks_submission()
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var booking = await SampleAsync(BookingStatus.Confirmed);
        var payments = 0;
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<InteractivePanel>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Booking"] = booking,
                ["OnRegisterPayment"] = EventCallback.Factory.Create<(Booking, decimal, PaymentMethod, string?)>(new object(),
                    (Action<(Booking, decimal, PaymentMethod, string?)>)(_ => payments++))
            }));
            var panel = InteractivePanel.Current;
            await panel.TriggerAsync("OpenPaymentForm");
            Assert.Contains("payment-amount", root.ToHtmlString());
            await panel.SetParametersAsync(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Booking"] = booking with { Status = BookingStatus.Cancelled }
            }));
            Assert.DoesNotContain("payment-amount", root.ToHtmlString());
            await panel.TriggerAsync("OpenPaymentForm");
            await panel.TriggerAsync("SubmitPaymentAsync");
            Assert.DoesNotContain("payment-amount", root.ToHtmlString());
            Assert.Equal(0, payments);
        });
    }

    private static async Task<Booking> SampleAsync(BookingStatus status)
    {
        var rows = await new BookingMockService().QueryAsync(new BookingFilter());
        return rows.First(b => !b.IsFullyPaid && b.HasReachablePhone) with { Status = status };
    }

    public sealed class InteractivePanel : BookingDetailPanel
    {
        public static InteractivePanel Current { get; private set; } = null!;
        protected override void OnInitialized() { base.OnInitialized(); Current = this; }
        public async Task TriggerAsync(string method)
        {
            var result = typeof(BookingDetailPanel).GetMethod(method, BindingFlags.Instance | BindingFlags.NonPublic)!.Invoke(this, null);
            if (result is Task task) await task;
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
