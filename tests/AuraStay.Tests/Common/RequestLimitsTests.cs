using System.Net;
using AuraStay.Web.Common.Security;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>El límite de peticiones, con un servidor de verdad.</summary>
public sealed class RequestLimitsTests
{
    /// <summary>Pasado el tope, la API responde 429 y dice cuánto esperar; las páginas y la salud siguen.</summary>
    [Fact]
    public async Task The_api_stops_a_flood_without_stopping_the_rest()
    {
        await using var app = await ServerAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

        for (var i = 0; i < RequestLimits.ApiPerMinute; i++)
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/algo")).StatusCode);

        var rejected = await client.GetAsync("/api/algo");

        Assert.Equal(HttpStatusCode.TooManyRequests, rejected.StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/pagina")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    /// <summary>Las páginas también tienen tope, y la comprobación de salud no.</summary>
    [Fact]
    public async Task Pages_have_a_limit_and_health_does_not()
    {
        await using var app = await ServerAsync();
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.First()) };

        for (var i = 0; i < RequestLimits.PagesPerMinute; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/pagina")).StatusCode);
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/pagina")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/health")).StatusCode);
    }

    /// <summary>Cambiar de dirección dentro de la misma red IPv6 no da un cupo nuevo.</summary>
    [Theory]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:2:ffff::9", true)]
    [InlineData("2001:db8:1:2::1", "2001:db8:1:3::1", false)]
    [InlineData("::ffff:203.0.113.7", "203.0.113.7", true)]
    [InlineData("203.0.113.7", "203.0.113.8", false)]
    public void The_client_key_follows_the_network(string one, string other, bool same) =>
        Assert.Equal(same, RequestLimits.ClientKey(IPAddress.Parse(one)) == RequestLimits.ClientKey(IPAddress.Parse(other)));

    private static async Task<WebApplication> ServerAsync()
    {
        var builder = WebApplication.CreateBuilder();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Logging.ClearProviders();
        builder.Services.AddRequestLimits();
        var app = builder.Build();
        app.UseRateLimiter();
        app.MapGet("/api/algo", () => "ok");
        app.MapGet("/pagina", () => "ok");
        app.MapGet("/health", () => "ok");
        await app.StartAsync();
        return app;
    }
}
