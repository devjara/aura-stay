using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Features.Hospitality.Opportunities.Services;

/// <summary>La conexión con el proveedor que lee los precios publicados en Google Hoteles.</summary>
public sealed class MarketPriceOptions
{
    public const string Section = "MarketPrices";

    /// <summary>La clave de SerpApi. Vacía, los precios se escriben a mano.</summary>
    public string ApiKey { get; set; } = "";

    public string BaseUrl { get; set; } = "https://serpapi.com/";

    public bool Enabled => !string.IsNullOrWhiteSpace(ApiKey);
}

/// <summary>Un alojamiento encontrado. <c>Token</c> lo identifica ante el proveedor.</summary>
public sealed record MarketMatch(string Token, string Name, string? Location);

/// <summary>El precio de una noche.</summary>
public sealed record NightPrice(DateOnly Night, decimal Price);

/// <summary>El proveedor no pudo contestar a nadie: clave, cupo o conexión.</summary>
public sealed class MarketPriceException(string message) : Exception(message);

/// <summary>De dónde salen los precios de la zona.</summary>
public interface IMarketPriceSource
{
    bool IsEnabled { get; }
    Task<IReadOnlyList<MarketMatch>> SearchAsync(string text, string currency, CancellationToken ct = default);
    Task<IReadOnlyList<NightPrice>> PricesAsync(string token, DateOnly from, DateOnly to, string currency, CancellationToken ct = default);
}

/// <summary>SerpApi por HTTP: busca alojamientos y lee su calendario de precios.</summary>
public sealed class MarketPriceClient(IHttpClientFactory factory, IOptions<MarketPriceOptions> options, ILogger<MarketPriceClient> log) : IMarketPriceSource
{
    public const string ClientName = "market-prices";
    public const int MaxMatches = 6;
    public const int MaxTokenLength = 300;

    public bool IsEnabled => options.Value.Enabled;

    public async Task<IReadOnlyList<MarketMatch>> SearchAsync(string text, string currency, CancellationToken ct = default)
    {
        using var body = await GetAsync($"engine=google_hotels_autocomplete&q={Uri.EscapeDataString(text)}{Locale(currency)}", ct);

        return body is null ? [] : [.. Items(body, "suggestions")
            .Select(s => new MarketMatch(Text(s, "property_token") ?? "", Text(s, "value") ?? "", Text(s, "location")))
            .Where(m => m.Token.Length is > 0 and <= MaxTokenLength && m.Name.Length > 0)
            .DistinctBy(m => m.Token)
            .Take(MaxMatches)];
    }

    public async Task<IReadOnlyList<NightPrice>> PricesAsync(string token, DateOnly from, DateOnly to, string currency, CancellationToken ct = default)
    {
        using var body = await GetAsync($"engine=google_hotels_price_calendar&property_token={Uri.EscapeDataString(token)}"
            + $"&start_date={from:yyyy-MM-dd}&end_date={to:yyyy-MM-dd}{Locale(currency)}", ct);
        var nights = new List<NightPrice>();

        if (body is null)
            return nights;

        foreach (var item in Items(body, "prices"))
        {
            var price = Amount(item, "extracted_before_taxes_fees") ?? Amount(item, "extracted_display_price");

            if (Text(item, "currency") == currency && price is > 0m
                && DateOnly.TryParseExact(Text(item, "date"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var night))
                nights.Add(new NightPrice(night, price.Value));
        }

        return nights;
    }

    private static string Locale(string currency) =>
        $"&hl=es&currency={Uri.EscapeDataString(currency)}{(currency == "MXN" ? "&gl=mx" : "")}";

    /// <summary>La respuesta, o <c>null</c> si el proveedor no tiene nada de lo que se pidió.</summary>
    private async Task<JsonDocument?> GetAsync(string query, CancellationToken ct)
    {
        if (!IsEnabled)
            throw new MarketPriceException("La lectura automática de precios no está configurada.");

        try
        {
            using var response = await factory.CreateClient(ClientName).GetAsync($"search?{query}&api_key={Uri.EscapeDataString(options.Value.ApiKey.Trim())}", ct);

            if (response.IsSuccessStatusCode)
                return JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));

            log.LogWarning("El proveedor de precios respondió {Status}.", (int)response.StatusCode);

            return response.StatusCode switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden => throw new MarketPriceException("El proveedor de precios rechazó la clave."),
                HttpStatusCode.TooManyRequests => throw new MarketPriceException("Se acabaron las consultas de precios por ahora."),
                >= HttpStatusCode.InternalServerError => throw new MarketPriceException("El proveedor de precios no está disponible. Inténtalo más tarde."),
                _ => null
            };
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException || ex is OperationCanceledException && !ct.IsCancellationRequested)
        {
            throw new MarketPriceException("No hubo respuesta del proveedor de precios. Inténtalo más tarde.");
        }
    }

    private static IEnumerable<JsonElement> Items(JsonDocument body, string name) =>
        body.RootElement.ValueKind == JsonValueKind.Object && body.RootElement.TryGetProperty(name, out var list) && list.ValueKind == JsonValueKind.Array
            ? list.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.Object)
            : [];

    private static string? Text(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;

    private static decimal? Amount(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var amount) ? amount : null;
}
