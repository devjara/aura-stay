using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>Manda al proveedor las facturas ya firmadas y guarda lo que conteste.</summary>
public sealed class StampSender(IDbContextFactory<AppDbContext> dbFactory, IStampingProvider provider, IInvoicingCountries countries, TimeProvider clock, ILogger<StampSender> log)
{
    private const int MaxReason = 1000;
    private const int MaxDetail = 2000;
    private const int Batch = 20;

    /// <summary>Lo que se aparta una factura mientras se manda. Es más que el límite de espera del proveedor.</summary>
    public static readonly TimeSpan Turn = TimeSpan.FromMinutes(3);

    private static readonly TimeSpan[] Waits = [.. new[] { 1, 2, 5, 15, 30, 60 }.Select(m => TimeSpan.FromMinutes(m))];

    /// <summary>Manda las que tocan. Una que falla no detiene a las demás.</summary>
    public async Task RunAsync(CancellationToken ct = default)
    {
        if (!provider.IsEnabled)
            return;

        var now = clock.GetUtcNow().UtcDateTime;
        List<Guid> due;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
            due = await db.InvoiceStamps.IgnoreQueryFilters().Where(s => s.NextAttemptAtUtc <= now).OrderBy(s => s.NextAttemptAtUtc).Select(s => s.InvoiceId).Take(Batch).ToListAsync(ct);

        foreach (var id in due)
        {
            try { await SendAsync(id, ct: ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested) { log.LogError(ex, "No se pudo mandar a timbrar la factura {Invoice}; se reintenta.", id); }
        }
    }

    /// <summary>Manda una factura. Con <paramref name="now"/>, sin esperar a que le toque. No hace nada si otro la está mandando.</summary>
    public async Task SendAsync(Guid id, bool now = false, CancellationToken ct = default)
    {
        var at = clock.GetUtcNow().UtcDateTime;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var stamps = db.InvoiceStamps.IgnoreQueryFilters().Where(s => s.InvoiceId == id);
        var taken = await stamps.Where(s => s.NextAttemptAtUtc <= at || (now && s.State == StampState.Waiting))
            .ExecuteUpdateAsync(set => set
                .SetProperty(s => s.State, StampState.Sending)
                .SetProperty(s => s.Attempts, s => s.Attempts + 1)
                .SetProperty(s => s.NextAttemptAtUtc, at + Turn), ct);
        if (taken == 0)
            return;

        var sent = await stamps.AsNoTracking().Select(s => new { s.SignedFile, s.SendKey, s.Attempts, s.Invoice!.Country }).SingleAsync(ct);
        var reply = await AskAsync(id, sent.SignedFile, sent.SendKey, ct);
        var mine = stamps.Where(s => s.SendKey == sent.SendKey && s.State == StampState.Sending);

        if (reply.Outcome == StampOutcome.Stamped && Attach(id, sent.Country, sent.SignedFile, reply.Stamp!) is { } stamped)
        {
            await mine.ExecuteUpdateAsync(set => set
                .SetProperty(s => s.State, StampState.Stamped)
                .SetProperty(s => s.StampedFile, stamped.Text)
                .SetProperty(s => s.FiscalId, stamped.FiscalId)
                .SetProperty(s => s.StampedAt, stamped.StampedAt)
                .SetProperty(s => s.NextAttemptAtUtc, (DateTime?)null)
                .SetProperty(s => s.Reason, (string?)null)
                .SetProperty(s => s.Detail, (string?)null), CancellationToken.None);
            return;
        }

        if (reply.Outcome == StampOutcome.Stamped)
            log.LogError("El timbre que llegó no es de la factura {Invoice}.", id);

        var isRejected = reply.Outcome == StampOutcome.Rejected;
        var next = isRejected ? (DateTime?)null : clock.GetUtcNow().UtcDateTime + Waits[Math.Min(sent.Attempts, Waits.Length) - 1];
        await mine.ExecuteUpdateAsync(set => set
            .SetProperty(s => s.State, isRejected ? StampState.Rejected : StampState.Waiting)
            .SetProperty(s => s.NextAttemptAtUtc, next)
            .SetProperty(s => s.Reason, Cut(reply.Message, MaxReason))
            .SetProperty(s => s.Detail, Cut(reply.Detail, MaxDetail)), CancellationToken.None);
    }

    /// <summary>Lo que falle al mandarla cuenta como sin respuesta: se reintenta con la misma clave, que no timbra dos veces.</summary>
    private async Task<StampReply> AskAsync(Guid id, string signedFile, Guid key, CancellationToken ct)
    {
        try { return await provider.StampAsync(signedFile, key, ct); }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            log.LogError(ex, "Falló el envío a timbrar de la factura {Invoice}; se reintenta.", id);
            return new StampReply(StampOutcome.Unavailable);
        }
    }

    /// <summary>El archivo con su timbre, o nada si lo que llegó no se puede leer o es de otra factura.</summary>
    private StampedFile? Attach(Guid id, string country, string signedFile, string stamp)
    {
        try { return countries.Find(country)?.Stamp?.Attach(signedFile, stamp); }
        catch (Exception ex)
        {
            log.LogError(ex, "No se pudo leer el timbre de la factura {Invoice}.", id);
            return null;
        }
    }

    private static string? Cut(string? text, int length) => text?.Length > length ? text[..length] : text;
}

/// <summary>El trabajo en segundo plano que cada minuto sigue con los timbres y las cancelaciones.</summary>
public sealed class StampWorker(IServiceScopeFactory scopes, TimeProvider clock, ILogger<StampWorker> log) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, clock);

        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await scope.ServiceProvider.GetRequiredService<StampSender>().RunAsync(stoppingToken);
                await scope.ServiceProvider.GetRequiredService<CancelSender>().RunAsync(stoppingToken);
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Falló la pasada de los timbres y las cancelaciones; se reintenta en un minuto.");
            }
        }
    }
}
