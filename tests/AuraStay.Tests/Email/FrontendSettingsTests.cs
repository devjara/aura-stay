using System.Net;
using System.Reflection;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Configuration.Appearance;
using AuraStay.Web.Features.Dashboard.Models;
using AuraStay.Web.Features.Hospitality.Units;
using AuraStay.Web.Features.Hospitality.Units.Services;
using AuraStay.Web.Features.Notifications.Email.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Email;

/// <summary>Los controles nuevos no guardan sin permiso, con entradas inválidas ni durante una operación.</summary>
public sealed class FrontendSettingsTests
{
    private static PropertyEmailView View(bool real = true) => new("Aura <aura@correo.example.test>", false, real, null, null, null, "reservas", null, [], null, null);

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    [InlineData(true, false)]
    public async Task Sender_saving_requires_permission_and_an_idle_editor(bool canEdit, bool busy)
    {
        await using var host = new Host();
        (string Name, string ReplyTo, string LocalPart)? sent = null;
        await host.Render<PropertyEmailEditor>(new()
        {
            ["View"] = View(), ["CanEdit"] = canEdit, ["Busy"] = busy,
            ["OnSaveSender"] = EventCallback.Factory.Create<(string Name, string ReplyTo, string LocalPart)>(this, value => sent = value)
        });
        var editor = host.Get<PropertyEmailEditor>();
        Set(editor, "_name", "Hotel de prueba");
        Set(editor, "_reply", "reservas@example.test");
        await host.Invoke(editor, "SaveSenderAsync");
        Assert.Equal(canEdit && !busy, sent is not null);
        if (sent is { } value) Assert.Equal(("Hotel de prueba", "reservas@example.test", "reservas"), value);
    }

    [Theory]
    [InlineData("correo-invalido", "reservas")]
    [InlineData("ok@example.test", "dos..puntos")]
    [InlineData("ok@example.test", "con espacio")]
    public async Task Invalid_sender_fields_never_reach_the_save_callback(string reply, string local)
    {
        await using var host = new Host();
        var called = false;
        await host.Render<PropertyEmailEditor>(new()
        {
            ["View"] = View(), ["CanEdit"] = true,
            ["OnSaveSender"] = EventCallback.Factory.Create<(string, string, string)>(this, _ => called = true)
        });
        var editor = host.Get<PropertyEmailEditor>();
        Set(editor, "_reply", reply); Set(editor, "_local", local);
        await host.Invoke(editor, "SaveSenderAsync");
        Assert.False(called);
    }

    [Theory]
    [InlineData(false, true, false, "hotel.example.test", false)]
    [InlineData(true, false, false, "hotel.example.test", false)]
    [InlineData(true, true, true, "hotel.example.test", false)]
    [InlineData(true, true, false, "persona@example.test", false)]
    [InlineData(true, true, false, "hotel.example.test", true)]
    public async Task Connecting_a_domain_requires_edit_access_provider_valid_input_and_no_pending_operation(bool edit, bool real, bool busy, string domain, bool expected)
    {
        await using var host = new Host();
        string? received = null;
        await host.Render<PropertyEmailEditor>(new()
        {
            ["View"] = View(real), ["CanEdit"] = edit, ["Busy"] = busy,
            ["OnConnect"] = EventCallback.Factory.Create<string>(this, value => received = value)
        });
        var editor = host.Get<PropertyEmailEditor>(); Set(editor, "_domain", domain);
        await host.Invoke(editor, "ConnectAsync");
        Assert.Equal(expected, received is not null);
    }

    [Fact]
    public async Task Domain_removal_requires_explicit_confirmation_and_read_only_views_have_no_save_buttons()
    {
        await using var host = new Host();
        var removed = false;
        var html = await host.Render<PropertyEmailEditor>(new()
        {
            ["View"] = View() with { CustomDomain = "hotel.example.test", DomainStatus = EmailDomainStatus.Pending },
            ["CanEdit"] = false, ["OnRemove"] = EventCallback.Factory.Create(this, () => removed = true)
        });
        Assert.DoesNotContain(">Guardar remitente</button>", html);
        Assert.DoesNotContain(">Quitar dominio</button>", html);
        Set(host.Get<PropertyEmailEditor>(), "_confirmRemoval", true);
        await host.Invoke(host.Get<PropertyEmailEditor>(), "RemoveAsync");
        Assert.False(removed);
        await host.Render<PropertyEmailEditor>(new()
        {
            ["View"] = View() with { CustomDomain = "hotel.example.test" }, ["CanEdit"] = true,
            ["OnRemove"] = EventCallback.Factory.Create(this, () => removed = true)
        });
        var editor = host.Get<PropertyEmailEditor>();
        await host.Invoke(editor, "RemoveAsync"); Assert.False(removed);
        Set(editor, "_confirmRemoval", true);
        await host.Invoke(editor, "RemoveAsync"); Assert.True(removed);
    }

    [Fact]
    public async Task Historical_price_based_doors_stay_automatic_and_readers_cannot_change_them()
    {
        await using var host = new Host();
        var id = Guid.NewGuid();
        var html = await host.Render<UnitCategoryDoors>(new() { ["Categories"] = new[] { new UnitCategoryRef(new(id, "Cabañas", AuraStay.Web.Common.Domain.CategoryTone.Blue, 0, [])) } });
        Assert.Contains("Según precio", html);
        Assert.DoesNotContain(">Guardar puerta</button>", html);
        var doors = host.Get<UnitCategoryDoors>();
        await host.Invoke(doors, "Choose", id, "Suite");
        var choices = (Dictionary<Guid, DoorStyle?>)doors.GetType().GetField("_choices", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(doors)!;
        Assert.Empty(choices);
    }

    [Fact]
    public async Task Door_editor_accepts_the_three_styles_and_can_return_to_price_based_without_saving_on_selection()
    {
        await using var host = new Host();
        var id = Guid.NewGuid(); var saved = false;
        await host.Render<UnitCategoryDoors>(new()
        {
            ["Categories"] = new[] { new UnitCategoryRef(new(id, "Suites", AuraStay.Web.Common.Domain.CategoryTone.Blue, 0, []), DoorStyle.Suite) }, ["CanEdit"] = true,
            ["OnSave"] = EventCallback.Factory.Create<(Guid, DoorStyle?)>(this, _ => saved = true)
        });
        var doors = host.Get<UnitCategoryDoors>();
        var choices = (Dictionary<Guid, DoorStyle?>)doors.GetType().GetField("_choices", BindingFlags.NonPublic | BindingFlags.Instance)!.GetValue(doors)!;
        foreach (var style in Enum.GetValues<DoorStyle>())
        {
            await host.Invoke(doors, "Choose", id, style.ToString()); Assert.Equal(style, choices[id]);
        }
        await host.Invoke(doors, "Choose", id, "garbage"); Assert.Equal(DoorStyle.Suite, choices[id]);
        await host.Invoke(doors, "Choose", id, ""); Assert.Null(choices[id]);
        Assert.False(saved);
    }

    private static void Set(object target, string name, object value) => target.GetType().GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)!.SetValue(target, value);

    private sealed class Host : IAsyncDisposable, IComponentActivator
    {
        private readonly ServiceProvider _services;
        private readonly HtmlRenderer _renderer;
        private readonly List<IComponent> _components = [];
        public Host()
        {
            _services = new ServiceCollection().AddLogging().AddSingleton<IComponentActivator>(this).BuildServiceProvider();
            _renderer = new(_services, _services.GetRequiredService<ILoggerFactory>());
        }
        public IComponent CreateInstance(Type type) { var instance = (IComponent)Activator.CreateInstance(type)!; _components.Add(instance); return instance; }
        public T Get<T>() where T : IComponent => _components.OfType<T>().Last();
        public Task Invoke(object component, string method, params object[] args) => _renderer.Dispatcher.InvokeAsync(async () =>
        {
            var result = component.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance)!.Invoke(component, args);
            if (result is Task task) await task;
        });
        public Task<string> Render<T>(Dictionary<string, object?> parameters) where T : IComponent => _renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode((await _renderer.RenderComponentAsync<T>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
        public async ValueTask DisposeAsync() { await _renderer.DisposeAsync(); await _services.DisposeAsync(); }
    }
}
