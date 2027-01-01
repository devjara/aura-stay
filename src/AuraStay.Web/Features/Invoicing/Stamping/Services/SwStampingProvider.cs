using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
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

    /// <summary>Solo los servidores de producción timbran de verdad. Cualquier otro es de pruebas.</summary>
    public bool IsTest => !Uri.TryCreate(StampUrl, UriKind.Absolute, out var url) || !url.Host.Equals("services.sw.com.mx", StringComparison.OrdinalIgnoreCase);

    /// <summary>Si lo guardado tiene forma de token: tres partes y sin espacios.</summary>
    public bool Enabled => Token.Trim() is var token && !token.Any(char.IsWhiteSpace) && token.Split('.') is { Length: 3 } parts && parts.All(p => p.Length > 0);
}

/// <summary>SW sapien por HTTP.</summary>
public sealed partial class SwStampingProvider(IHttpClientFactory factory, IOptions<SwOptions> options, ILogger<SwStampingProvider> log) : IStampingProvider
{
    public const string ClientName = "sw-stamping";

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
            var outcome = status switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => StampOutcome.NotAuthorized,
                HttpStatusCode.BadRequest when message is not null => StampOutcome.Rejected,
                _ => StampOutcome.Unavailable
            };
            var code = message is null ? null : ProviderCode().Match(message) is { Success: true } match ? match.Value : null;
            log.LogWarning("SW no timbró la factura {Key}: {Status} {Code}.", key, (int?)status, code);
            return new StampReply(outcome, Code: code, Message: message, Detail: detail);
        }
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

    private static JsonElement? Child(JsonDocument? body, string name) =>
        body?.RootElement is { ValueKind: JsonValueKind.Object } root && root.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;

    private static string? Text(JsonElement? item, string name) =>
        item is { ValueKind: JsonValueKind.Object } found && found.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;

    private static int? Number(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : null;

    [GeneratedRegex(@"^[A-Z]{2,8}\d{2,6}")]
    private static partial Regex ProviderCode();
}
