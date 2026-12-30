using System.ComponentModel.DataAnnotations;
using AuraStay.Web.Common.Ui.Forms;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Common;

/// <summary>Los colores y el botón apagado son iguales en todos los formularios.</summary>
public sealed class FormValidationTests
{
    [Fact]
    public void A_field_turns_red_only_after_it_was_visited()
    {
        var fields = new FieldState();
        Assert.Equal("form-control", fields.Css("name", "Falta", filled: false).Trim());
        fields.Touch("name");
        Assert.Contains("is-invalid", fields.Css("name", "Falta", filled: false));
        Assert.Contains("is-valid", fields.Css("name", null, filled: true));
        fields.Clear();
        Assert.DoesNotContain("is-invalid", fields.Css("name", "Falta", filled: false));
    }

    [Theory]
    [InlineData(null, false)]
    [InlineData("   ", false)]
    [InlineData("a", false)]
    [InlineData("ab", true)]
    [InlineData(" abcde ", true)]
    [InlineData("abcdef", false)]
    public void Text_checks_presence_and_length_without_outer_spaces(string? value, bool valid) =>
        Assert.Equal(valid, FieldRules.Text(value, "Falta", max: 5, min: 2) is null);

    [Theory]
    [InlineData(null, false)]
    [InlineData("0", false)]
    [InlineData("0.01", true)]
    [InlineData("10", true)]
    [InlineData("10.01", false)]
    [InlineData("1.005", false)]
    public void Number_checks_presence_range_and_decimals(string? value, bool valid)
    {
        decimal? number = value is null ? null : decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);
        Assert.Equal(valid, FieldRules.Number(number, 0.01m, 10m, "Falta") is null);
    }

    [Theory]
    [InlineData("", false)]
    [InlineData("a@b", false)]
    [InlineData("ana@hotel.com", true)]
    public void Email_needs_a_complete_address(string value, bool valid) =>
        Assert.Equal(valid, FieldRules.Email(value) is null);

    /// <summary>Un error que nadie explicó no se disfraza de campo mal escrito.</summary>
    [Fact]
    public void Only_explained_errors_become_a_field_message()
    {
        Assert.Null(FieldRules.Explain(() => { }));
        Assert.Equal("Escribe el nombre.", FieldRules.Explain(() => throw new InvalidOperationException("Escribe el nombre.")));
        Assert.Throws<NullReferenceException>(() => FieldRules.Explain(() => throw new NullReferenceException()));
    }

    [Fact]
    public void Edit_form_colors_follow_the_rules_of_the_model()
    {
        var model = new Sample();
        var form = new EditContext(model);
        form.SetFieldCssClassProvider(FieldColorProvider.Instance);
        var name = form.Field(nameof(Sample.Name));

        Assert.Equal("", form.FieldCssClass(name));
        model.Name = "Ana";
        Assert.Equal("is-valid", form.FieldCssClass(name));
        model.Note = "Algo";
        Assert.Equal("", form.FieldCssClass(form.Field(nameof(Sample.Note))));
        new ValidationMessageStore(form).Add(name, "Falta");
        Assert.Equal("is-invalid", form.FieldCssClass(name));
    }

    /// <summary>El botón se enciende al completar el dato y se vuelve a apagar si se borra.</summary>
    [Fact]
    public async Task The_save_button_follows_the_form()
    {
        await using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        var model = new Sample();
        var form = new EditContext(model);
        RenderFragment<string?> button = missing => builder =>
        {
            builder.OpenElement(0, "button");
            builder.AddAttribute(1, "disabled", missing is not null);
            builder.CloseElement();
        };

        await renderer.Dispatcher.InvokeAsync(async () =>
        {
            var root = await renderer.RenderComponentAsync<CascadingValue<EditContext>>(ParameterView.FromDictionary(new Dictionary<string, object?>
            {
                ["Value"] = form,
                ["ChildContent"] = (RenderFragment)(builder =>
                {
                    builder.OpenComponent<SubmitGate>(0);
                    builder.AddAttribute(1, "ChildContent", button);
                    builder.CloseComponent();
                })
            }));

            Assert.Contains("Escribe el nombre.", root.ToHtmlString());
            Assert.Contains("disabled", root.ToHtmlString());

            model.Name = "Ana";
            form.NotifyFieldChanged(form.Field(nameof(Sample.Name)));
            Assert.DoesNotContain("disabled", root.ToHtmlString());

            model.Name = "";
            form.NotifyFieldChanged(form.Field(nameof(Sample.Name)));
            Assert.Contains("disabled", root.ToHtmlString());
        });
    }

    private sealed class Sample
    {
        [Required(ErrorMessage = "Escribe el nombre.")]
        public string Name { get; set; } = "";

        public string Note { get; set; } = "";
    }
}
