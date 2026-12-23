using System.Net;
using System.Text.RegularExpressions;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Restaurant.TableService;
using AuraStay.Web.Features.Restaurant.TableService.Models;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Restaurant;

public sealed class TipsWorkspaceTests
{
    private static readonly Guid Person = Guid.NewGuid();
    private static readonly DateTime Created = new(2026, 12, 11, 19, 0, 0, DateTimeKind.Utc);
    private static TipDay Day => new(new(2026, 12, 11), [new(Guid.NewGuid(), "CHK-123", "Camila", Created, Person, "Ana Ruiz", 900, 600)], [new(Guid.NewGuid(), Created, TipPayoutMethod.Equal, 300, Guid.NewGuid(), [new(Person, "Ana Ruiz", 300)])]);
    private static Dictionary<string, object?> Parameters() => new()
    {
        ["Day"] = Day, ["Staff"] = new StaffOption[] { new(Person, "Ana Ruiz", "Mesera", 2, 900) },
        ["Chosen"] = new HashSet<Guid> { Person }, ["CanPayout"] = true,
        ["ShareTotal"] = 1200m, ["AmountOf"] = (Func<Guid, decimal>)(_ => 1200m)
    };

    [Fact]
    public async Task Read_only_access_keeps_the_ledger_and_history_without_distribution_controls()
    {
        var parameters = Parameters(); parameters["CanPayout"] = false;
        var html = await Render(parameters);
        Assert.Contains("CHK-123", html);
        Assert.Contains("Ana Ruiz", html);
        Assert.Matches("kpi-card__number[^>]*>1,200<", html);
        Assert.Contains("Consulta de propinas", html);
        Assert.DoesNotContain("Registrar reparto", html);
        Assert.DoesNotContain("type=\"checkbox\"", html);
        Assert.DoesNotContain("Cómo se reparte", html);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1200, false)]
    [InlineData(1201, true)]
    public async Task The_payout_action_requires_a_positive_total_within_the_remaining_balance(int total, bool disabled)
    {
        var parameters = Parameters(); parameters["ShareTotal"] = (decimal)total;
        var html = await Render(parameters);
        var button = Regex.Match(html, "<button[^>]*>Registrar reparto[^<]*</button>").Value;
        Assert.NotEmpty(button);
        Assert.Equal(disabled, button.Contains("disabled"));
    }

    [Theory]
    [InlineData(TipPayoutMethod.Equal, false)]
    [InlineData(TipPayoutMethod.ByChecks, false)]
    [InlineData(TipPayoutMethod.Manual, true)]
    public async Task Only_manual_distribution_exposes_precise_amount_inputs(TipPayoutMethod method, bool input)
    {
        var parameters = Parameters(); parameters["Method"] = method;
        var html = await Render(parameters);
        Assert.Equal(input, html.Contains("type=\"number\""));
        Assert.Equal(input, html.Contains("Monto para Ana Ruiz"));
        Assert.Contains("Se entrega en efectivo", html);
    }

    [Fact]
    public async Task Empty_days_do_not_expose_payout_controls_or_invent_history()
    {
        var parameters = Parameters(); parameters["Day"] = new TipDay(new(2026, 12, 11), [], []);
        var html = await Render(parameters);
        Assert.Contains("Todavía no hay propinas este día", html);
        Assert.Contains("Ir a Servicio", html);
        Assert.DoesNotContain("Repartir al equipo", html);
        Assert.DoesNotContain("Lo que dejó cada cuenta", html);
        Assert.DoesNotContain("Repartos registrados", html);
        Assert.DoesNotContain("Registrar reparto", html);
        Assert.DoesNotContain("type=\"checkbox\"", html);
    }

    [Fact]
    public async Task A_payout_in_progress_disables_the_method_people_amount_and_submit_controls()
    {
        var parameters = Parameters(); parameters["Busy"] = true; parameters["Method"] = TipPayoutMethod.Manual;
        var html = await Render(parameters);
        var controls = Regex.Matches(html, "<(?:button|input)\\b[^>]*>");
        Assert.NotEmpty(controls);
        Assert.All(controls.Cast<Match>(), match => Assert.Contains("disabled", match.Value));
        Assert.Contains("Registrando…", html);
    }

    /// <summary>
    /// La parte de cada persona se dibuja contra el saldo por repartir, y el
    /// aviso del pie dice si el reparto queda corto, cuadra o se pasa.
    /// </summary>
    [Theory]
    [InlineData(600, "50", "short", "Quedan $600 sin repartir")]
    [InlineData(1200, "100", "even", "Sin saldo pendiente")]
    [InlineData(1500, "100", "over", "Pasa por $300")]
    public async Task The_share_bar_and_balance_chip_follow_the_remaining_balance(int total, string width, string state, string label)
    {
        var parameters = Parameters();
        parameters["ShareTotal"] = (decimal)total;
        parameters["AmountOf"] = (Func<Guid, decimal>)(_ => total);
        var html = await Render(parameters);
        Assert.Contains($"width: {width}%", html);
        Assert.Matches($"data-state=\"{state}\"[^>]*>{Regex.Escape(label)}<", html);
        Assert.Contains("Por repartir", html);
    }

    /// <summary>
    /// Un monto mal escrito queda marcado con su aviso y no deja registrar.
    /// </summary>
    [Fact]
    public async Task An_invalid_manual_amount_is_marked_and_blocks_the_payout()
    {
        var parameters = Parameters();
        parameters["Method"] = TipPayoutMethod.Manual;
        parameters["AmountErrors"] = new Dictionary<Guid, string> { [Person] = "Hasta dos decimales." };
        var html = await Render(parameters);
        Assert.Matches("<input[^>]*is-invalid[^>]*aria-invalid=\"true\"", html);
        Assert.Contains("Hasta dos decimales.", html);
        Assert.Contains("Corrige los montos marcados en rojo.", html);
        Assert.Contains("disabled", Regex.Match(html, "<button[^>]*>Registrar reparto[^<]*</button>").Value);
    }

    /// <summary>
    /// Antes de pulsar, la pantalla avisa si quien reparte no tiene caja abierta
    /// o si en su caja no alcanza el efectivo.
    /// </summary>
    [Theory]
    [InlineData(null, "No tienes tu caja abierta", true)]
    [InlineData(500, "No hay tanto efectivo en tu caja", false)]
    public async Task The_cash_register_is_checked_before_registering(int? cash, string warning, bool link)
    {
        var parameters = Parameters();
        parameters["CashChecked"] = true;
        parameters["CashOnHand"] = (decimal?)cash;
        var html = await Render(parameters);
        Assert.Contains(warning, html);
        Assert.Equal(link, html.Contains("Abrir mi caja"));
        Assert.Contains("disabled", Regex.Match(html, "<button[^>]*>Registrar reparto[^<]*</button>").Value);
    }

    /// <summary>Con caja abierta y efectivo de sobra no hay aviso.</summary>
    [Fact]
    public async Task Enough_cash_leaves_the_payout_available()
    {
        var parameters = Parameters();
        parameters["CashChecked"] = true;
        parameters["CashOnHand"] = (decimal?)5000m;
        var html = await Render(parameters);
        Assert.DoesNotContain("tips-warning", html);
        Assert.DoesNotContain("disabled", Regex.Match(html, "<button[^>]*>Registrar reparto[^<]*</button>").Value);
    }

    /// <summary>Quien está elegido sin monto queda dicho: no entra en el reparto.</summary>
    [Fact]
    public async Task A_chosen_person_without_amount_is_announced()
    {
        var other = Guid.NewGuid();
        var parameters = Parameters();
        parameters["Staff"] = new StaffOption[] { new(Person, "Ana Ruiz", "Mesera", 2, 900), new(other, "Luis Paz", "Mesero", 0, 0) };
        parameters["Chosen"] = new HashSet<Guid> { Person, other };
        parameters["AmountOf"] = (Func<Guid, decimal>)(id => id == Person ? 1200m : 0m);
        var html = await Render(parameters);
        Assert.Contains("Una persona elegida no tiene monto", html);
    }

    private static async Task<string> Render(Dictionary<string, object?> parameters)
    {
        using var services = new ServiceCollection().AddLogging().BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode((await renderer.RenderComponentAsync<TipsWorkspace>(ParameterView.FromDictionary(parameters))).ToHtmlString()));
    }
}
