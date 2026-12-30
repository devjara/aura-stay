using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Configuration.Appearance.Models;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Services;

/// <summary>Las tarjetas del Inicio del portal salen solo si el negocio tiene ese dato.</summary>
public sealed class GuestPortalHomeViewTests
{
    private static readonly PortalUnit Unit = new(Guid.NewGuid(), Guid.NewGuid(), "Cabaña Olivo", "Casa Mar", "/cabin.webp");

    [Fact]
    public async Task Without_data_the_home_has_no_empty_cards()
    {
        var html = await RenderAsync(BrandDefaults.Settings with { Phones = [] });

        Assert.Contains("Cabaña Olivo", html);
        Assert.DoesNotContain("Wi-Fi", html);
        Assert.DoesNotContain("home-tiles", html);
        Assert.DoesNotContain("Ver carta", html);
        Assert.DoesNotContain("Llamar", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task The_wifi_key_can_be_copied()
    {
        var html = await RenderAsync(BrandDefaults.Settings with { WifiName = "Red_Huespedes", WifiPassword = "clave-de-prueba" });

        Assert.Contains("Red_Huespedes", html);
        Assert.Contains("clave-de-prueba", html);
        Assert.Contains("Copiar clave", html);
    }

    /// <summary>Una red abierta no ofrece copiar una clave que no existe.</summary>
    [Fact]
    public async Task An_open_network_has_no_copy_button()
    {
        var html = await RenderAsync(BrandDefaults.Settings with { WifiName = "Red_Abierta", WifiPassword = "" });

        Assert.Contains("Red_Abierta", html);
        Assert.DoesNotContain("Copiar clave", html);
    }

    [Fact]
    public async Task Each_restaurant_links_to_its_public_menu()
    {
        var venue = new PortalVenue(Guid.NewGuid(), "Brasa", "Hoy no abre");
        var html = await RenderAsync(BrandDefaults.Settings, venue);

        Assert.Contains($"href=\"/menu/{venue.Id}\"", html);
        Assert.Contains("Hoy no abre", html);
    }

    /// <summary>Sin horarios no hay hora que ofrecer: queda solo la carta.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Booking_a_table_is_offered_only_where_there_are_hours(bool takesTables)
    {
        var html = await RenderAsync(BrandDefaults.Settings, new PortalVenue(Guid.NewGuid(), "Brasa", "Hoy no abre", takesTables));

        Assert.Equal(takesTables, html.Contains("Reservar mesa"));
        Assert.Contains("Ver carta", html);
    }

    private static async Task<string> RenderAsync(BrandStudioSettings settings, params PortalVenue[] venues)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var parameters = ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Brand"] = BrandSnapshot.None with { Settings = settings }, ["Unit"] = Unit, ["Venues"] = venues
        });
        return await renderer.Dispatcher.InvokeAsync(async () =>
            System.Net.WebUtility.HtmlDecode((await renderer.RenderComponentAsync<GuestPortalHome>(parameters)).ToHtmlString()));
    }
}
