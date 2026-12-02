using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>
/// Pasa al histórico los chats de las estancias que ya salieron.
/// </summary>
/// <remarks>
/// <para>
/// Cada <see cref="Interval"/> busca conversaciones cuya reserva ya no está en
/// casa y cuya salida, más <c>ChatStorage:ArchiveGraceHoursAfterCheckout</c>
/// horas, ya pasó. Cada una se archiva en su propia transacción
/// (<see cref="IChatMessageStore.ArchiveAsync"/>): si una falla, las demás
/// siguen.
/// </para>
/// <para>
/// Un ámbito por pasada y sin sesión, así que las consultas saltan los filtros
/// globales y llevan la propiedad explícita.
/// </para>
/// </remarks>
public sealed class ChatArchiveService(IServiceScopeFactory scopes, IConfiguration config, TimeProvider clock, ILogger<ChatArchiveService> log) : BackgroundService
{
    public static readonly TimeSpan Interval = TimeSpan.FromMinutes(15);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval);
        do
        {
            try
            {
                await RunOnceAsync(stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                log.LogError(ex, "Falló la pasada de archivado del chat; se reintenta en {Minutes} min.", Interval.TotalMinutes);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>Una pasada. Devuelve cuántas conversaciones archivó.</summary>
    public async Task<int> RunOnceAsync(CancellationToken ct)
    {
        var grace = config.GetValue("ChatStorage:ArchiveGraceHoursAfterCheckout", ChatRules.DefaultArchiveGraceHours);
        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        await using var scope = scopes.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var store = scope.ServiceProvider.GetRequiredService<IChatMessageStore>();

        var candidates = await db.GuestConversations.IgnoreQueryFilters()
            .Where(c => c.Booking!.Status != BookingStatus.CheckedIn && c.Booking.CheckOut <= today)
            .Select(c => new
            {
                c.PropertyId,
                c.BookingId,
                c.Booking!.Status,
                c.Booking.CheckOut,
                c.Booking.CheckOutTime,
                PropertyTime = db.Properties.IgnoreQueryFilters().Where(p => p.Id == c.PropertyId).Select(p => p.CheckOutTime).First()
            })
            .ToListAsync(ct);

        var archived = 0;
        foreach (var c in candidates)
        {
            var checkout = ChatRules.CheckoutUtc(c.CheckOut, c.CheckOutTime, c.PropertyTime);
            if (!ChatRules.ShouldArchive(c.Status, checkout, now, grace)) continue;

            try
            {
                if (await store.ArchiveAsync(c.PropertyId, c.BookingId, now, ct)) archived++;
            }
            catch (DbUpdateException ex)
            {
                // Lo que quedó a medias no puede colarse en el guardado de la siguiente.
                db.ChangeTracker.Clear();
                log.LogWarning(ex, "No se pudo archivar el chat de la reserva {BookingId}; se reintenta en la próxima pasada.", c.BookingId);
            }
        }

        if (archived > 0) log.LogInformation("Archivado del chat: {Count} conversaciones pasaron al histórico.", archived);
        return archived;
    }
}
