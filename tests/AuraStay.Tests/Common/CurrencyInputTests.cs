using System.Linq.Expressions;
using AuraStay.Web.Common.Ui.Forms;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using Xunit;

namespace AuraStay.Tests.Common;

public sealed class CurrencyInputTests
{
    [Theory]
    [InlineData("3500", "3500")]
    [InlineData("$3,500.00", "3500")]
    [InlineData("3,500.75", "3500.75")]
    [InlineData("0.50", "0.50")]
    public void Monetary_text_preserves_the_numeric_payment_amount(string text, string expected)
    {
        var input = new TestCurrencyInput();
        Assert.True(input.Parse(text, out var value));
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), value);
    }

    [Theory]
    [InlineData("")]
    [InlineData("3,5")]
    [InlineData("3.500,00")]
    [InlineData("3500.999")]
    [InlineData("1e3")]
    [InlineData("importe 3500")]
    [InlineData("-220")]
    [InlineData("-$220.00")]
    [InlineData("($220.00)")]
    [InlineData("−220")]
    public void Invalid_formats_are_rejected_instead_of_changing_the_amount(string text)
        => Assert.False(new TestCurrencyInput().Parse(text, out _));

    [Theory]
    [InlineData("MXN", "$3,500.75", "3500.75")]
    [InlineData("USD", "$3,500.75", "3500.75")]
    [InlineData("EUR", "3.500,75 €", "3500.75")]
    [InlineData("EUR", "3500,75", "3500.75")]
    [InlineData("EUR", "0,50", "0.50")]
    public void Property_currency_uses_its_own_decimal_and_group_separators(string currency, string text, string expected)
    {
        var input = new TestCurrencyInput().WithCurrency(currency);
        Assert.True(input.Parse(text, out var value));
        Assert.Equal(decimal.Parse(expected, System.Globalization.CultureInfo.InvariantCulture), value);
    }

    [Theory]
    [InlineData("EUR", "$3,500.75")]
    [InlineData("EUR", "3,500.75")]
    [InlineData("EUR", "3.500,999 €")]
    [InlineData("EUR", "-3.500,75 €")]
    [InlineData("EUR", "3.50,75 €")]
    [InlineData("USD", "3.500,75 €")]
    [InlineData("USD", "€3500")]
    public void A_foreign_format_does_not_silently_change_the_amount(string currency, string text)
        => Assert.False(new TestCurrencyInput().WithCurrency(currency).Parse(text, out _));

    [Theory]
    [InlineData("MXN", "$3,500.75")]
    [InlineData("USD", "$3,500.75")]
    [InlineData("EUR", "3.500,75 €")]
    public void Displayed_amount_has_the_property_symbol_and_two_decimal_places(string currency, string expected)
    {
        var input = new TestCurrencyInput().WithCurrency(currency);
        var formatted = input.Format(3500.75m);
        Assert.Equal(expected, formatted.Replace('\u00a0', ' '));
        Assert.True(input.Parse(formatted, out var parsed));
        Assert.Equal(3500.75m, parsed);
    }

    [Theory]
    [InlineData("MXN", "$3,500.00", "$3,500.75", "3500.999")]
    [InlineData("USD", "$3,500.00", "$3,500.75", "3500.999")]
    [InlineData("EUR", "3.500,00 €", "3.500,75 €", "3500,999")]
    public async Task Committing_an_amount_formats_it_and_preserves_cents_on_repeated_edits(string currency, string whole, string cents, string invalid)
    {
        await using var services = new ServiceCollection().AddLogging().AddSingleton<IJSRuntime, NoBrowserJs>().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var amount = 100m;
        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<TestCurrencyInput>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = amount,
                ["Currency"] = currency,
                ["ValueChanged"] = EventCallback.Factory.Create<decimal>(new object(), value => amount = value),
                ["ValueExpression"] = (Expression<Func<decimal>>)(() => amount)
            }));
            var input = TestCurrencyInput.Current;
            string Html() => System.Net.WebUtility.HtmlDecode(root.ToHtmlString()).Replace('\u00a0', ' ');
            input.Commit("3500");
            Assert.Equal(3500m, amount);
            Assert.Contains(whole, Html());
            input.Commit(cents);
            Assert.Equal(3500.75m, amount);
            Assert.Contains(cents, Html());
            input.Commit(invalid);
            Assert.Equal(3500.75m, amount);
            Assert.Contains(invalid, Html());
        });
    }

    public sealed class TestCurrencyInput : CurrencyInput
    {
        public TestCurrencyInput WithCurrency(string currency) { Currency = currency; return this; }
        public static TestCurrencyInput Current { get; private set; } = null!;
        protected override void OnInitialized() { base.OnInitialized(); Current = this; }
        public bool Parse(string text, out decimal value) => TryParseValueFromString(text, out value, out _);
        public string Format(decimal value) => FormatValueAsString(value);
        public void Commit(string text) { CurrentValueAsString = text; StateHasChanged(); }
    }

    private sealed class NoBrowserJs : IJSRuntime
    {
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
            => ValueTask.FromException<TValue>(new InvalidOperationException("El render estático no ejecuta JavaScript."));
        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);
    }
}
