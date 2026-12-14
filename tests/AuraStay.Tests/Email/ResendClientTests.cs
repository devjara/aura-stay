using System.Net;
using System.Text;
using System.Text.Json;
using AuraStay.Web.Common.Email;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AuraStay.Tests.Email;

/// <summary>
/// El cliente de Resend contra un servidor falso: qué manda y cómo lee cada respuesta.
/// </summary>
public sealed class ResendClientTests
{
    private static readonly OutgoingEmail Mail = new(
        Guid.Parse("0199c0de-1111-7000-8000-000000000001"),
        "\"Aura\" <aura@correo.aurastay.com>", "ana@example.com", "Ana Ruiz", "recepcion@aura.mx",
        "Asunto", "<p>Hola</p>", "Hola", "staff.invitation");

    /// <summary>Manda remitente, destinatario con nombre, respuesta, etiqueta y la clave de idempotencia.</summary>
    [Fact]
    public async Task Sending_posts_the_mail_and_reads_the_id()
    {
        var handler = new Handler(HttpStatusCode.OK, "{\"id\":\"re_123\"}");

        var result = await Client(handler).SendAsync(Mail);

        Assert.True(result.Ok);
        Assert.Equal("re_123", result.ProviderMessageId);
        Assert.Equal("https://api.resend.com/emails", handler.Request!.RequestUri!.ToString());
        Assert.Equal("Bearer re_test", handler.Request.Headers.Authorization!.ToString());
        Assert.Equal(Mail.Id.ToString("N"), handler.Request.Headers.GetValues("Idempotency-Key").Single());

        using var body = JsonDocument.Parse(handler.Body!);
        Assert.Equal("\"Ana Ruiz\" <ana@example.com>", body.RootElement.GetProperty("to")[0].GetString());
        Assert.Equal("recepcion@aura.mx", body.RootElement.GetProperty("reply_to").GetString());
        Assert.Equal("staff_invitation", body.RootElement.GetProperty("tags")[0].GetProperty("value").GetString());
    }

    /// <summary>Un 429 o un 5xx se reintenta; un 422 no, porque fallaría igual.</summary>
    [Theory]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.BadGateway, true)]
    [InlineData(HttpStatusCode.UnprocessableEntity, false)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    public async Task Failures_say_whether_to_retry(HttpStatusCode status, bool retryable)
    {
        var result = await Client(new Handler(status, "{\"message\":\"The domain is not verified\",\"name\":\"validation_error\"}")).SendAsync(Mail);

        Assert.False(result.Ok);
        Assert.Equal(retryable, result.Retryable);
        Assert.Equal("The domain is not verified", result.Error);
    }

    /// <summary>Al dar de alta un dominio se quedan sus registros DNS, prioridad incluida.</summary>
    [Fact]
    public async Task Creating_a_domain_maps_its_records()
    {
        var handler = new Handler(HttpStatusCode.Created, """
            {"id":"d_1","name":"aura.mx","status":"not_started","records":[
              {"record":"SPF","name":"send","type":"MX","ttl":"Auto","status":"not_started","value":"feedback-smtp.us-east-1.amazonses.com","priority":10},
              {"record":"DKIM","name":"resend._domainkey","type":"TXT","ttl":"Auto","status":"not_started","value":"p=MIGf"}]}
            """);

        var domain = await Client(handler).CreateAsync("aura.mx");

        Assert.Equal(("d_1", "not_started", 2), (domain.Id, domain.Status, domain.Records.Count));
        Assert.Equal(new DnsRecord("SPF", "MX", "send", "feedback-smtp.us-east-1.amazonses.com", "10", "not_started"), domain.Records[0]);
        Assert.Null(domain.Records[1].Priority);
        Assert.Contains("\"name\":\"aura.mx\"", handler.Body);
    }

    /// <summary>Sin clave, la gestión de dominios avisa en castellano en lugar de llamar.</summary>
    [Fact]
    public async Task Without_a_key_domains_explain_why()
    {
        var handler = new Handler(HttpStatusCode.OK, "{}");
        var ex = await Assert.ThrowsAsync<EmailProviderException>(() => Client(handler, key: null).CreateAsync("aura.mx"));

        Assert.Contains("no está configurado", ex.Message);
        Assert.Null(handler.Request);
    }

    private static ResendClient Client(Handler handler, string? key = "re_test") =>
        new(new Factory(handler), Options.Create(new EmailOptions { ResendApiKey = key }), NullLogger<ResendClient>.Instance);

    private sealed class Factory(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("https://api.resend.com/") };
    }

    private sealed class Handler(HttpStatusCode status, string response) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Body = request.Content is null ? null : await request.Content.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(response, Encoding.UTF8, "application/json") };
        }
    }
}
