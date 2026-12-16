using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace AuraStay.Web.Common.Email;

/// <summary>
/// Entrega los correos de la bandeja que ya tocan, con reintentos espaciados
/// cuando el proveedor falla de forma pasajera.
/// </summary>
public sealed class EmailDispatcher(AppDbContext db, IEmailTransport transport, TimeProvider time, ILogger<EmailDispatcher> log)
{
    /// <summary>Cuántas veces se intenta un correo antes de darlo por fallido.</summary>
    public const int MaxAttempts = 5;

    /// <summary>La espera antes del siguiente intento, según cuántos van.</summary>
    public static TimeSpan Backoff(int attempts) => attempts switch
    {
        <= 1 => TimeSpan.FromMinutes(1),
        2 => TimeSpan.FromMinutes(5),
        3 => TimeSpan.FromMinutes(30),
        _ => TimeSpan.FromHours(2)
    };

    /// <summary>Una pasada: entrega hasta <paramref name="batch"/> correos y devuelve cuántos tocó.</summary>
    public async Task<int> DispatchDueAsync(int batch = 20, CancellationToken ct = default)
    {
        var now = time.GetUtcNow().UtcDateTime;
        var due = await db.EmailMessages.IgnoreQueryFilters()
            .Where(m => m.Status == EmailStatus.Queued && m.NextAttemptAtUtc <= now)
            .OrderBy(m => m.NextAttemptAtUtc)
            .Take(batch)
            .ToListAsync(ct);

        foreach (var message in due)
        {
            if (await db.EmailSuppressions.AnyAsync(s => s.Address == message.ToAddress, ct))
            {
                message.Status = EmailStatus.Suppressed;
                message.LastError = "La dirección rebotó o marcó un correo como spam: ya no se le escribe.";
                await db.SaveChangesAsync(ct);
                continue;
            }

            var result = await transport.SendAsync(new OutgoingEmail(
                message.Id, message.FromAddress, message.ToAddress, message.ToName, message.ReplyTo,
                message.Subject, message.HtmlBody, message.TextBody, message.Kind), ct);

            message.Attempts++;
            var at = time.GetUtcNow().UtcDateTime;

            if (result.Ok)
            {
                message.Status = EmailStatus.Sent;
                message.ProviderMessageId = result.ProviderMessageId;
                message.SentAtUtc = at;
                message.LastError = null;
            }
            else if (result.Retryable && message.Attempts < MaxAttempts)
            {
                message.NextAttemptAtUtc = at + Backoff(message.Attempts);
                message.LastError = Trim(result.Error);
            }
            else
            {
                message.Status = EmailStatus.Failed;
                message.LastError = Trim(result.Error);
                log.LogError("Correo {Kind} a {To} fallido tras {Attempts} intentos: {Error}",
                    message.Kind, message.ToAddress, message.Attempts, result.Error);
            }

            await db.SaveChangesAsync(ct);
        }

        return due.Count;
    }

    private static string? Trim(string? error) => error is { Length: > 500 } ? error[..500] : error;
}

/// <summary>El worker que pasa por la bandeja de salida cada pocos segundos.</summary>
public sealed class EmailDispatchService(IServiceScopeFactory scopes, IOptions<EmailOptions> options, ILogger<EmailDispatchService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var interval = options.Value.PollInterval > TimeSpan.Zero ? options.Value.PollInterval : TimeSpan.FromSeconds(15);
        using var timer = new PeriodicTimer(interval);
        do
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<EmailDispatcher>();
                while (await dispatcher.DispatchDueAsync(ct: stoppingToken) > 0 && !stoppingToken.IsCancellationRequested)
                {
                }
            }
            catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
            {
                log.LogError(ex, "Falló la pasada de la bandeja de correo; se reintenta en {Seconds} s.", interval.TotalSeconds);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
