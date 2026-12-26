using AuraStay.Web.Common.Security;
using AuraStay.Web.Common.Ui.Toasts;
using AuraStay.Web.Components.Layout;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Rendering;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// El límite que rodea cada página del panel: un error de la página se queda en ella, con un aviso para reintentar, y no se lleva el menú.
/// </summary>
public sealed class SectionErrorBoundaryTests
{
    /// <summary>
    /// Una página que falla al cargar enseña el aviso y deja el error en el log.
    /// </summary>
    [Fact]
    public async Task A_failing_page_shows_the_retry_notice_and_logs_the_error()
    {
        var log = new RecordingLoggerProvider();
        var html = await RenderAsync<FailingPage>(log, "Production");

        Assert.Contains("No pudimos mostrar «Reservas»", html);
        Assert.Contains("Reintentar", html);
        Assert.Contains("Ir al inicio", html);
        Assert.DoesNotContain("La base no respondió", html);
        Assert.Contains(log.Errors, e => e is InvalidOperationException { Message: "La base no respondió." });
    }

    /// <summary>
    /// En desarrollo el aviso dice qué falló, para no tener que ir al log.
    /// </summary>
    [Fact]
    public async Task In_development_the_notice_names_the_error()
    {
        var html = await RenderAsync<FailingPage>(new RecordingLoggerProvider(), "Development");

        Assert.Contains("InvalidOperationException: La base no respondió.", html);
    }

    /// <summary>
    /// Un cambio sin permiso no es una avería: sale el aviso con el motivo, sin pantalla de error ni registro.
    /// </summary>
    [Fact]
    public async Task A_denied_change_only_shows_a_toast()
    {
        var log = new RecordingLoggerProvider();
        using var toasts = new ToastService(TimeProvider.System);

        var html = await RenderAsync<SectionErrorBoundary, DeniedPage>(log, "Production", toasts);

        Assert.DoesNotContain("No pudimos mostrar", html);
        Assert.Equal(EditDeniedException.Text, Assert.Single(toasts.Items).Text);
        Assert.Empty(log.Errors);
    }

    /// <summary>
    /// Una página sana se pinta tal cual, sin rastro del aviso.
    /// </summary>
    [Fact]
    public async Task A_healthy_page_renders_untouched()
    {
        var html = await RenderAsync<HealthyPage>(new RecordingLoggerProvider(), "Production");

        Assert.Contains("Reservas del día", html);
        Assert.DoesNotContain("No pudimos mostrar", html);
    }

    /// <summary>
    /// En el portal el huésped ve un aviso propio, sin hablar de secciones ni de administradores, y el error queda en el log.
    /// </summary>
    [Fact]
    public async Task A_failing_guest_page_shows_the_guest_notice()
    {
        var log = new RecordingLoggerProvider();
        var html = await RenderAsync<GuestErrorBoundary, FailingPage>(log, "Production");

        Assert.Contains("Algo no cargó bien", html);
        Assert.Contains("Reintentar", html);
        Assert.Contains("href=\"https://localhost/menu/1\"", html);
        Assert.DoesNotContain("código", html);
        Assert.DoesNotContain("Ir al inicio", html);
        Assert.DoesNotContain("administrador", html);
        Assert.DoesNotContain("La base no respondió", html);
        Assert.Contains(log.Errors, e => e is InvalidOperationException);
    }

    private static Task<string> RenderAsync<TPage>(RecordingLoggerProvider log, string environment) where TPage : IComponent =>
        RenderAsync<SectionErrorBoundary, TPage>(log, environment);

    private static async Task<string> RenderAsync<TBoundary, TPage>(RecordingLoggerProvider log, string environment, ToastService? toasts = null)
        where TBoundary : IComponent where TPage : IComponent
    {
        var services = new ServiceCollection()
            .AddLogging(b => b.AddProvider(log))
            .AddSingleton<IHostEnvironment>(new Environment(environment))
            .AddSingleton<NavigationManager>(new Navigation())
            .AddSingleton(toasts ?? new ToastService(TimeProvider.System))
            .BuildServiceProvider();

        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var parameters = new Dictionary<string, object?>
            {
                ["ChildContent"] = (RenderFragment)(b => { b.OpenComponent<TPage>(0); b.CloseComponent(); })
            };
            if (typeof(TBoundary) == typeof(SectionErrorBoundary))
                (parameters["Name"], parameters["Home"]) = ("Reservas", true);
            var root = await renderer.RenderComponentAsync<TBoundary>(ParameterView.FromDictionary(parameters));
            return System.Net.WebUtility.HtmlDecode(root.ToHtmlString());
        });
    }

    /// <summary>Una página que no consigue cargar sus datos.</summary>
    private sealed class FailingPage : ComponentBase
    {
        protected override void OnInitialized() => throw new InvalidOperationException("La base no respondió.");
    }

    /// <summary>Una página donde se intenta un cambio sin permiso.</summary>
    private sealed class DeniedPage : ComponentBase
    {
        protected override void OnInitialized() => throw new EditDeniedException();
    }

    /// <summary>Una página que carga bien.</summary>
    private sealed class HealthyPage : ComponentBase
    {
        protected override void BuildRenderTree(RenderTreeBuilder builder) => builder.AddContent(0, "Reservas del día");
    }

    private sealed class Navigation : NavigationManager
    {
        public Navigation() => Initialize("https://localhost/", "https://localhost/menu/1");
    }

    private sealed class Environment(string name) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = name;
        public string ApplicationName { get; set; } = "AuraStay.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    /// <summary>Guarda las excepciones que llegan al log como error.</summary>
    private sealed class RecordingLoggerProvider : ILoggerProvider
    {
        public List<Exception> Errors { get; } = [];

        public ILogger CreateLogger(string categoryName) => new Recorder(this);

        public void Dispose() { }

        private sealed class Recorder(RecordingLoggerProvider owner) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
            {
                if (logLevel >= LogLevel.Error && exception is not null)
                    lock (owner.Errors) owner.Errors.Add(exception);
            }
        }
    }
}
