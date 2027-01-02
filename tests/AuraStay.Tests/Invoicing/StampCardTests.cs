using System.Net;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Countries;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Invoicing.Invoices;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Services;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>La tarjeta del timbre, pintada sin base de datos ni proveedor.</summary>
public sealed class StampCardTests
{
    /// <summary>El régimen y el uso se corrigen juntos: cambiar uno puede dejar fuera al otro.</summary>
    [Theory]
    [InlineData("CFDI40158 - RegimenFiscalR")]
    [InlineData("CFDI40161 - UsoCFDI")]
    public async Task Regime_and_use_are_fixed_in_the_same_card(string reason)
    {
        var html = await RenderAsync(reason);

        Assert.Equal(2, html.Split("<select").Length - 1);
        Assert.Contains("Guardar y volver a timbrar", html);
        Assert.DoesNotContain("ti-refresh", html);
    }

    [Theory]
    [InlineData("CFDI40126 - LugarExpedicion", "/invoicing/settings\"")]
    [InlineData("304 - El CSD del Emisor ha sido revocado", "/invoicing/settings\"")]
    [InlineData("CFDI40179 - TasaOCuota", "/invoicing/settings?tab=taxes")]
    public async Task What_belongs_to_the_business_opens_its_settings(string reason, string link) => Assert.Contains($"href=\"{link}", await RenderAsync(reason));

    /// <summary>Repetirla igual daría el mismo rechazo.</summary>
    [Theory]
    [InlineData("CFDI40166 - ValorUnitario", false)]
    [InlineData("CFDI40143 - Rfc", false)]
    [InlineData("304 - Revocado", true)]
    [InlineData("401 - 72 horas", true)]
    [InlineData("CFDI40119 - Total", true)]
    [InlineData("CFDI40999 - Error no clasificado.", true)]
    public async Task Sending_it_again_is_offered_only_when_it_can_help(string reason, bool offered) => Assert.Equal(offered, (await RenderAsync(reason)).Contains("ti-refresh"));

    /// <summary>Lo que no se sabe explicar, y lo que es nuestro, enseña de una vez lo que contestó el SAT.</summary>
    [Theory]
    [InlineData("CFDI40119 - Total", true)]
    [InlineData("CFDI40999 - Error no clasificado.", true)]
    [InlineData("CFDI40145 - Nombre", false)]
    public async Task The_official_answer_is_open_when_it_is_needed(string reason, bool open)
    {
        var html = await RenderAsync(reason);

        Assert.Equal(open, html.Contains("<details open"));
        Assert.Contains(reason, html);
    }

    [Fact]
    public async Task Without_stamps_left_the_service_is_not_called_down()
    {
        var html = await RenderAsync("S2000 - El saldo del cliente se ha agotado", StampState.Waiting);

        Assert.Contains("Se acabaron los timbres", html);
        Assert.DoesNotContain("no responde", html);
    }

    private static async Task<string> RenderAsync(string reason, StampState state = StampState.Rejected)
    {
        IInvoicingCountries countries = new InvoicingCountries(new MexicoInvoicing());
        var document = new InvoiceDocument("CFDI 4.0", new InvoiceRecipient("URE180429TM6", "UNIVERSIDAD ROBOTICA ESPAÑOLA", "601", "G03", "86991"), []);
        var invoice = new InvoiceView(Guid.CreateVersion7(), InvoiceStatus.Prepared, "Ana", "Reserva", "MXN", new DateTime(2027, 1, 2), null, document)
        {
            Country = "MX", CustomerKind = PartyKind.Company,
            Stamp = new StampView(state, new DateTime(2027, 1, 2)) { Reason = reason, Issue = countries.Find("MX")!.Stamp!.IssueOf(reason, null) }
        };

        await using var services = new ServiceCollection().AddLogging().AddSingleton(countries)
            .AddSingleton(new InvoiceStampingService(null!, null!, countries, null!, null!, null!, TimeProvider.System)).BuildServiceProvider();
        await using var renderer = new HtmlRenderer(services, services.GetRequiredService<ILoggerFactory>());
        return await renderer.Dispatcher.InvokeAsync(async () => WebUtility.HtmlDecode((await renderer.RenderComponentAsync<InvoiceStampCard>(ParameterView.FromDictionary(new Dictionary<string, object?>
        {
            ["Invoice"] = invoice,
            ["CanReplace"] = true
        }))).ToHtmlString()));
    }
}
