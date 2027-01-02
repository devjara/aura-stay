using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>La cuenta de SW sapien. De fábrica apunta al ambiente de pruebas.</summary>
public sealed class SwOptions
{
    public const string Section = "Invoicing:Sw";

    /// <summary>El token sin vencimiento de la cuenta. Va en los secretos, nunca en el repositorio.</summary>
    public string Token { get; set; } = "";

    public string StampUrl { get; set; } = "https://services.test.sw.com.mx/";
    public string AccountUrl { get; set; } = "https://api.test.sw.com.mx/";

    /// <summary>Dónde se pregunta por una factura. Vacía, el servicio del SAT, o su copia de pruebas si se timbra en pruebas.</summary>
    public string StatusUrl { get; set; } = "";

    public string StatusAddress => StatusUrl.Length > 0 ? StatusUrl
        : IsTest ? "https://api.test.sw.com.mx/ConsultaCFDIService.svc" : "https://consultaqr.facturaelectronica.sat.gob.mx/ConsultaCFDIService.svc";

    /// <summary>Solo los servidores de producción timbran de verdad. Cualquier otro es de pruebas.</summary>
    public bool IsTest => !Uri.TryCreate(StampUrl, UriKind.Absolute, out var url) || !url.Host.Equals("services.sw.com.mx", StringComparison.OrdinalIgnoreCase);

    /// <summary>Si lo guardado tiene forma de token: tres partes y sin espacios.</summary>
    public bool Enabled => Token.Trim() is var token && !token.Any(char.IsWhiteSpace) && token.Split('.') is { Length: 3 } parts && parts.All(p => p.Length > 0);
}

/// <summary>SW sapien por HTTP.</summary>
public sealed partial class SwStampingProvider(IHttpClientFactory factory, IOptions<SwOptions> options, ILogger<SwStampingProvider> log) : IStampingProvider
{
    public const string ClientName = "sw-stamping";
    private const string StatusAction = "http://tempuri.org/IConsultaCFDIService/Consulta";

    public bool IsEnabled => options.Value.Enabled;

    public bool IsTest => options.Value.IsTest;

    public async Task<StampReply> StampAsync(string signedFile, Guid key, CancellationToken ct = default)
    {
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(signedFile));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/xml");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{options.Value.StampUrl.TrimEnd('/')}/v4/cfdi33/stamp/v1")
        {
            Content = new MultipartFormDataContent { { file, "xml", "cfdi.xml" } }
        };
        request.Headers.Add("customid", key.ToString("N"));

        var (status, body) = await SendAsync(request, ct);
        using (body)
        {
            var data = Child(body, "data");
            if (data is { } found && Text(found, "tfd") is { Length: > 0 } stamp)
                return new StampReply(StampOutcome.Stamped, stamp);

            var (message, detail) = (Text(body?.RootElement, "message"), Text(body?.RootElement, "messageDetail"));
            var code = message is null ? null : ProviderCode().Match(message) is { Success: true } match ? match.Value : null;
            var outcome = status switch
            {
                _ when code is not null && AccountCode().IsMatch(code) => StampOutcome.NotAuthorized,
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => StampOutcome.NotAuthorized,
                HttpStatusCode.BadRequest when message is not null => StampOutcome.Rejected,
                _ => StampOutcome.Unavailable
            };
            log.LogWarning("SW no timbró la factura {Key}: {Status} {Code}.", key, (int?)status, code);
            return new StampReply(outcome, Code: code, Message: message, Detail: detail);
        }
    }

    public async Task<CancelReply> CancelAsync(string signedRequest, CancellationToken ct = default)
    {
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(signedRequest));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/xml");
        using var request = new HttpRequestMessage(HttpMethod.Post, $"{options.Value.StampUrl.TrimEnd('/')}/cfdi33/cancel/xml/v2")
        {
            Content = new MultipartFormDataContent { { file, "xml", "cancelacion.xml" } }
        };

        var (status, body) = await SendAsync(request, ct);
        using (body)
        {
            var data = Child(body, "data");
            var (code, said) = CodeOf(data);
            var message = code is null ? string.Join(' ', new[] { Text(body?.RootElement, "message"), Text(body?.RootElement, "messageDetail") }.Where(t => !string.IsNullOrEmpty(t))) : $"{code} - {said}".TrimEnd(' ', '-');
            var outcome = code switch
            {
                "201" or "202" => CancelOutcome.Received,
                "205" => CancelOutcome.Unavailable,
                not null => CancelOutcome.Rejected,
                _ => status == HttpStatusCode.BadRequest && message.Length > 0 ? CancelOutcome.Rejected : CancelOutcome.Unavailable
            };
            if (outcome != CancelOutcome.Received)
                log.LogWarning("SW no recibió una cancelación: {Status} {Code}.", (int?)status, code);
            return new CancelReply(outcome, outcome == CancelOutcome.Received ? Text(data, "acuse") : null, message.Length > 0 ? message : null);
        }
    }

    public async Task<FiscalStatus?> StatusAsync(string query, CancellationToken ct = default)
    {
        XNamespace soap = "http://schemas.xmlsoap.org/soap/envelope/", service = "http://tempuri.org/";
        var envelope = new XElement(soap + "Envelope", new XElement(soap + "Body", new XElement(service + "Consulta", new XElement(service + "expresionImpresa", query))));
        using var request = new HttpRequestMessage(HttpMethod.Post, options.Value.StatusAddress) { Content = new StringContent(envelope.ToString(SaveOptions.DisableFormatting), Encoding.UTF8, "text/xml") };
        request.Headers.Add("SOAPAction", StatusAction);

        try
        {
            using var response = await factory.CreateClient(ClientName).SendAsync(request, ct);
            if (!response.IsSuccessStatusCode)
                return null;
            var answer = XElement.Parse(await response.Content.ReadAsStringAsync(ct));
            string Of(string name) => answer.Descendants().FirstOrDefault(e => e.Name.LocalName == name)?.Value.Trim() ?? "";
            bool Says(string name, string text) => Of(name).Contains(text, StringComparison.OrdinalIgnoreCase);

            return Of("Estado").Length == 0 ? null : new FiscalStatus(!Says("Estado", "No encontrado"), Says("Estado", "Cancelado"),
                Says("EsCancelable", "No cancelable") ? CancelPath.NotAllowed : Says("EsCancelable", "sin acepta") ? CancelPath.AtOnce : Says("EsCancelable", "con acepta") ? CancelPath.NeedsCustomer : CancelPath.Unknown,
                Says("EstatusCancelacion", "En proceso") ? CancelProgress.InProcess : Says("EstatusCancelacion", "rechazada") ? CancelProgress.Refused : Says("EstatusCancelacion", "Plazo vencido") ? CancelProgress.Expired : CancelProgress.None);
        }
        catch (Exception ex) when (ex is HttpRequestException or XmlException || ex is OperationCanceledException && !ct.IsCancellationRequested) { return null; }
    }

    public async Task<StampBalance?> BalanceAsync(CancellationToken ct = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, $"{options.Value.AccountUrl.TrimEnd('/')}/management/v2/api/users/balance");
        var (status, body) = await SendAsync(request, ct);
        using (body)
        {
            if (status == HttpStatusCode.OK && Child(body, "data") is { } data && Number(data, "stampsBalance") is { } available)
                return new StampBalance(available, Number(data, "stampsUsed") ?? 0, data.TryGetProperty("isUnlimited", out var unlimited) && unlimited.ValueKind == JsonValueKind.True);
            log.LogWarning("SW no dio el saldo de timbres: {Status}.", (int?)status);
            return null;
        }
    }

    /// <summary>El estado y el cuerpo. Sin conexión, sin respuesta a tiempo o con una respuesta ilegible, van vacíos.</summary>
    private async Task<(HttpStatusCode? Status, JsonDocument? Body)> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        if (!IsEnabled)
            return (HttpStatusCode.Unauthorized, null);

        request.Headers.Authorization = new AuthenticationHeaderValue("bearer", options.Value.Token.Trim());
        HttpStatusCode? status = null;
        try
        {
            using var response = await factory.CreateClient(ClientName).SendAsync(request, ct);
            status = response.StatusCode;
            return (status, JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct)));
        }
        catch (JsonException) { return (status is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden ? status : null, null); }
        catch (Exception ex) when (ex is HttpRequestException || ex is OperationCanceledException && !ct.IsCancellationRequested) { return (null, null); }
    }

    /// <summary>La clave del SAT para el único folio que se mandó, con su explicación.</summary>
    private static (string? Code, string? Message) CodeOf(JsonElement? data)
    {
        if (data is not { } found || !found.TryGetProperty("uuid", out var folios) || folios.ValueKind != JsonValueKind.Object || folios.EnumerateObject().Select(f => (JsonElement?)f.Value).FirstOrDefault() is not { } answer)
            return (null, null);
        return answer.ValueKind == JsonValueKind.String ? (answer.GetString(), null) : (Text(answer, "code"), string.Join(' ', new[] { Text(answer, "message"), Text(answer, "description") }.Where(t => !string.IsNullOrEmpty(t))));
    }

    private static JsonElement? Child(JsonDocument? body, string name) =>
        body?.RootElement is { ValueKind: JsonValueKind.Object } root && root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;

    private static string? Text(JsonElement? item, string name) =>
        item is { ValueKind: JsonValueKind.Object } found && found.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;

    private static int? Number(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;

    [GeneratedRegex(@"^(?:[A-Z]{1,8}\d{2,6}|\d{3}\b)")]
    private static partial Regex ProviderCode();

    /// <summary>El problema es de la cuenta de timbrado, no de la factura: sin timbres o sin acceso.</summary>
    [GeneratedRegex(@"^(?:AU|S)\d")]
    private static partial Regex AccountCode();
}
