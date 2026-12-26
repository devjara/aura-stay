using System.Text.RegularExpressions;
using AuraStay.Web.Common.Ui.Empty;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>Lo que se le dice a la persona cuando una acción falla.</summary>
public sealed class ActionFailuresTests
{
    /// <summary>Un motivo escrito por AuraStay se enseña tal cual, sin código.</summary>
    [Fact]
    public void A_reason_written_by_the_app_is_shown_as_is()
    {
        var error = Thrown(() => throw new InvalidOperationException("El PIN no coincide."));

        Assert.True(error.IsExplained());
        Assert.Equal("El PIN no coincide.", NullLogger.Instance.ReportAction(error));
    }

    /// <summary>El corte de la base y los errores de .NET salen con código, no con su texto en inglés.</summary>
    [Fact]
    public void A_technical_message_is_replaced_by_a_code()
    {
        var wrapped = Thrown(() => throw new InvalidOperationException("Likely due to a transient failure.", new TimeoutException()));
        var foreign = Thrown(() => Array.Empty<int>().First());
        var timeout = Thrown(() => throw new TimeoutException("Execution Timeout Expired."));

        Assert.All([wrapped, foreign, timeout], error =>
        {
            Assert.False(error.IsExplained());
            var text = NullLogger.Instance.ReportAction(error);
            Assert.StartsWith(ActionFailures.Unconfirmed, text);
            Assert.Matches("Código [0-9A-F]{4}-[0-9A-F]{2}\\.$", text);
            Assert.DoesNotContain(error.Message, text);
        });
    }

    /// <summary>
    /// Ninguna pantalla enseña el mensaje de un <c>InvalidOperationException</c> sin mirar de quién es, ni se calla un error sin registrarlo.
    /// </summary>
    [Fact]
    public void No_screen_shows_a_raw_message_or_drops_an_error()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder is not null && !Directory.Exists(Path.Combine(folder.FullName, "src", "AuraStay.Web")))
            folder = folder.Parent;
        var web = Path.Combine(folder!.FullName, "src", "AuraStay.Web");

        var offenders = new[] { "Features", "Components", "Common" }
            .SelectMany(part => Directory.EnumerateFiles(Path.Combine(web, part), "*.razor*", SearchOption.AllDirectories))
            .Where(file => file.EndsWith(".razor", StringComparison.Ordinal) || file.EndsWith(".razor.cs", StringComparison.Ordinal))
            .Where(file => Regex.IsMatch(File.ReadAllText(file), @"catch \(InvalidOperationException( \w+)?\)(?!\s*when)|catch \(Exception\)(?!\s*when)"))
            .Select(Path.GetFileName);

        Assert.Empty(offenders);
    }

    private static Exception Thrown(Action action) => Record.Exception(action)!;
}
