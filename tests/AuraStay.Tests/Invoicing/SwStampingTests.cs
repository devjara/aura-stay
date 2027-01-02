using System.Net;
using System.Text;
using System.Xml.Linq;
using AuraStay.Invoicing.Countries.Mexico;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AuraStay.Tests.Invoicing;

/// <summary>El envío a SW con respuestas inventadas. Ninguna prueba sale a internet ni gasta timbres.</summary>
public sealed class SwStampingTests
{
    private const string Token = "aaa.bbb.ccc";
    private static readonly Guid Key = Guid.Parse("0a1b2c3d-0000-0000-0000-000000000001");

    [Fact]
    public async Task A_signed_file_is_sent_once_with_its_key()
    {
        var server = new Server(HttpStatusCode.OK, """{"data":{"tfd":"<t/>"},"status":"success"}""");
        var reply = await server.Provider().StampAsync("<a/>", Key);

        Assert.Equal(new StampReply(StampOutcome.Stamped, "<t/>"), reply);
        var sent = Assert.Single(server.Sent);
        Assert.Equal(("https://services.test.sw.com.mx/v4/cfdi33/stamp/v1", $"bearer {Token}", Key.ToString("N")), (sent.Url, sent.Authorization, sent.CustomId));
        Assert.Contains("name=xml", sent.Body);
        Assert.Contains("<a/>", sent.Body);
    }

    /// <summary>Si el primer envío sí llegó, el repetido trae el mismo timbre y no es un error.</summary>
    [Fact]
    public async Task A_repeated_send_gives_back_the_existing_stamp()
    {
        var reply = await new Server(HttpStatusCode.BadRequest, """{"message":"CFDI3307 - Timbre duplicado.","data":{"tfd":"<t/>","cfdi":""},"status":"error"}""").Provider().StampAsync("<a/>", Key);

        Assert.Equal((StampOutcome.Stamped, "<t/>"), (reply.Outcome, reply.Stamp));
    }

    [Fact]
    public async Task A_rejection_keeps_the_code_and_the_reason()
    {
        var reply = await new Server(HttpStatusCode.BadRequest, """{"message":"CFDI40148 - Motivo","messageDetail":"Detalle","data":null,"status":"error"}""").Provider().StampAsync("<a/>", Key);

        Assert.Equal(new StampReply(StampOutcome.Rejected, null, "CFDI40148", "CFDI40148 - Motivo", "Detalle"), reply);
    }

    /// <summary>Lo que no es una respuesta clara se reintenta: la factura pudo haberse timbrado.</summary>
    [Theory]
    [InlineData(HttpStatusCode.InternalServerError, "{}", StampOutcome.Unavailable)]
    [InlineData(HttpStatusCode.TooManyRequests, """{"message":"Espera"}""", StampOutcome.Unavailable)]
    [InlineData(HttpStatusCode.BadGateway, "<html>", StampOutcome.Unavailable)]
    [InlineData(HttpStatusCode.OK, "{}", StampOutcome.Unavailable)]
    [InlineData(HttpStatusCode.BadRequest, "<html>", StampOutcome.Unavailable)]
    [InlineData(HttpStatusCode.Unauthorized, """{"message":"AU4000 - No fue posible validar el token."}""", StampOutcome.NotAuthorized)]
    [InlineData(HttpStatusCode.Unauthorized, "", StampOutcome.NotAuthorized)]
    [InlineData(null, "", StampOutcome.Unavailable)]
    public async Task An_unclear_answer_is_not_a_rejection(HttpStatusCode? status, string body, StampOutcome outcome) =>
        Assert.Equal(outcome, (await new Server(status, body).Provider().StampAsync("<a/>", Key)).Outcome);

    /// <summary>Pasó de verdad: en lugar del token se guardó el comando para guardarlo.</summary>
    [Theory]
    [InlineData("")]
    [InlineData("dotnet user-secrets set (Get-Clipboard -Raw).Trim() a.b")]
    [InlineData("aaa.bbb")]
    [InlineData("aaa..ccc")]
    public async Task Something_that_is_not_a_token_is_never_sent(string token)
    {
        var server = new Server(HttpStatusCode.OK, "{}");
        var provider = server.Provider(token);

        Assert.False(provider.IsEnabled);
        Assert.Equal(StampOutcome.NotAuthorized, (await provider.StampAsync("<a/>", Key)).Outcome);
        Assert.Null(await provider.BalanceAsync());
        Assert.Empty(server.Sent);
    }

    [Fact]
    public async Task The_balance_is_read()
    {
        var server = new Server(HttpStatusCode.OK, """{"data":{"stampsBalance":8,"stampsUsed":2,"stampsAssigned":10,"isUnlimited":false},"status":"success"}""");

        Assert.Equal(new StampBalance(8, 2, false), await server.Provider().BalanceAsync());
        Assert.Equal("https://api.test.sw.com.mx/management/v2/api/users/balance", server.Sent.Single().Url);
        Assert.Null(await new Server(HttpStatusCode.InternalServerError, "{}").Provider().BalanceAsync());
    }

    /// <summary>El timbre queda dentro de la factura sin tocar lo firmado, con impuesto de hospedaje o sin él.</summary>
    [Theory]
    [InlineData(3)]
    [InlineData(0)]
    public void The_stamp_goes_inside_its_own_invoice(int lodgingTax)
    {
        var (signed, seal) = Signed(lodgingTax);
        var stamped = new MexicoInvoicing().Stamp!.Attach(signed, Stamp(seal))!;
        var file = XDocument.Parse(stamped.Text).Root!;
        XNamespace cfdi = "http://www.sat.gob.mx/cfd/4";

        Assert.Equal(("5FB2822E-396D-4725-8521-CDC4BDD20CCF", new DateTime(2027, 1, 1, 12, 30, 0), "30001000000500003456", "sat"), (stamped.FiscalId, stamped.StampedAt, stamped.Serial, stamped.Signature));
        Assert.Equal(lodgingTax > 0 ? 2 : 1, file.Element(cfdi + "Complemento")!.Elements().Count());
        Assert.Equal(seal, (string?)file.Attribute("Sello"));
        Assert.Empty(SatSchema.ProblemsOf(stamped.Text));
    }

    /// <summary>Con un timbre verdadero del ambiente de pruebas, no uno inventado.</summary>
    [Fact]
    public void A_real_stamp_is_understood()
    {
        XNamespace tfd = "http://www.sat.gob.mx/TimbreFiscalDigital";
        var file = XElement.Parse(SatSchema.RealStamped());
        var stamp = file.Descendants(tfd + "TimbreFiscalDigital").Single();
        stamp.Remove();
        var stamped = new MexicoInvoicing().Stamp!.Attach(file.ToString(), stamp.ToString())!;

        Assert.Equal(("0FEAD468-FF52-49A0-A389-E457C793F462", new DateTime(2027, 1, 1, 13, 17, 52)), (stamped.FiscalId, stamped.StampedAt));
        Assert.Empty(SatSchema.ProblemsOf(SatSchema.RealStamped()));
        Assert.Empty(SatSchema.ProblemsOf(stamped.Text));
    }

    /// <summary>Lo impreso sale del archivo timbrado, y el enlace del QR lleva lo que pide el SAT.</summary>
    [Fact]
    public void The_printed_data_and_the_delivered_file_come_from_the_stamped_one()
    {
        var rules = new MexicoInvoicing().Stamp!;
        var facts = rules.Read(SatSchema.RealStamped());
        var tail = Uri.EscapeDataString(facts.IssuerSeal[^8..]);

        Assert.Equal($"https://verificacfdi.facturaelectronica.sat.gob.mx/default.aspx?id=0FEAD468-FF52-49A0-A389-E457C793F462&re=EKU9003173C9&rr=URE180429TM6&tt=5073.33&fe={tail}", facts.CheckUrl);
        Assert.StartsWith("||1.1|0fead468-ff52-49a0-a389-e457c793f462|2027-01-01T13:17:52|SPR190613I52|", facts.Original, StringComparison.OrdinalIgnoreCase);
        Assert.EndsWith("|30001000000500003456||", facts.Original);
        Assert.Equal((new DateTime(2027, 1, 1, 13, 14, 44), "30001000000500003416"), (facts.IssuedAt, facts.IssuerSerial));

        InvoiceExtra[] extras = [new("Orden", "OC-77")];
        var delivered = XElement.Parse(rules.Text(SatSchema.RealStamped(), extras));
        Assert.Equal("Addenda", delivered.Elements().Last().Name.LocalName);
        Assert.Equal(facts, rules.Read(delivered.ToString()));
        Assert.Contains(rules.Write(SatSchema.RealStamped(), extras), l => l.Open == "<tfd:TimbreFiscalDigital");
    }

    [Theory]
    [InlineData("El campo DomicilioFiscalReceptor del receptor, debe pertenecer al nombre", InvoiceField.PostalCode)]
    [InlineData("El campo Nombre del receptor, debe pertenecer al RFC", InvoiceField.Name)]
    [InlineData("La clave del campo RegimenFiscalReceptor", InvoiceField.Regime)]
    [InlineData("El Rfc del receptor no existe", InvoiceField.TaxId)]
    [InlineData("El campo Nombre del emisor", null)]
    [InlineData("", null)]
    public void A_rejection_points_at_the_customer_data_it_names(string reason, InvoiceField? field) => Assert.Equal(field, new MexicoInvoicing().Stamp!.FieldOf(reason));

    /// <summary>Solo el servidor de producción timbra de verdad.</summary>
    [Theory]
    [InlineData("https://services.test.sw.com.mx/", true)]
    [InlineData("https://services.sw.com.mx", false)]
    [InlineData("", true)]
    public void Anything_but_the_production_server_is_a_test(string url, bool isTest) => Assert.Equal(isTest, new SwOptions { StampUrl = url }.IsTest);

    [Fact]
    public void A_stamp_from_another_invoice_or_unreadable_is_refused()
    {
        var (signed, seal) = Signed(3);
        var rules = new MexicoInvoicing().Stamp!;

        Assert.Null(rules.Attach(signed, Stamp("otro")));
        Assert.Null(rules.Attach(signed, Stamp(seal).Replace("5fb2822e", "x")));
        Assert.Null(rules.Attach(signed, "<html>"));
    }

    private static (string Signed, string Seal) Signed(int lodgingTax)
    {
        var issuer = new InvoiceIssuer("EKU9003173C9", "Escuela Kemper Urgate", "601", "42501", new InvoiceRates(16m, lodgingTax));
        var (certificate, key, password) = TestSeal.Create("EKU9003173C9");
        var rules = new MexicoInvoicing();
        var file = rules.File!.ToSign(new InvoiceFileRequest(issuer, rules.File.Sample(issuer, "URE180429TM6", "Uni"), new DateTime(2027, 1, 1, 12, 0, 0)));
        var signed = rules.Seal!.Sign(file, certificate, key, password, new DateTime(2027, 1, 1, 18, 0, 0, DateTimeKind.Utc)).Text!;
        return (signed, (string)XElement.Parse(signed).Attribute("Sello")!);
    }

    private static string Stamp(string seal) => $"""
        <?xml version="1.0" encoding="utf-8"?><tfd:TimbreFiscalDigital xmlns:tfd="http://www.sat.gob.mx/TimbreFiscalDigital" Version="1.1" UUID="5fb2822e-396d-4725-8521-cdc4bdd20ccf" FechaTimbrado="2027-01-01T12:30:00" RfcProvCertif="SPR190613I52" SelloCFD="{seal}" NoCertificadoSAT="30001000000500003456" SelloSAT="sat" />
        """;

    private sealed record Call(string Url, string? Authorization, string? CustomId, string Body);

    private sealed class Server(HttpStatusCode? status, string body) : HttpMessageHandler, IHttpClientFactory
    {
        public List<Call> Sent { get; } = [];

        public SwStampingProvider Provider(string token = Token) => new(this, Options.Create(new SwOptions { Token = token }), NullLogger<SwStampingProvider>.Instance);

        public HttpClient CreateClient(string name) => new(this, disposeHandler: false);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Sent.Add(new Call(request.RequestUri!.ToString(), request.Headers.Authorization?.ToString(),
                request.Headers.TryGetValues("customid", out var ids) ? ids.Single() : null, request.Content is { } content ? await content.ReadAsStringAsync(cancellationToken) : ""));
            return status is { } code ? new HttpResponseMessage(code) { Content = new StringContent(body, Encoding.UTF8, "application/json") } : throw new HttpRequestException("sin red");
        }
    }
}
