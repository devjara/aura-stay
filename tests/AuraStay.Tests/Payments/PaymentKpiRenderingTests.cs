using System.Net;
using AuraStay.Web.Features.Hospitality.Payments;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Payments;

/// <summary>El resumen de cobros describe los reembolsos sin contradecir su importe.</summary>
public sealed class PaymentKpiRenderingTests
{
    [Theory]
    [InlineData(0, "Sin reembolsos ni intentos fallidos en el periodo")]
    [InlineData(390, "Reembolsos registrados en el periodo, sin intentos fallidos ni pendientes")]
    public async Task The_caption_distinguishes_refunds_from_an_empty_period(int refunded, string expected)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var html = await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<PaymentKpiRow>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                [nameof(PaymentKpiRow.Kpis)] = new PaymentKpis(1000m, refunded, 500m, 500m, 0, 0m, 0, 0m),
                [nameof(PaymentKpiRow.Period)] = PaymentPeriod.ThisMonth
            }));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });

        Assert.Contains(expected, html);
        if (refunded > 0)
            Assert.DoesNotContain("Sin reembolsos ni intentos fallidos en el periodo", html);
    }
}
