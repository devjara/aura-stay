using System.Net;
using System.Text;
using AuraStay.Tests.Support;
using AuraStay.Tests.Support.Database;
using AuraStay.Tests.Support.Fixtures;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Opportunities.Models;
using AuraStay.Web.Features.Hospitality.Opportunities.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Xunit;

namespace AuraStay.Tests.Pricing;

/// <summary>Qué se pide al proveedor de precios y cómo se lee cada respuesta.</summary>
public sealed class MarketPriceClientTests
{
    /// <summary>Lo que llega sin identificador no se puede seguir, así que no se ofrece.</summary>
    [Fact]
    public async Task Searching_offers_only_places_that_can_be_followed()
    {
        var handler = new Handler(HttpStatusCode.OK, """
            {"suggestions":[{"value":"mazamitla"},{"value":"Cabañas Uno","location":"Mazamitla, Jalisco","property_token":"abc"},{"value":"Cabañas Uno","property_token":"abc"}]}
            """);

        var match = Assert.Single(await Client(handler).SearchAsync("cabañas & más", new(2034, 6, 9), "MXN"));

        Assert.Equal(new MarketMatch("abc", "Cabañas Uno", "Mazamitla, Jalisco"), match);
        Assert.Equal(2, handler.Asked.Count);
        Assert.Contains("engine=google_hotels_autocomplete&q=caba%C3%B1as%20%26%20m%C3%A1s&hl=es&currency=MXN&gl=mx&api_key=key", handler.Asked[0]);
    }

    /// <summary>Con el nombre de un pueblo no hay sugerencias, pero sí la lista de sus alojamientos.</summary>
    [Fact]
    public async Task Searching_a_town_lists_its_places()
    {
        var handler = new Handler(HttpStatusCode.OK, """
            {"properties":[{"name":"Cabañas Uno","property_token":"abc","rate_per_night":{"lowest":"$1,500"}},{"name":"Cabañas Dos","property_token":"def"},{"name":"Sin seguimiento"}]}
            """);

        var matches = await Client(handler).SearchAsync("cabañas mazamitla", new(2034, 6, 9), "MXN");

        Assert.Equal([new("abc", "Cabañas Uno", "$1,500 por noche"), new("def", "Cabañas Dos", null)], matches);
        Assert.Contains("check_in_date=2034-06-09&check_out_date=2034-06-10", handler.Asked[1]);
    }

    /// <summary>Si es uno solo, el proveedor puede contestar con su ficha en vez de una lista.</summary>
    [Fact]
    public async Task A_single_place_answer_is_understood()
    {
        var handler = new Handler(HttpStatusCode.OK, """{"name":"Cabañas Uno","property_token":"abc"}""");
        Assert.Equal("abc", Assert.Single(await Client(handler).SearchAsync("cabañas uno", new(2034, 6, 9), "MXN")).Token);
    }

    /// <summary>Las rentas vacacionales solo se piden cuando no hubo nada más, para no gastar consultas.</summary>
    [Fact]
    public async Task Vacation_rentals_are_the_last_resort()
    {
        var handler = new Handler(HttpStatusCode.OK, "{}");
        Assert.Empty(await Client(handler).SearchAsync("nada", new(2034, 6, 9), "MXN"));
        Assert.Equal([false, false, true], handler.Asked.Select(a => a.Contains("vacation_rentals=true")));
    }

    /// <summary>Se compara sin impuestos y solo en la moneda de la propiedad.</summary>
    [Fact]
    public async Task Prices_skip_other_currencies_and_incomplete_nights()
    {
        var handler = new Handler(HttpStatusCode.OK, """
            {"prices":[
              {"date":"2034-06-09","extracted_display_price":2320,"extracted_before_taxes_fees":2000,"currency":"MXN"},
              {"date":"2034-06-10","extracted_display_price":2100,"currency":"MXN"},
              {"date":"2034-06-11","extracted_display_price":110,"currency":"USD"},
              {"date":"2034-06-12","currency":"MXN"},
              {"date":"mañana","extracted_display_price":2100,"currency":"MXN"}]}
            """);

        var nights = await Client(handler).PricesAsync("abc", new(2034, 6, 5), new(2034, 7, 5), "MXN");

        Assert.Equal([new(new(2034, 6, 9), 2000m), new(new(2034, 6, 10), 2100m)], nights);
        Assert.Contains("start_date=2034-06-05&end_date=2034-07-05", handler.Request!.RequestUri!.Query);
    }

    /// <summary>Una clave mala o el cupo agotado frenan todo; un alojamiento desconocido, solo a ese.</summary>
    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, true)]
    [InlineData(HttpStatusCode.TooManyRequests, true)]
    [InlineData(HttpStatusCode.BadGateway, true)]
    [InlineData(HttpStatusCode.BadRequest, false)]
    public async Task Failures_stop_only_when_they_affect_everyone(HttpStatusCode status, bool stops)
    {
        var read = () => Client(new Handler(status, "{}")).PricesAsync("abc", new(2034, 6, 5), new(2034, 7, 5), "MXN");

        if (stops)
            await Assert.ThrowsAsync<MarketPriceException>(read);
        else
            Assert.Empty(await read());
    }

    /// <summary>Una respuesta que no se entiende es un fallo del proveedor, no de la pantalla.</summary>
    [Fact]
    public async Task Garbage_is_reported_as_a_provider_failure() =>
        await Assert.ThrowsAsync<MarketPriceException>(() => Client(new Handler(HttpStatusCode.OK, "<html>")).SearchAsync("uno", new(2034, 6, 9), "MXN"));

    private static MarketPriceClient Client(Handler handler) =>
        new(new Factory(handler), Options.Create(new MarketPriceOptions { ApiKey = "key" }), NullLogger<MarketPriceClient>.Instance);

    private sealed class Factory(Handler handler) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => new(handler, disposeHandler: false) { BaseAddress = new Uri("https://prices.test/") };
    }

    private sealed class Handler(HttpStatusCode status, string response) : HttpMessageHandler
    {
        public HttpRequestMessage? Request { get; private set; }
        public List<string> Asked { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Request = request;
            Asked.Add(request.RequestUri!.AbsoluteUri);
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent(response, Encoding.UTF8, "application/json") });
        }
    }
}

/// <summary>La lectura periódica contra SQL Server, con un proveedor falso y el reloj en 2034.</summary>
[Collection(SqlCollection.Name)]
public sealed class MarketPriceSqlTests(SqlTestDatabase database) : IAsyncLifetime
{
    private readonly FixedClock _clock = new(new DateTimeOffset(2034, 6, 5, 18, 0, 0, TimeSpan.Zero));
    private readonly FakeSource _source = new();

    public Task InitializeAsync() => ClearAsync();

    public Task DisposeAsync() => ClearAsync();

    /// <summary>Solo se leen los enlazados, cada tres días, y vale el precio de en medio del fin de semana.</summary>
    [Fact]
    public async Task Linked_competitors_are_read_every_three_days()
    {
        Assert.Null(await Store().SaveCompetitorsAsync([new("Enlazado", 1000m, "abc"), new("A mano", 1500m)]));
        Assert.Equal(0, await Market().RefreshDueAsync());
        Assert.Empty(_source.Asked);

        _clock.Now = _clock.Now.AddDays(MarketPriceService.RefreshDays);
        _source.Nights = [new(new(2034, 6, 9), 2000m), new(new(2034, 6, 10), 2200m), new(new(2034, 6, 16), 9000m), new(new(2034, 6, 13), 1m)];
        Assert.Equal(1, await Market().RefreshDueAsync());
        Assert.Equal(0, await Market().RefreshDueAsync());

        Assert.Equal(["abc"], _source.Asked);
        var prices = (await Store().LoadAsync())!.Market.Competitors.ToDictionary(c => c.Name);
        Assert.Equal((2200m, _clock.Now.UtcDateTime), (prices["Enlazado"].Price, prices["Enlazado"].SeenAtUtc));
        Assert.Equal(1500m, prices["A mano"].Price);
    }

    /// <summary>Sin precio publicado se conserva el último con su fecha, y no se insiste cada hora.</summary>
    [Fact]
    public async Task A_missing_price_keeps_the_last_one_and_its_date()
    {
        await Store().SaveCompetitorsAsync([new("Enlazado", 1000m, "abc")]);
        var seen = _clock.Now.UtcDateTime;
        _clock.Now = _clock.Now.AddDays(MarketPriceService.RefreshDays);

        Assert.Equal(0, await Market().RefreshDueAsync());
        Assert.Equal(0, await Market().RefreshDueAsync());

        Assert.Single(_source.Asked);
        var row = Assert.Single((await Store().LoadAsync())!.Market.Competitors);
        Assert.Equal((1000m, seen), (row.Price, row.SeenAtUtc));
    }

    /// <summary>Con el proveedor caído se para a la primera y se vuelve a intentar en la siguiente pasada.</summary>
    [Fact]
    public async Task A_provider_failure_stops_the_pass_and_is_retried()
    {
        await Store().SaveCompetitorsAsync([new("Uno", 1000m, "abc"), new("Dos", 1100m, "def")]);
        _clock.Now = _clock.Now.AddDays(MarketPriceService.RefreshDays);
        _source.Fails = true;
        Assert.Equal(0, await Market().RefreshDueAsync());
        Assert.Single(_source.Asked);

        _source.Fails = false;
        _source.Nights = [new(new(2034, 6, 9), 2000m)];
        Assert.Equal(2, await Market().RefreshDueAsync());
    }

    /// <summary>El mismo alojamiento con dos nombres contaría doble en el precio típico.</summary>
    [Fact]
    public async Task The_same_place_cannot_be_added_twice() =>
        Assert.Contains("repetido", await Store().SaveCompetitorsAsync([new("Uno", 1000m, "abc"), new("Dos", 1100m, "abc")]));

    /// <summary>Sin ubicación no se busca: el mismo nombre existe en varios pueblos. La última se recuerda.</summary>
    [Fact]
    public async Task Searching_needs_a_location_and_remembers_it()
    {
        Assert.Contains("ubicación", (await Market().SearchAsync(" ", "Cabañas La Cascada")).Error);
        Assert.Empty(_source.Asked);

        await Market().SearchAsync(" Zacatlán, Puebla ", "Cabañas La Cascada");
        await Market().SearchAsync("Zacatlán, Puebla", "");

        Assert.Equal(["Cabañas La Cascada Zacatlán, Puebla", "hospedaje Zacatlán, Puebla"], _source.Asked);
        Assert.Equal("Zacatlán, Puebla", await Market().AreaAsync());
    }

    /// <summary>Buscar gasta consultas: quien solo puede ver no busca.</summary>
    [Fact]
    public async Task A_viewer_cannot_spend_searches()
    {
        await Assert.ThrowsAsync<EditDeniedException>(() => Market(TestGuard.Deny).SearchAsync("Zacatlán", "cabañas"));
        await Assert.ThrowsAsync<EditDeniedException>(() => Market(TestGuard.Deny).PriceAsync("abc"));
        Assert.Empty(_source.Asked);
    }

    private MarketPriceService Market(IEditGuard? guard = null) =>
        new(new SqlContextFactory(database), _source, new FixedProperty(), guard ?? TestGuard.Allow, _clock, NullLogger<MarketPriceService>.Instance);

    private OpportunityService Store() =>
        new(new SqlContextFactory(database), new FixedProperty(), TestGuard.Allow, TestSession.For(SeedIds.Reception), _clock);

    private async Task ClearAsync()
    {
        await using var db = database.CreateContext();
        await db.Competitors.IgnoreQueryFilters().ExecuteDeleteAsync();
        await db.Properties.IgnoreQueryFilters().ExecuteUpdateAsync(s => s.SetProperty(p => p.MarketArea, (string?)null));
    }

    private sealed class FakeSource : IMarketPriceSource
    {
        public bool IsEnabled => true;
        public bool Fails { get; set; }
        public IReadOnlyList<NightPrice> Nights { get; set; } = [];
        public List<string> Asked { get; } = [];

        public Task<IReadOnlyList<MarketMatch>> SearchAsync(string text, DateOnly night, string currency, CancellationToken ct = default)
        {
            Asked.Add(text);
            return Task.FromResult<IReadOnlyList<MarketMatch>>([]);
        }

        public Task<IReadOnlyList<NightPrice>> PricesAsync(string token, DateOnly from, DateOnly to, string currency, CancellationToken ct = default)
        {
            Asked.Add(token);
            return Fails ? throw new MarketPriceException("Sin cupo.") : Task.FromResult(Nights);
        }
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;

        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FixedProperty : ITenantContext
    {
        public Guid? PropertyId => SeedIds.Property;
        public bool IsSuperAdmin => false;
    }
}
