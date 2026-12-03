using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Services.GuestCare.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>Las estancias en casa con su conversación, como las pinta el panel.</summary>
/// <param name="Conversations">
/// Las que siguen en casa. Son las únicas que se pintan.
/// </param>
/// <param name="Departed">
/// Las que ya salieron: sin conversación y sin PIN, solo para poner nombre a un
/// pedido pendiente y poder cerrarlo. Nunca se pintan en la bandeja.
/// </param>
public sealed record StaffChatSnapshot(
    IReadOnlyList<CareConversation> Conversations,
    IReadOnlyList<InHouseStay> Departed,
    IReadOnlyDictionary<Guid, string> PortalPaths,
    IReadOnlySet<Guid> WithPin,
    int ResponseMinutes);

/// <summary>
/// El lado del personal del chat de Atención al huésped.
/// </summary>
/// <remarks>
/// <para>
/// <b>Las estancias son las reservas que siguen en casa</b> en la propiedad de
/// la sesión: en <c>checked_in</c> y con la hora de salida aún por llegar
/// (<see cref="ChatRules.StillInHouse"/>). Quien ya salió no sale en la
/// bandeja ni se le puede escribir. El id de una <see cref="InHouseStay"/> es
/// el de la reserva.
/// </para>
/// <para>
/// <b>El PIN se ve una sola vez</b>, al generarlo: en la base solo queda su
/// hash. <see cref="InHouseStay.Pin"/> llega vacío.
/// </para>
/// <para>
/// <b>Escribir y generar PIN piden <c>bookings:edit</c>.</b> La política de la
/// página solo deja entrar a ver.
/// </para>
/// </remarks>
public sealed class GuestCareChatService(
    AppDbContext db,
    IChatMessageStore store,
    IChatBroadcaster broadcaster,
    ITenantContext tenant,
    SessionUser session,
    PrincipalAccessor principal,
    AccessGrantCache grants,
    TimeProvider clock,
    ILogger<GuestCareChatService> log)
{
    private static readonly PasswordHasher<E.GuestPortalAccess> Hasher = new();

    /// <summary>Hasher compartido con el portal: el mismo formato al guardar y al verificar.</summary>
    public static PasswordHasher<E.GuestPortalAccess> PinHasher => Hasher;

    private Guid PropertyId => tenant.PropertyId ?? throw new InvalidOperationException("No hay una propiedad activa en la sesión.");

    // ──────────────────────────────── lectura ────────────────────────────────

    public async Task<StaffChatSnapshot> GetSnapshotAsync(CancellationToken ct = default)
    {
        var propertyId = PropertyId;
        var checkoutTime = await db.Properties.Where(p => p.Id == propertyId).Select(p => p.CheckOutTime).FirstAsync(ct);

        var now = clock.GetUtcNow().UtcDateTime;
        var today = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);

        // Se traen también las que ya salieron hoy, no para pintarlas, sino
        // para poder cerrar lo que dejaron pendiente. Acotado al día: una
        // reserva sin check-out desde la semana pasada no es trabajo abierto.
        var rows = await db.Bookings
            .AsNoTracking()
            .Where(b => b.CheckOut >= today
                && (b.Status == BookingStatus.CheckedIn || b.Status == BookingStatus.CheckedOut))
            .OrderBy(b => b.CheckOut)
            .Select(b => new
            {
                b.Id,
                b.Status,
                b.BookingCode,
                b.CheckIn,
                b.CheckOut,
                b.CheckOutTime,
                Unit = b.Unit == null ? "Unidad dada de baja" : b.Unit.Name,
                Slug = b.Unit == null ? null : b.Unit.Slug,
                First = b.Guest == null ? null : b.Guest.FirstName,
                Last = b.Guest == null ? null : b.Guest.LastName
            })
            .ToListAsync(ct);

        var stays = rows.Select(r => new
        {
            r.Id,
            r.Slug,
            InHouse = ChatRules.StillInHouse(r.Status, ChatRules.CheckoutUtc(r.CheckOut, r.CheckOutTime, checkoutTime), now),
            Stay = new InHouseStay(r.Id, r.Unit, $"{r.First} {r.Last}".Trim(), r.BookingCode, r.CheckIn, r.CheckOut,
                new DateTimeOffset(ChatRules.CheckoutUtc(r.CheckOut, r.CheckOutTime, checkoutTime)), Pin: "",
                CheckedIn: r.Status == BookingStatus.CheckedIn)
        }).ToList();

        var inHouse = stays.Where(s => s.InHouse).ToList();
        var ids = inHouse.Select(s => s.Id).ToArray();
        var states = (await store.GetStatesAsync(propertyId, ids, ct)).ToDictionary(s => s.BookingId);
        var withPin = (await db.GuestPortalAccess.Where(a => ids.Contains(a.BookingId)).Select(a => a.BookingId).ToListAsync(ct)).ToHashSet();

        var conversations = new List<CareConversation>();
        foreach (var s in inHouse)
        {
            // Solo se leen los mensajes de las que tienen conversación.
            var messages = states.ContainsKey(s.Id)
                ? (await store.GetMessagesAsync(propertyId, s.Id, includeInternal: true, ct)).Select(ToRow).ToArray()
                : [];

            var unread = states.TryGetValue(s.Id, out var state) ? state.UnreadForStaff : 0;
            conversations.Add(new CareConversation(s.Stay, MarkUnread(messages, unread), unread, HasActiveOrder: false));
        }

        // El portal de cada estancia es el mismo enlace que llevan las placas
        // QR/NFC de la unidad. Quien ya salió no tiene enlace que probar.
        var paths = inHouse.Where(s => s.Slug is not null).ToDictionary(s => s.Id, s => $"/guest/{s.Slug}");

        // El promedio de respuesta es del día, así que cuenta también lo que se
        // contestó a quien ya se fue: fue trabajo hecho hoy.
        var midnight = today.ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
        var todays = await store.GetMessagesSinceAsync(propertyId, stays.Select(s => s.Id).ToArray(), midnight, ct);

        return new StaffChatSnapshot(
            [.. conversations.OrderByDescending(c => c.Unread > 0).ThenByDescending(c => c.LastMessage?.At)],
            [.. stays.Where(s => !s.InHouse).Select(s => s.Stay)],
            paths, withPin, ChatRules.ResponseMinutes(todays));
    }

    /// <summary>Escucha los avisos de esta propiedad. El filtro lo pone el servidor.</summary>
    public IDisposable Subscribe(Func<ChatEvent, Task> handler)
    {
        var propertyId = PropertyId;
        return broadcaster.Subscribe(e => e.PropertyId == propertyId, handler);
    }

    // ──────────────────────────────── escritura ──────────────────────────────

    public async Task SendAsync(Guid bookingId, Guid messageId, string text, bool isInternal, CancellationToken ct = default)
    {
        await RequireEditAsync();
        var body = ChatRules.CleanBody(text);
        await RequireInHouseAsync(bookingId, ct);

        var message = new StoredMessage(messageId, PropertyId, bookingId, ChatAuthor.Staff, isInternal,
            session.Id, session.FullName ?? "Recepción", body, clock.GetUtcNow().UtcDateTime);

        // Primero se guarda y después se avisa: si el aviso falla, el mensaje
        // ya está y la otra pantalla lo verá al releer.
        if (await store.AppendAsync(message, ct))
            await broadcaster.PublishAsync(new ChatEvent(message.PropertyId, bookingId, messageId, ChatAuthor.Staff, isInternal));
    }

    public Task MarkReadAsync(Guid bookingId, CancellationToken ct = default) =>
        store.MarkReadAsync(PropertyId, bookingId, ChatAuthor.Staff, clock.GetUtcNow().UtcDateTime, ct);

    /// <summary>
    /// Genera un PIN nuevo para el portal de la estancia y lo devuelve, la única vez que se ve.
    /// </summary>
    /// <remarks>
    /// Invalida el anterior y expulsa del portal a quien hubiera entrado con
    /// él, porque cambia <see cref="E.GuestPortalAccess.IssuedAtUtc"/>.
    /// </remarks>
    public async Task<string> RegeneratePinAsync(Guid bookingId, CancellationToken ct = default)
    {
        // Exige que siga en casa: un PIN para una salida vencida nacería caducado.
        await RequireEditAsync();
        await RequireInHouseAsync(bookingId, ct);

        var pin = ChatRules.NewPin();
        var access = await db.GuestPortalAccess.FirstOrDefaultAsync(a => a.BookingId == bookingId, ct);
        if (access is null)
        {
            access = new E.GuestPortalAccess { BookingId = bookingId, PropertyId = PropertyId };
            db.GuestPortalAccess.Add(access);
        }

        access.PinHash = Hasher.HashPassword(access, pin);
        access.IssuedAtUtc = clock.GetUtcNow().UtcDateTime;
        access.FailedAttempts = 0;
        access.LockedUntilUtc = null;

        await db.SaveChangesAsync(ct);
        log.LogInformation("PIN del portal regenerado para la reserva {BookingId}.", bookingId);

        // El aviso hace que el portal abierto relea, descubra que su token
        // ya no vale y vuelva a pedir el PIN al momento.
        await broadcaster.PublishAsync(new ChatEvent(PropertyId, bookingId, Guid.Empty, ChatAuthor.System, false, ChatEventKind.Session));
        return pin;
    }

    /// <summary>
    /// Cierra el portal de una estancia: borra su acceso y expulsa a quien estuviera dentro.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Para cuando un PIN se perdió o se compartió</b> y no se quiere dar
    /// otro. Regenerar entrega uno nuevo que funciona; esto no deja ninguno, y
    /// hasta que recepción genere otro el portal de esa unidad no abre.
    /// </para>
    /// <para>
    /// <b>No exige que la estancia siga en casa</b>, al contrario del resto:
    /// revocar el acceso de quien ya salió es justo lo que hay que poder hacer.
    /// </para>
    /// <para>
    /// Se borra la fila entera y no solo el hash: <c>ResumeAsync</c> cruza la
    /// reserva con <see cref="E.GuestPortalAccess"/>, así que sin fila no hay
    /// sesión que resumir y el portal abierto vuelve a pedir PIN al momento.
    /// </para>
    /// </remarks>
    /// <returns><c>true</c> si había un acceso que cerrar.</returns>
    public async Task<bool> RevokePinAsync(Guid bookingId, CancellationToken ct = default)
    {
        await RequireEditAsync();

        // El filtro global ya limita a la propiedad de la sesión.
        var removed = await db.GuestPortalAccess.Where(a => a.BookingId == bookingId).ExecuteDeleteAsync(ct);
        if (removed == 0) return false;

        log.LogInformation("Acceso al portal revocado para la reserva {BookingId}.", bookingId);
        await broadcaster.PublishAsync(new ChatEvent(PropertyId, bookingId, Guid.Empty, ChatAuthor.System, false, ChatEventKind.Session));
        return true;
    }

    // ──────────────────────────────── internos ───────────────────────────────

    private async Task RequireEditAsync()
    {
        var current = principal.Current;
        if (current is null || !(await grants.ForAsync(current)).Allows(ModuleAccess.Bookings, AccessLevel.Edit))
            throw new InvalidOperationException("Tu perfil permite ver Atención al huésped, pero no escribir ni generar PINs.");
    }

    /// <summary>
    /// Exige que la estancia siga en casa antes de escribirle o darle un PIN.
    /// </summary>
    /// <remarks>
    /// La misma regla que esconde la conversación de la bandeja, para que no se
    /// pueda escribir por otra vía a quien ya no puede leerlo.
    /// </remarks>
    private async Task RequireInHouseAsync(Guid bookingId, CancellationToken ct)
    {
        // El filtro global ya limita a la propiedad de la sesión.
        var stay = await db.Bookings
            .Where(b => b.Id == bookingId)
            .Select(b => new
            {
                b.Status,
                b.CheckOut,
                b.CheckOutTime,
                HouseTime = db.Properties.Where(p => p.Id == b.PropertyId).Select(p => p.CheckOutTime).First()
            })
            .FirstOrDefaultAsync(ct);

        if (stay is null || stay.Status != BookingStatus.CheckedIn)
            throw new InvalidOperationException("La estancia ya no está en casa.");

        if (!ChatRules.StillInHouse(stay.Status, ChatRules.CheckoutUtc(stay.CheckOut, stay.CheckOutTime, stay.HouseTime), clock.GetUtcNow().UtcDateTime))
            throw new InvalidOperationException("La hora de salida de esta estancia ya pasó. Amplía la salida en la reserva para volver a atenderla.");
    }

    private static CareMessageRow ToRow(StoredMessage m) =>
        new(m.Id, m.BookingId, new DateTimeOffset(DateTime.SpecifyKind(m.SentAtUtc, DateTimeKind.Utc)),
            m.Author switch
            {
                ChatAuthor.Guest => CareMessageKind.Guest,
                ChatAuthor.System => CareMessageKind.System,
                _ => m.IsInternal ? CareMessageKind.Internal : CareMessageKind.Staff
            },
            m.Body);

    // Los últimos `unread` mensajes del huésped salen como no leídos.
    private static CareMessageRow[] MarkUnread(CareMessageRow[] messages, int unread)
    {
        for (var i = messages.Length - 1; i >= 0 && unread > 0; i--)
        {
            if (messages[i].Kind != CareMessageKind.Guest) continue;
            messages[i] = messages[i] with { Read = false };
            unread--;
        }
        return messages;
    }
}
