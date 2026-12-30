using System.Net;
using AuraStay.Web.Features.Configuration.Appearance;
using AuraStay.Web.Features.Configuration.Appearance.Models;
using AuraStay.Web.Features.Configuration.Appearance.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Configuration;

public sealed class AppearanceFrontendTests
{
    private static BrandStudio Studio(BrandStudioSettings settings, string? color = null) =>
        new(settings, "Casa Mar", color, null, null, null, DateTime.UtcNow, true);

    /// <summary>Abrir y guardar sin tocar nada devuelve lo mismo, listas incluidas.</summary>
    [Fact]
    public void The_draft_round_trips_every_setting()
    {
        var settings = BrandDefaults.Settings with
        {
            LoginCover = "custom", LoginTitle = "Bienvenidos", LoginSubtitle = "Descansa aquí", PortalWelcome = "Pide tu PIN",
            WifiName = "Casa", WifiPassword = "clave", QuickMessages = ["Leña"], Phones = [new("Spa", "105")],
            TicketBusinessName = "", TicketContact = "Recepción", TicketFooter = "Gracias\nVuelve pronto",
            TicketWidthMm = 58, QrFrameText = "Escanea aquí", MenuPhrase = "Del mar a tu mesa"
        };

        Assert.Equal(settings, AppearanceDraft.From(Studio(settings)).ToSettings());
    }

    /// <summary>El color de AuraStay se guarda vacío; uno mal escrito llega tal cual para que se rechace.</summary>
    [Theory]
    [InlineData("#0f766e", "")]
    [InlineData("#2e5a44", "#2E5A44")]
    [InlineData("verde", "verde")]
    public void The_aurastay_color_is_saved_as_empty(string typed, string saved) =>
        Assert.Equal(saved, new AppearanceDraft { Color = typed }.ColorToSave);

    /// <summary>Un mensaje repetido o vacío no se agrega, y caben ocho.</summary>
    [Fact]
    public void Quick_messages_refuse_repeats_and_stop_at_the_limit()
    {
        var draft = new AppearanceDraft();

        Assert.True(draft.AddQuickMessage(" Leña "));
        Assert.False(draft.AddQuickMessage("leña"));
        Assert.False(draft.AddQuickMessage("  "));

        for (var i = draft.QuickMessages.Count; i < BrandDefaults.MaxQuickMessages; i++)
            Assert.True(draft.AddQuickMessage($"Mensaje {i}"));

        Assert.False(draft.AddQuickMessage("Uno más"));
    }

    /// <summary>Un número completo se puede marcar; una extensión solo sirve dentro del alojamiento.</summary>
    [Theory]
    [InlineData("911", "tel:911")]
    [InlineData("55 1234 5678", "tel:5512345678")]
    [InlineData("+52 55 1234 5678", "tel:+525512345678")]
    [InlineData("0", null)]
    [InlineData("105", null)]
    [InlineData("55 1234 5678 ext. 9", null)]
    public void Only_full_numbers_can_be_dialed(string number, string? link) =>
        Assert.Equal(link, PortalPhones.Dial(number));

    /// <summary>La ayuda del PIN usa el teléfono de recepción solo si el negocio lo puso.</summary>
    [Fact]
    public void Reception_is_found_only_when_the_business_added_it()
    {
        Assert.Equal("0", PortalPhones.Reception([new("Spa", "105"), new("Recepción", "0")])?.Number);
        Assert.Null(PortalPhones.Reception([new("Emergencias", "911")]));
    }

    /// <summary>Sin nombre comercial el ticket lleva el de la propiedad, y el logo cuadrado a una tinta.</summary>
    [Fact]
    public async Task The_ticket_header_uses_the_property_name_and_a_one_ink_logo()
    {
        var brand = new BrandSnapshot(null, "/wide.png", "/square.png")
        {
            PropertyName = "Casa Mar", Settings = BrandDefaults.Settings with { TicketContact = "Recepción 24 h" }
        };
        var html = await Render<BrandTicketHeader>(new() { ["Brand"] = brand });
        Assert.Contains("Casa Mar", html);
        Assert.Contains("Recepción 24 h", html);
        Assert.Contains("/square.png", html);
        Assert.Contains("brand-monochrome", html);
        Assert.DoesNotContain("AuraStay", html);
    }

    /// <summary>El texto del marco queda fuera del contenido del QR.</summary>
    [Fact]
    public async Task Qr_frame_keeps_caption_outside_the_code()
    {
        RenderFragment code = builder => builder.AddMarkupContent(0, "<svg viewBox=\"0 0 29 29\"></svg>");
        var html = await Render<BrandQrFrame>(new() { ["Text"] = "Escanea la carta", ["ChildContent"] = code });
        Assert.True(html.IndexOf("</svg>", StringComparison.Ordinal) < html.IndexOf("Escanea la carta", StringComparison.Ordinal));
        Assert.Contains("brand-qr-caption", html);
    }

    private static Task<string> Preview(string view, AppearanceDraft draft) => Render<AppearancePreview>(new()
    {
        ["View"] = view, ["Draft"] = draft, ["PropertyName"] = "Casa Mar", ["Color"] = "#2E5A44",
        ["Logo"] = "/logo.png", ["Square"] = "/square.png", ["Cover"] = "/cover.webp", ["Qr"] = "<svg></svg>"
    });

    /// <summary>Cada vista enseña lo que se está escribiendo, con el color elegido.</summary>
    [Theory]
    [InlineData("system", "/logo.png")]
    [InlineData("email", "Casa Mar")]
    [InlineData("login", "Frase del equipo")]
    [InlineData("gate", "Pide tu PIN")]
    [InlineData("inside", "Red_Huespedes")]
    [InlineData("menu", "Del mar a tu mesa")]
    public async Task Every_preview_shows_the_draft_in_the_chosen_color(string view, string expected)
    {
        var html = await Preview(view, new()
        {
            Title = "Frase del equipo", Welcome = "Pide tu PIN", WifiName = "Red_Huespedes", MenuPhrase = "Del mar a tu mesa"
        });
        Assert.Contains(expected, html);
        Assert.Contains("--pv-rgb: 46, 90, 68", html);
    }

    /// <summary>La entrada del portal lleva la cabaña ilustrada, salvo que el negocio suba su propia foto.</summary>
    [Fact]
    public async Task The_portal_entrance_only_uses_the_photo_of_the_business()
    {
        Assert.Contains("/assets/images/cabins/", await Preview("gate", new() { Cover = "resort" }));
        Assert.Contains("/cover.webp", await Preview("gate", new() { Cover = BrandDefaults.CustomCover }));
    }

    /// <summary>La clave del Wi-Fi no sale en la vista de antes del PIN.</summary>
    [Fact]
    public async Task The_wifi_is_only_shown_inside_the_portal()
    {
        var draft = new AppearanceDraft { WifiName = "Red_Huespedes", WifiPassword = "clave-de-prueba" };
        Assert.DoesNotContain("clave-de-prueba", await Preview("gate", draft));
        Assert.Contains("clave-de-prueba", await Preview("inside", draft));
    }

    /// <summary>El ticket cambia de ancho y, sin nombre propio, usa el de la propiedad.</summary>
    [Fact]
    public async Task The_ticket_preview_follows_width_and_name()
    {
        var html = await Preview("ticket", new() { TicketWidth = 58, TicketFooter = "Vuelve pronto" });
        Assert.Contains("is-narrow", html);
        Assert.Contains("Casa Mar", html);
        Assert.Contains("Vuelve pronto", html);
    }

    private static async Task<string> Render<T>(Dictionary<string, object?> parameters) where T : IComponent
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters));
            return WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) => ValueTask.FromResult(default(TValue)!);
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args) => InvokeAsync<TValue>(identifier, args);
    }
}
