using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Hospitality.Properties;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace AuraStay.Tests.Bookings;

/// <summary>
/// La nomenclatura de los códigos de reserva: cómo se numeran y qué letras se admiten.
/// </summary>
public class BookingCodeFormatTests
{
    private static string Next(BookingCodeFormat format, params string[] existing) =>
        format.Code(2026, format.NextNumber(2026, existing));

    [Fact]
    public void The_next_code_continues_the_year_series() =>
        Assert.Equal("AUR-2026-0008", Next(BookingCodeFormat.Default, "AUR-2026-0007", "AUR-2026-0003", "AUR-2025-0099"));

    [Fact]
    public void With_no_codes_for_the_year_it_starts_at_one()
    {
        Assert.Equal("AUR-2026-0001", Next(BookingCodeFormat.Default));
        Assert.Equal("AUR-2026-0001", Next(BookingCodeFormat.Default, "AUR-2025-0500"));
    }

    /// <summary>
    /// Un código con otro formato cuenta como cero y no bloquea el alta siguiente.
    /// </summary>
    [Fact]
    public void An_imported_code_in_another_format_does_not_block_the_series() =>
        Assert.Equal("AUR-2026-0005", Next(BookingCodeFormat.Default, "AUR-2026-XYZ", "AUR-2026-0004"));

    [Fact]
    public void New_letters_start_their_own_series() =>
        Assert.Equal("CAB-2026-0001", Next(new("CAB", true), "AUR-2026-0167"));

    /// <summary>
    /// Sin año, los códigos con año de las mismas letras no cuentan; los que no lo llevan siguen la cuenta.
    /// </summary>
    [Fact]
    public void Without_year_the_series_ignores_the_yearly_codes()
    {
        Assert.Equal("AUR-0001", Next(new("AUR", false), "AUR-2026-0167"));
        Assert.Equal("AUR-0013", Next(new("AUR", false), "AUR-2026-0167", "AUR-0012"));
    }

    [Fact]
    public void The_longest_code_fits_the_column() =>
        Assert.True(new BookingCodeFormat("ABCDE", true).Code(2026, 99_999).Length <= 20);

    [Theory]
    [InlineData("A")]
    [InlineData("")]
    [InlineData(null)]
    [InlineData("ABCDEF")]
    [InlineData("cab")]
    [InlineData("CÑB")]
    [InlineData("C-B")]
    public void Letters_out_of_format_are_rejected(string? letters) =>
        Assert.Contains("2 a 5", BookingCodeFormat.Problem(letters));

    /// <summary>El aviso dice quién usa ya esas letras.</summary>
    [Theory]
    [InlineData("EQ", "equipaje")]
    [InlineData("SRV", "pedidos")]
    [InlineData("TAG", "etiquetas de equipaje")]
    public void Letters_used_by_the_system_are_rejected(string letters, string use) =>
        Assert.Contains(use, BookingCodeFormat.Problem(letters));

    [Theory]
    [InlineData("cañ", "CAN")]
    [InlineData(" c-a b1234", "CAB12")]
    [InlineData(null, "")]
    public void Typing_is_cleaned(string? raw, string expected) =>
        Assert.Equal(expected, BookingCodeFormat.Normalize(raw));

    [Theory]
    [InlineData("Aura Cabañas", "CAB")]
    [InlineData("Lodge 7", "LOD")]
    [InlineData("Casa EQ", "CAS")]
    [InlineData("¡¿!", "RES")]
    [InlineData("", "RES")]
    public void Letters_are_suggested_from_the_name(string name, string expected) =>
        Assert.Equal(expected, BookingCodeFormat.Suggest(name));

    [Fact]
    public void The_hint_only_announces_real_changes()
    {
        var hint = new BookingCodeHint();
        var changes = 0;
        hint.Changed += () => changes++;

        hint.Set(new("CAB", true));
        hint.Set(new("CAB", false));

        Assert.Equal("CAB-…", hint.Example);
        Assert.Equal(1, changes);
    }

    [Fact]
    public async Task The_fields_explain_letters_that_do_not_work()
    {
        var bad = await RenderFieldsAsync(new("SRV", true));
        var good = await RenderFieldsAsync(new("CAB", false));

        Assert.Contains("aria-invalid=\"true\"", bad);
        Assert.Contains("SRV ya la usa el sistema para pedidos", bad);
        Assert.Contains("aria-invalid=\"false\"", good);
        Assert.Contains("sin volver a empezar", good);
    }

    private static async Task<string> RenderFieldsAsync(BookingCodeFormat value)
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<Microsoft.Extensions.Logging.ILoggerFactory>());

        return System.Net.WebUtility.HtmlDecode(await renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<BookingCodeFields>(ParameterView.FromDictionary(
                new Dictionary<string, object?> { ["Value"] = value }))).ToHtmlString()));
    }
}
