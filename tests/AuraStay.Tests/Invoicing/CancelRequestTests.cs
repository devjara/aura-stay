using System.Net;
using System.Security.Cryptography.X509Certificates;
using System.Security.Cryptography.Xml;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>La solicitud firmada y lo que contestan SW y el SAT, con respuestas inventadas.</summary>
public sealed class CancelRequestTests
{
    private const string Folio = "0FEAD468-FF52-49A0-A389-E457C793F462";
    private static readonly DateTime Now = new(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc);

    /// <summary>La firma la comprueba .NET, no el código que la hizo. También con un RFC que lleva «&amp;».</summary>
    [Theory]
    [InlineData("EKU9003173C9", CancelReason.Replaced, "01", true)]
    [InlineData("EKU9003173C9", CancelReason.Duplicate, "02", false)]
    [InlineData("A&A900317AB1", CancelReason.NotDone, "03", false)]
    [InlineData("EKU9003173C9", CancelReason.SplitFromGlobal, "04", false)]
    public void The_request_is_signed_and_names_its_reason(string taxId, CancelReason reason, string code, bool namesOther)
    {
        var (certificate, key, password) = TestSeal.Create(taxId);
        var signed = new MexicoInvoicing().Cancel!.Request(new CancelOrder(taxId, Folio, reason, new DateTime(2027, 1, 1, 12, 0, 0), "OTRO-FOLIO"), certificate, key, password, Now);

        var file = new XmlDocument { PreserveWhitespace = true };
        file.LoadXml(signed.Text!);
        var signature = new SignedXml(file);
        signature.LoadXml((XmlElement)file.GetElementsByTagName("Signature")[0]!);
        using var seal = X509CertificateLoader.LoadCertificate(certificate);
        Assert.True(signature.CheckSignature(seal.GetRSAPublicKey()!));

        var root = XElement.Parse(signed.Text!);
        var folio = root.Descendants().Single(e => e.Name.LocalName == "Folio");
        Assert.Equal(("http://cancelacfd.sat.gob.mx", taxId, "2027-01-01T12:00:00"), (root.Name.NamespaceName, (string?)root.Attribute("RfcEmisor"), (string?)root.Attribute("Fecha")));
        Assert.Equal((Folio, code, namesOther ? "OTRO-FOLIO" : ""), ((string?)folio.Attribute("UUID"), (string?)folio.Attribute("Motivo"), (string?)folio.Attribute("FolioSustitucion")));
    }

    [Fact]
    public void Nothing_is_signed_with_a_seal_from_someone_else()
    {
        var (certificate, key, password) = TestSeal.Create("EKU9003173C9");
        var signed = new MexicoInvoicing().Cancel!.Request(new CancelOrder("URE180429TM6", Folio, CancelReason.Duplicate, Now), certificate, key, password, Now);

        Assert.Equal((null, "SealOtherTaxId"), (signed.Text, signed.Problem));
    }

    /// <summary>Tres días hábiles, sin fines de semana ni los días que descarta el Código Fiscal.</summary>
    [Theory]
    [InlineData("2027-01-07", "2027-01-12")]
    [InlineData("2027-01-29", "2027-02-04")]
    [InlineData("2027-12-23", "2027-12-28")]
    [InlineData("2027-09-15", "2027-09-21")]
    public void The_customer_has_three_working_days(string asked, string until) => Assert.Equal(DateOnly.Parse(until), new MexicoInvoicing().Cancel!.AnswerBy(DateOnly.Parse(asked)));

    [Fact]
    public async Task A_received_request_brings_its_receipt()
    {
        var server = new Server(HttpStatusCode.OK, $$$$"""{"data":{"acuse":"<Acuse/>","uuid":{"{{{{Folio}}}}":{"code":"201","message":"Recibida"}}},"status":"success"}""");

        Assert.Equal(new CancelReply(CancelOutcome.Received, "<Acuse/>", "201 - Recibida"), await server.Provider().CancelAsync("<a/>"));
        var (url, _, body) = Assert.Single(server.Sent);
        Assert.Equal("https://services.test.sw.com.mx/cfdi33/cancel/xml/v2", url);
        Assert.Contains("<a/>", body);
    }

    /// <summary>202 es que ya estaba pedida, y 205 que el SAT todavía no la ve: ninguna es un rechazo.</summary>
    [Theory]
    [InlineData(HttpStatusCode.OK, """{"data":{"acuse":"x","uuid":{"F":"202"}}}""", CancelOutcome.Received)]
    [InlineData(HttpStatusCode.OK, """{"data":{"uuid":{"F":{"code":"205","message":"No existe"}}}}""", CancelOutcome.Unavailable)]
    [InlineData(HttpStatusCode.OK, """{"data":{"uuid":{"F":{"code":"203","message":"Ajena"}}}}""", CancelOutcome.Rejected)]
    [InlineData(HttpStatusCode.BadRequest, """{"message":"CACFDI33","messageDetail":"CA305 - Certificado","data":null}""", CancelOutcome.Rejected)]
    [InlineData(HttpStatusCode.BadRequest, "<html>", CancelOutcome.Unavailable)]
    [InlineData(HttpStatusCode.OK, """{"data":{"uuid":{}}}""", CancelOutcome.Unavailable)]
    [InlineData(HttpStatusCode.InternalServerError, """{"message":"x"}""", CancelOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Unauthorized, """{"message":"x"}""", CancelOutcome.Unavailable)]
    [InlineData(null, "", CancelOutcome.Unavailable)]
    public async Task Only_a_clear_reason_is_a_rejection(HttpStatusCode? status, string body, CancelOutcome outcome) => Assert.Equal(outcome, (await new Server(status, body).Provider().CancelAsync("<a/>")).Outcome);

    [Theory]
    [InlineData("Vigente", "Cancelable con aceptación", "", true, false, CancelPath.NeedsCustomer, CancelProgress.None)]
    [InlineData("Vigente", "Cancelable sin aceptación", "En proceso", true, false, CancelPath.AtOnce, CancelProgress.InProcess)]
    [InlineData("Vigente", "Cancelable con aceptación", "Solicitud rechazada", true, false, CancelPath.NeedsCustomer, CancelProgress.Refused)]
    [InlineData("Vigente", "No cancelable", "Plazo vencido", true, false, CancelPath.NotAllowed, CancelProgress.Expired)]
    [InlineData("Cancelado", "", "Cancelado sin aceptación", true, true, CancelPath.Unknown, CancelProgress.None)]
    [InlineData("No encontrado", "", "", false, false, CancelPath.Unknown, CancelProgress.None)]
    public async Task The_answer_of_the_tax_office_is_read(string state, string path, string progress, bool found, bool cancelled, CancelPath expected, CancelProgress step)
    {
        var server = new Server(HttpStatusCode.OK, $"""<s:Envelope xmlns:s="s"><s:Body><r xmlns:a="a"><a:EsCancelable>{path}</a:EsCancelable><a:Estado>{state}</a:Estado><a:EstatusCancelacion>{progress}</a:EstatusCancelacion></r></s:Body></s:Envelope>""");

        Assert.Equal(new FiscalStatus(found, cancelled, expected, step), await server.Provider().StatusAsync("?re=A&B"));
        var (url, authorization, body) = Assert.Single(server.Sent);
        Assert.Equal(("https://api.test.sw.com.mx/ConsultaCFDIService.svc", null), (url, authorization));
        Assert.Contains("?re=A&amp;B", body);
    }

    [Fact]
    public async Task An_unreadable_status_is_no_answer()
    {
        Assert.Null(await new Server(HttpStatusCode.OK, "<html").Provider().StatusAsync("?"));
        Assert.Null(await new Server(HttpStatusCode.BadGateway, "<a/>").Provider().StatusAsync("?"));
        Assert.Null(await new Server(null, "").Provider().StatusAsync("?"));
        Assert.StartsWith("https://consultaqr.facturaelectronica.sat.gob.mx/", new SwOptions { StampUrl = "https://services.sw.com.mx" }.StatusAddress);
    }

    [Fact]
    public void The_question_comes_from_the_stamped_file()
    {
        var facts = new MexicoInvoicing().Stamp!.Read(SatSchema.RealStamped());

        Assert.Equal($"?re=EKU9003173C9&rr=URE180429TM6&tt=5073.33&id={Folio}&fe={facts.IssuerSeal[^8..]}", new MexicoInvoicing().Cancel!.StatusQuery(SatSchema.RealStamped()));
    }

    private sealed class Server(HttpStatusCode? status, string body) : HttpMessageHandler, IHttpClientFactory
    {
        public List<(string Url, string? Authorization, string Body)> Sent { get; } = [];

        public SwStampingProvider Provider() => new(this, Options.Create(new SwOptions { Token = "aaa.bbb.ccc" }), NullLogger<SwStampingProvider>.Instance);

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sent.Add((request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(), await request.Content!.ReadAsStringAsync(cancellationToken)));
            return status is { } code ? new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8) } : throw new HttpRequestException("sin red");
        }
    }
}
