using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using AuraStay.Web.Features.Services.GuestCare.Models;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>La unidad que abrió el huésped, por el enlace de su placa.</summary>
public sealed record PortalUnit(Guid PropertyId, Guid UnitId, string UnitName, string PropertyName, string CabinImage = "");

/// <summary>
/// Una sesión del portal ya validada.
/// </summary>
public sealed record PortalSession(string Token, Guid PropertyId, Guid BookingId, Guid? UnitId, string GuestName, string UnitName);

/// <summary>La conversación de una estancia y si recepción escribió algo que el huésped no ha visto.</summary>
public sealed record PortalThread(IReadOnlyList<StoredMessage> Messages, bool HasUnread);

/// <summary>
/// El lado del huésped del chat: el portal al que se entra con el PIN. Cada operación abre su propio contexto.
/// </summary>
public sealed class GuestPortalService(
    IDbContextFactory<AppDbContext> dbFactory,
    IChatMessageStore store,
    IChatBroadcaster broadcaster,
    GuestCareAlertService alerts,
    IDataProtectionProvider protection,
    ChatThrottle throttle,
    TimeProvider clock,
    ILogger<GuestPortalService> log)
{
    private const string Rejected = "PIN incorrecto o estancia sin acceso. Pide un PIN nuevo en recepción.";

    private readonly IDataProtector _protector = protection.CreateProtector("AuraStay.GuestPortal.Session.v1");

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>
    /// La unidad del enlace <c>/guest/{slug}</c>.
    /// </summary>
    public async Task<PortalUnit?> ResolveAsync(string? propertySlug, string unitSlug, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var units = await db.Units.IgnoreQueryFilters()
            .Where(u => !u.IsDeleted && u.Slug == unitSlug)
            .Join(db.Properties, u => u.PropertyId, p => p.Id, (u, p) => new { u.Id, u.Name, u.PropertyId, PropertyName = p.Name, PropertySlug = p.Slug })
            .Where(x => propertySlug == null || x.PropertySlug == propertySlug)
            .OrderBy(x => x.Id)
            .Take(2)
            .ToListAsync(ct);

        if (units.Count != 1) return null;

        var unit = units[0];
        var siblings = await db.Units.IgnoreQueryFilters()
            .Where(u => u.PropertyId == unit.PropertyId && !u.IsDeleted && u.Status != UnitStatus.Inactive)
            .Select(u => u.Id)
            .ToListAsync(ct);
        return new PortalUnit(unit.PropertyId, unit.Id, unit.Name, unit.PropertyName, Dashboard.CabinArt.For(unit.Id, siblings));
    }

    public async Task<PortalSession> SignInAsync(PortalUnit unit, string pin, string? client = null, CancellationToken ct = default)
    {
        if (!throttle.TryPinAttempt(client))
            throw new InvalidOperationException("Demasiados intentos desde esta conexión. Espera unos minutos o pide ayuda en recepción.");
        if (!ChatRules.IsPinShaped(pin)) throw new InvalidOperationException(Rejected);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var stays = await InHouse(db, unit.PropertyId)
            .Where(b => b.UnitId == unit.UnitId)
            .OrderByDescending(b => b.CheckIn)
            .Select(b => new { b.Id, b.Status, b.CheckOut, b.CheckOutTime, PropertyTime = db.Properties.IgnoreQueryFilters().Where(p => p.Id == b.PropertyId).Select(p => p.CheckOutTime).First() })
            .ToListAsync(ct);
        if (stays.FirstOrDefault(s => ChatRules.PortalOpen(s.Status, ChatRules.CheckoutUtc(s.CheckOut, s.CheckOutTime, s.PropertyTime), Now)) is not { } stay)
            throw new InvalidOperationException(Rejected);

        var access = await db.GuestPortalAccess.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(a => a.BookingId == stay.Id, ct);
        if (access is null) throw new InvalidOperationException(Rejected);

        var now = Now;
        var row = db.GuestPortalAccess.IgnoreQueryFilters().Where(a => a.BookingId == stay.Id);

        await row.Where(a => a.LockedUntilUtc != null && a.LockedUntilUtc <= now)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.LockedUntilUtc, (DateTime?)null).SetProperty(a => a.FailedAttempts, 0), ct);

        var claimed = await row.Where(a => a.LockedUntilUtc == null && a.FailedAttempts < ChatRules.MaxPinAttempts)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.FailedAttempts, a => a.FailedAttempts + 1), ct);
        if (claimed == 0)
        {
            await LockAsync(row, now, stay.Id, ct);
            throw new InvalidOperationException("Demasiados intentos. Espera unos minutos o pide ayuda en recepción.");
        }

        if (GuestCareChatService.PinHasher.VerifyHashedPassword(access, access.PinHash, pin) == PasswordVerificationResult.Failed)
        {
            await LockAsync(row, now, stay.Id, ct);
            throw new InvalidOperationException(Rejected);
        }

        await row.ExecuteUpdateAsync(s => s.SetProperty(a => a.FailedAttempts, 0), ct);

        var token = _protector.Protect($"{stay.Id:N}|{access.IssuedAtUtc.Ticks}");
        return await ResumeAsync(token, ct) ?? throw new InvalidOperationException(Rejected);
    }

    /// <summary>Comprueba acceso vigente antes de ofrecer el formulario; no expone datos del huésped.</summary>
    public async Task<bool> HasActiveStayAsync(PortalUnit unit, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var stays = await InHouse(db, unit.PropertyId).AsNoTracking().Where(b => b.UnitId == unit.UnitId)
            .Select(b => new { b.CheckOut, b.CheckOutTime, HouseTime = db.Properties.IgnoreQueryFilters().Where(p => p.Id == b.PropertyId).Select(p => p.CheckOutTime).First() })
            .ToListAsync(ct);
        return stays.Any(b => Now < ChatRules.CheckoutUtc(b.CheckOut, b.CheckOutTime, b.HouseTime));
    }

    /// <summary>Datos de la estancia real para los pedidos temporales; siempre exige token vigente.</summary>
    public async Task<InHouseStay> GetStayAsync(PortalSession session, CancellationToken ct = default)
    {
        var current = await RequireAsync(session, ct);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await InHouse(db, current.PropertyId).AsNoTracking().Where(b => b.Id == current.BookingId)
            .Select(b => new { b.BookingCode, b.CheckIn, b.CheckOut, b.CheckOutTime, HouseTime = db.Properties.IgnoreQueryFilters().Where(p => p.Id == b.PropertyId).Select(p => p.CheckOutTime).First() })
            .SingleAsync(ct);
        return new(current.BookingId, current.UnitName, current.GuestName, row.BookingCode, row.CheckIn, row.CheckOut,
            new DateTimeOffset(ChatRules.CheckoutUtc(row.CheckOut, row.CheckOutTime, row.HouseTime)), "");
    }

    /// <summary>
    /// La sesión de un token guardado, o <c>null</c> si ya no vale.
    /// </summary>
    public async Task<PortalSession?> ResumeAsync(string? token, CancellationToken ct = default)
    {
        if (string.IsNullOrEmpty(token)) return null;

        string payload;
        try { payload = _protector.Unprotect(token); }
        catch (System.Security.Cryptography.CryptographicException) { return null; }

        var parts = payload.Split('|');
        if (parts.Length != 2 || !Guid.TryParseExact(parts[0], "N", out var bookingId) || !long.TryParse(parts[1], out var issued))
            return null;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await db.Bookings.IgnoreQueryFilters()
            .Where(b => b.Id == bookingId && b.Status == BookingStatus.CheckedIn)
            .Join(db.GuestPortalAccess.IgnoreQueryFilters(), b => b.Id, a => a.BookingId, (b, a) => new
            {
                b.Id,
                b.PropertyId,
                b.UnitId,
                b.Status,
                b.CheckOut,
                b.CheckOutTime,
                PropertyTime = db.Properties.IgnoreQueryFilters().Where(p => p.Id == b.PropertyId).Select(p => p.CheckOutTime).First(),
                a.IssuedAtUtc,
                Unit = b.Unit == null ? "" : b.Unit.Name,
                First = b.Guest == null ? null : b.Guest.FirstName
            })
            .FirstOrDefaultAsync(ct);

        if (row is null || row.IssuedAtUtc.Ticks != issued) return null;
        if (!ChatRules.PortalOpen(row.Status, ChatRules.CheckoutUtc(row.CheckOut, row.CheckOutTime, row.PropertyTime), Now)) return null;
        return new PortalSession(token, row.PropertyId, row.Id, row.UnitId, row.First ?? "", row.Unit);
    }

    /// <summary>La conversación que ve el huésped, sin notas internas. Solo queda leída si la tiene delante.</summary>
    public async Task<PortalThread> GetThreadAsync(PortalSession session, bool isOpen, CancellationToken ct = default)
    {
        var current = await RequireAsync(session, ct);
        var messages = await store.GetMessagesAsync(current.PropertyId, current.BookingId, includeInternal: false, ct);
        if (isOpen)
        {
            await store.MarkReadAsync(current.PropertyId, current.BookingId, ChatAuthor.Guest, Now, ct);
            return new(messages, HasUnread: false);
        }

        var readAt = await store.GuestReadAtAsync(current.PropertyId, current.BookingId, ct) ?? DateTime.MinValue;
        return new(messages, messages.Any(m => m.Author == ChatAuthor.Staff && m.SentAtUtc > readAt));
    }

    /// <summary>
    /// Envía un mensaje del huésped, si pasa los frenos y el filtro de basura.
    /// </summary>
    public async Task SendAsync(PortalSession session, Guid messageId, string text, CancellationToken ct = default)
    {
        var current = await RequireAsync(session, ct);
        RejectIfPaused(current.BookingId);

        using (await throttle.EnterAsync(current.BookingId, ct))
        {
            var now = Now;
            var lastHour = (await store.GetMessagesSinceAsync(current.PropertyId, [current.BookingId], now.AddHours(-1), ct))
                .Where(m => m.Author == ChatAuthor.Guest)
                .ToList();

            if (lastHour.Any(m => m.Id == messageId)) return;

            if (lastHour.Count(m => m.SentAtUtc >= now.AddMinutes(-1)) >= ChatRules.GuestMessagesPerMinute)
                throw new InvalidOperationException("Enviaste muchos mensajes seguidos. Espera un minuto, por favor.");
            if (lastHour.Count >= ChatRules.GuestMessagesPerHour)
                throw new InvalidOperationException("Llegaste al límite de mensajes por hora. Si es urgente, llama a recepción.");

            var recent = lastHour.Where(m => m.SentAtUtc >= now - ChatContentFilter.DuplicateWindow).Select(m => m.Body);
            var verdict = ChatContentFilter.Inspect(text, ChatAuthor.Guest, recent);
            if (!verdict.Accepted)
            {
                if (verdict.IsJunk && throttle.Strike(current.BookingId) is not null)
                {
                    log.LogWarning("Chat en pausa por mensajes basura: reserva {BookingId}.", current.BookingId);
                    throw new InvalidOperationException($"Recibimos varios mensajes que no pudimos entender. Podrás escribir de nuevo en {ChatThrottle.Cooldown.TotalMinutes:0} minutos; si es urgente, llama a recepción.");
                }
                throw new InvalidOperationException(verdict.Reason);
            }

            var message = new StoredMessage(messageId, current.PropertyId, current.BookingId, ChatAuthor.Guest, false, null, "", verdict.Body!, now);
            if (await store.AppendAsync(message, ct))
            {
                await alerts.GuestMessageAsync(current.PropertyId, current.BookingId, ct);
                await broadcaster.PublishAsync(new ChatEvent(current.PropertyId, current.BookingId, messageId, ChatAuthor.Guest, false));
            }
        }
    }

    private void RejectIfPaused(Guid bookingId)
    {
        if (throttle.PausedUntil(bookingId) is { } until)
        {
            var minutes = Math.Max(1, (int)Math.Ceiling((until - Now).TotalMinutes));
            throw new InvalidOperationException($"El chat está en pausa por mensajes que no pudimos entender. Podrás escribir en {minutes} min; si es urgente, llama a recepción.");
        }
    }

    /// <summary>
    /// Escucha los avisos de esta estancia, sin las notas internas.
    /// </summary>
    public IDisposable Subscribe(PortalSession session, Func<ChatEvent, Task> handler) =>
        broadcaster.Subscribe(e => e.BookingId == session.BookingId && e.PropertyId == session.PropertyId && !e.IsInternal, handler);

    private async Task LockAsync(IQueryable<Common.Persistence.Entities.GuestPortalAccess> row, DateTime now, Guid bookingId, CancellationToken ct)
    {
        var locked = await row.Where(a => a.LockedUntilUtc == null && a.FailedAttempts >= ChatRules.MaxPinAttempts)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.LockedUntilUtc, now.Add(ChatRules.PinLockout)), ct);
        if (locked > 0) log.LogWarning("Portal bloqueado por intentos fallidos: reserva {BookingId}.", bookingId);
    }

    private static IQueryable<Common.Persistence.Entities.Booking> InHouse(AppDbContext db, Guid propertyId) =>
        db.Bookings.IgnoreQueryFilters().Where(b => b.PropertyId == propertyId && b.Status == BookingStatus.CheckedIn);

    private async Task<PortalSession> RequireAsync(PortalSession session, CancellationToken ct) =>
        await ResumeAsync(session.Token, ct)
        ?? throw new InvalidOperationException("Tu acceso terminó: la estancia cerró o el PIN cambió. Pide uno nuevo en recepción.");
}
