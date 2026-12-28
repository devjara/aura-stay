using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Hospitality.Opportunities.Services;

/// <summary>Busca competidores y mantiene al día el precio de los que se leen solos.</summary>
public sealed class MarketPriceService(IDbContextFactory<AppDbContext> dbFactory, IMarketPriceSource source, ITenantContext tenant, IEditGuard guard,
    TimeProvider clock, ILogger<MarketPriceService> log)
{
    /// <summary>Cada cuántos días se vuelve a leer cada competidor.</summary>
    public const int RefreshDays = 3;

    /// <summary>Con menos letras no se busca.</summary>
    public const int MinSearchLength = 3;

    /// <summary>Lo que se busca si solo se da la ubicación.</summary>
    private const string AnyPlace = "hospedaje";

    private const int BatchSize = 20;
    private const decimal MaxAmount = 9_999_999m;

    public bool IsEnabled => source.IsEnabled;

    /// <summary>La última ubicación en que se buscó.</summary>
    public async Task<string?> AreaAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Properties.Where(p => p.Id == tenant.PropertyId).Select(p => p.MarketArea).FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Los alojamientos de una ubicación, por nombre o por tipo, o el motivo por el que no se pudo buscar. La ubicación queda guardada para la próxima vez.
    /// </summary>
    public async Task<(IReadOnlyList<MarketMatch> Matches, string? Error)> SearchAsync(string area, string text, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);
        area = InputSanitizer.Text(area, 80) ?? "";
        text = InputSanitizer.Text(text, 80) ?? "";

        if (area.Length < MinSearchLength)
            return ([], "Escribe la ubicación: el pueblo y su estado.");

        await using (var db = await dbFactory.CreateDbContextAsync(ct))
            await db.Properties.Where(p => p.Id == tenant.PropertyId && p.MarketArea != area).ExecuteUpdateAsync(s => s.SetProperty(p => p.MarketArea, area), ct);

        try
        {
            var matches = await source.SearchAsync($"{(text.Length == 0 ? AnyPlace : text)} {area}", OpportunityRules.NextWeekend(DateOnly.FromDateTime(clock.GetLocalNow().DateTime)), await CurrencyAsync(ct), ct);
            return (matches, matches.Count == 0 ? "No encontramos nada ahí. Prueba con otro nombre o solo con la ubicación, o escríbelo a mano." : null);
        }
        catch (MarketPriceException ex)
        {
            return ([], ex.Message);
        }
    }

    /// <summary>Lo que cobra un alojamiento por una noche de fin de semana. Sin precio publicado, <c>null</c>.</summary>
    public async Task<(decimal? Price, string? Error)> PriceAsync(string token, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Pricing);

        try
        {
            return (await WeekendPriceAsync(token, await CurrencyAsync(ct), ct), null);
        }
        catch (MarketPriceException ex)
        {
            return (null, ex.Message);
        }
    }

    /// <summary>Vuelve a leer los que ya tocan. Devuelve cuántos precios encontró.</summary>
    public async Task<int> RefreshDueAsync(CancellationToken ct = default)
    {
        if (!source.IsEnabled)
            return 0;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var now = clock.GetUtcNow().UtcDateTime;
        var limit = now.AddDays(-RefreshDays);
        var due = await (
            from c in db.Competitors.IgnoreQueryFilters().AsNoTracking()
            join p in db.Properties.IgnoreQueryFilters().AsNoTracking() on c.PropertyId equals p.Id
            where p.IsActive && c.SourceToken != null && (c.CheckedAtUtc == null || c.CheckedAtUtc <= limit)
            orderby c.CheckedAtUtc
            select new { c.Id, Token = c.SourceToken!, Currency = p.DefaultCurrency }).Take(BatchSize).ToListAsync(ct);
        var found = 0;

        foreach (var row in due)
        {
            decimal? price;

            try
            {
                price = await WeekendPriceAsync(row.Token, row.Currency.Trim(), ct);
            }
            catch (MarketPriceException ex)
            {
                log.LogWarning("Se detuvo la lectura de precios de la zona: {Reason}", ex.Message);
                break;
            }

            var target = db.Competitors.IgnoreQueryFilters().Where(c => c.Id == row.Id);

            if (price is { } amount)
            {
                found += await target.ExecuteUpdateAsync(s => s.SetProperty(c => c.WeekendPrice, amount)
                    .SetProperty(c => c.PriceSeenAtUtc, now).SetProperty(c => c.CheckedAtUtc, now), ct);
            }
            else
            {
                await target.ExecuteUpdateAsync(s => s.SetProperty(c => c.CheckedAtUtc, now), ct);
            }
        }

        return found;
    }

    /// <summary>El precio de en medio de los viernes y sábados que vienen.</summary>
    private async Task<decimal?> WeekendPriceAsync(string token, string currency, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
        var until = today.AddDays(OpportunityRules.MarketDays);
        var prices = (await source.PricesAsync(token, today, until, currency, ct))
            .Where(n => n.Night >= today && n.Night <= until && n.Night.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday)
            .Select(n => n.Price).Order().ToArray();

        if (prices.Length == 0)
            return null;

        var price = Math.Round((prices[(prices.Length - 1) / 2] + prices[prices.Length / 2]) / 2m, 2);
        return price is > 0m and <= MaxAmount ? price : null;
    }

    private async Task<string> CurrencyAsync(CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return (await db.Properties.Where(p => p.Id == tenant.PropertyId).Select(p => p.DefaultCurrency).FirstOrDefaultAsync(ct))?.Trim() ?? "MXN";
    }
}
