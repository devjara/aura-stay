using System.Net;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Ui.Empty;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>
/// El aviso que sale en todo el panel cuando algo no carga.
/// </summary>
public sealed class LoadErrorTests
{
    /// <summary>El código sirve para encontrar el error en el log: tiene que ser el mismo.</summary>
    [Fact]
    public void An_unknown_error_is_logged_with_the_code_on_screen()
    {
        var log = new RecordingLogger();
        var failure = log.ReportLoad(new TimeoutException("SQL Server no respondió"), "las categorías");

        Assert.Matches("^[0-9A-F]{4}-[0-9A-F]{2}$", failure.Code);
        Assert.Null(failure.Reason);
        var (level, text) = Assert.Single(log.Entries);
        Assert.Equal(LogLevel.Error, level);
        Assert.Contains(failure.Code!, text);
        Assert.Contains("las categorías", text);
    }

    /// <summary>Un motivo escrito por AuraStay explica más que un código.</summary>
    [Fact]
    public void A_reason_written_by_the_app_is_shown_as_is()
    {
        var failure = NullLogger.Instance.ReportLoad(Thrown(() => throw new InvalidOperationException("Elige una propiedad.")), "las metas");

        Assert.Null(failure.Code);
        Assert.Equal("Elige una propiedad.", failure.Reason);
    }

    /// <summary>EF envuelve los cortes de la base en el mismo tipo de excepción, con un texto técnico en inglés.</summary>
    [Fact]
    public void A_framework_message_never_reaches_the_screen()
    {
        var wrapped = Thrown(() => throw new InvalidOperationException("Likely due to a transient failure.", new TimeoutException()));
        var foreign = Thrown(() => Array.Empty<int>().First());

        Assert.All([wrapped, foreign], error =>
        {
            var failure = NullLogger.Instance.ReportLoad(error, "las metas");
            Assert.NotNull(failure.Code);
            Assert.Null(failure.Reason);
        });
    }

    /// <summary>Dice qué falló, tranquiliza y ofrece qué hacer.</summary>
    [Fact]
    public async Task The_page_size_shows_the_art_the_code_and_both_ways_out()
    {
        var html = await RenderAsync(new()
        {
            ["What"] = "las categorías", ["Size"] = EmptySize.Page, ["Failure"] = new LoadFailure("7F3A-12"),
            ["Home"] = true, ["OnRetry"] = EventCallback.Factory.Create(this, () => { })
        });

        Assert.Contains("No pudimos cargar las categorías", html);
        Assert.Contains("no se perdió", html);
        Assert.Contains("empty/unplugged.svg#art", html);
        Assert.Contains("7F3A-12", html);
        Assert.Matches("<button[^>]*>\\s*<i[^>]*></i>Reintentar", html);
        Assert.Matches("<a[^>]*href=\"/\"", html);
        Assert.Contains("role=\"alert\"", html);
    }

    /// <summary>Dentro de una ventana cabe un renglón: sin dibujo ni código.</summary>
    [Fact]
    public async Task The_line_size_stays_short()
    {
        var html = await RenderAsync(new() { ["What"] = "los horarios", ["Size"] = EmptySize.Line, ["Failure"] = new LoadFailure("7F3A-12") });

        Assert.DoesNotContain("unplugged", html);
        Assert.DoesNotContain("7F3A-12", html);
        Assert.DoesNotContain("<button", html);
    }

    /// <summary>Si reintentar no bastó, insistir con el mismo texto no ayuda.</summary>
    [Fact]
    public async Task A_second_failure_suggests_calling_the_administrator()
    {
        var html = await RenderAsync(new() { ["What"] = "las categorías", ["Again"] = true });

        Assert.Contains("Todavía no podemos cargar las categorías", html);
        Assert.Contains("avisa al administrador", html);
    }

    /// <summary>Una página sin interactividad no puede atender un botón: ahí se reintenta con un enlace.</summary>
    [Fact]
    public async Task A_static_page_retries_with_a_link()
    {
        var html = await RenderAsync(new() { ["RetryHref"] = "/menu/1", ["OnRetry"] = EventCallback.Factory.Create(this, () => { }) });

        Assert.Matches("<a[^>]*href=\"/menu/1\"", html);
        Assert.DoesNotContain("<button", html);
    }

    /// <summary>Todas las pantallas usan el mismo aviso, no uno hecho a mano.</summary>
    [Fact]
    public void Only_the_shared_notice_uses_the_failed_kind()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "src", "AuraStay.Web")))
            folder = folder.Parent;
        var web = Path.Combine(folder!.FullName, "src", "AuraStay.Web");
        var users = new[] { "Features", "Components", "Common" }
            .SelectMany(part => Directory.EnumerateFiles(Path.Combine(web, part), "*.razor", SearchOption.AllDirectories))
            .Where(file => Regex.IsMatch(File.ReadAllText(file), "Kind=\"EmptyKind\\.LoadFailed\""))
            .Select(Path.GetFileName);

        Assert.Equal(["LoadError.razor"], users);
    }

    private static Exception Thrown(Action action) => Record.Exception(action)!;

    private static async Task<string> RenderAsync(Dictionary<string, object?> parameters)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode(
            (await renderer.RenderComponentAsync<LoadError>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }

    private sealed class RecordingLogger : ILogger
    {
        public List<(LogLevel Level, string Text)> Entries { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Entries.Add((logLevel, formatter(state, exception)));
    }
}
