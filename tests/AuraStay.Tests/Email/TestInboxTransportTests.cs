using System.Net;
using System.Text.Json;
using AuraStay.Web.Common.Email;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AuraStay.Tests.Email;

/// <summary>El buzón de pruebas contra un servidor falso, y cuándo se puede usar.</summary>
public sealed class TestInboxTransportTests
{
    private static readonly OutgoingEmail Mail = new(
        Guid.Parse("0199c0de-1111-7000-8000-000000000002"),
        "\"Cabañas Aura\" <aura@correo.aurastay.test>", "ana@example.com", "Ana Ruiz", "recepcion@aura.mx",
        "Asunto", "<p>Hola</p>", "Hola", "guest.confirmed");

    /// <summary>Manda el correo completo y lo marca con el prefijo del buzón.</summary>
    [Fact]
    public async Task Sending_posts_the_whole_mail_to_the_inbox()
    {
        var handler = new Handler(HttpStatusCode.OK);

        var result = await Transport(handler).SendAsync(Mail);

        Assert.Equal((true, $"{TestInboxTransport.IdPrefix}{Mail.Id:N}"), (result.Ok, result.ProviderMessageId));
        Assert.Equal("http://localhost:8025/api/v1/send", handler.Url);

        using var body = JsonDocument.Parse(handler.Body!);
        var root = body.RootElement;
        Assert.Equal("aura@correo.aurastay.test", root.GetProperty("From").GetProperty("Email").GetString());
        Assert.Equal("Cabañas Aura", root.GetProperty("From").GetProperty("Name").GetString());
        Assert.Equal("ana@example.com", root.GetProperty("To")[0].GetProperty("Email").GetString());
        Assert.Equal("recepcion@aura.mx", root.GetProperty("ReplyTo")[0].GetProperty("Email").GetString());
        Assert.Equal("<p>Hola</p>", root.GetProperty("HTML").GetString());
    }

    /// <summary>Un fallo pasajero se reintenta; un correo que el buzón no acepta, no.</summary>
    [Theory]
    [InlineData(HttpStatusCode.ServiceUnavailable, true)]
    [InlineData(HttpStatusCode.BadRequest, false)]
    public async Task Failures_say_whether_to_retry(HttpStatusCode status, bool retryable)
    {
        var result = await Transport(new Handler(status)).SendAsync(Mail);

        Assert.Equal((false, retryable), (result.Ok, result.Retryable));
    }

    /// <summary>Con Docker cerrado, el correo espera en la bandeja.</summary>
    [Fact]
    public async Task An_inbox_that_is_down_is_retried()
    {
        var result = await Transport(new Handler(null)).SendAsync(Mail);

        Assert.Equal((false, true), (result.Ok, result.Retryable));
    }

    /// <summary>Un remitente sin dominio no se reintenta: fallaría igual.</summary>
    [Fact]
    public async Task A_sender_without_a_domain_is_a_permanent_failure()
    {
        var handler = new Handler(HttpStatusCode.OK);

        var result = await Transport(handler).SendAsync(Mail with { From = "\"Aura\" <aura@>" });

        Assert.Equal((false, false), (result.Ok, result.Retryable));
        Assert.Null(handler.Url);
    }

    /// <summary>Los correos llevan enlaces de acceso: el buzón solo puede estar en la propia máquina, y la clave de Resend manda.</summary>
    [Theory]
    [InlineData("http://localhost:8025", null, true)]
    [InlineData("http://127.0.0.1:8025", null, true)]
    [InlineData("http://localhost:8025", "re_test", false)]
    [InlineData("https://buzon.example.com", null, false)]
    [InlineData("ftp://localhost", null, false)]
    [InlineData("", null, false)]
    [InlineData(null, null, false)]
    public void The_inbox_is_only_used_locally_and_without_a_key(string? url, string? key, bool usable) =>
        Assert.Equal(usable, new EmailOptions { TestInboxUrl = url, ResendApiKey = key }.TestInbox is not null);

    private static TestInboxTransport Transport(Handler handler) =>
        new(new Factory(handler), Options.Create(new EmailOptions { TestInboxUrl = "http://localhost:8025" }), NullLogger<TestInboxTransport>.Instance);

    private sealed class Factory(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false);
    }

    private sealed class Handler(HttpStatusCode? status) : HttpMessageHandler
    {
        public string? Url { get; private set; }
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (status is not { } code)
                throw new HttpRequestException("Conexión rechazada");

            Url = request.RequestUri!.ToString();
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(code) { Content = new StringContent("{\"ID\":\"x\"}") };
        }
    }
}
