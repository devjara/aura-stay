using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>
/// El chat sobre SQL Server: <c>ops.GuestConversations</c>,
/// <c>ops.GuestMessages</c> y <c>ops.GuestConversationArchives</c>. Cada operación abre su propio contexto.
/// </summary>
public sealed class SqlChatMessageStore(IDbContextFactory<AppDbContext> dbFactory, ILogger<SqlChatMessageStore> log) : IChatMessageStore
{
    public async Task<bool> AppendAsync(StoredMessage message, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await AppendAsync(db, message, ct);
    }

    private async Task<bool> AppendAsync(AppDbContext db, StoredMessage message, CancellationToken ct)
    {
        if (await db.GuestMessages.IgnoreQueryFilters().AnyAsync(m => m.Id == message.Id, ct))
            return false;

        var conversation = await db.GuestConversations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.PropertyId == message.PropertyId && c.BookingId == message.BookingId, ct);

        if (conversation is null)
        {
            conversation = new E.GuestConversation
            {
                Id = Guid.CreateVersion7(),
                PropertyId = message.PropertyId,
                BookingId = message.BookingId,
                CreatedAtUtc = message.SentAtUtc
            };
            db.GuestConversations.Add(conversation);
        }

        conversation.LastMessageAtUtc = message.SentAtUtc;

        if (message.Author == ChatAuthor.Staff) conversation.StaffReadAtUtc = message.SentAtUtc;
        if (message.Author == ChatAuthor.Guest) conversation.GuestReadAtUtc = message.SentAtUtc;

        db.GuestMessages.Add(new E.GuestMessage
        {
            Id = message.Id,
            PropertyId = message.PropertyId,
            ConversationId = conversation.Id,
            Author = message.Author,
            IsInternal = message.IsInternal,
            StaffUserId = message.StaffUserId,
            StaffName = message.StaffName,
            Body = message.Body,
            SentAtUtc = message.SentAtUtc
        });

        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateException ex)
        {
            db.ChangeTracker.Clear();

            if (await db.GuestMessages.IgnoreQueryFilters().AnyAsync(m => m.Id == message.Id, ct))
                return false;

            if (await db.GuestConversations.IgnoreQueryFilters().AnyAsync(c => c.BookingId == message.BookingId, ct))
                return await AppendAsync(db, message, ct);

            log.LogWarning(ex, "No se pudo guardar el mensaje {MessageId} de la reserva {BookingId}.", message.Id, message.BookingId);
            throw new InvalidOperationException("No se pudo enviar el mensaje. Inténtalo de nuevo.");
        }
    }

    public async Task<IReadOnlyList<StoredMessage>> GetMessagesAsync(Guid propertyId, Guid bookingId, bool includeInternal, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await Messages(db, propertyId)
            .Where(m => m.Conversation!.BookingId == bookingId && (includeInternal || !m.IsInternal))
            .OrderBy(m => m.SentAtUtc)
            .Select(Project)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<StoredMessage>> GetMessagesSinceAsync(Guid propertyId, IReadOnlyCollection<Guid> bookingIds, DateTime sinceUtc, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await Messages(db, propertyId)
            .Where(m => bookingIds.Contains(m.Conversation!.BookingId) && m.SentAtUtc >= sinceUtc)
            .Select(Project)
            .ToListAsync(ct);
    }

    public async Task<IReadOnlyList<ConversationState>> GetStatesAsync(Guid propertyId, IReadOnlyCollection<Guid> bookingIds, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.GuestConversations.IgnoreQueryFilters()
            .Where(c => c.PropertyId == propertyId && bookingIds.Contains(c.BookingId))
            .Select(c => new ConversationState(
                c.BookingId,
                c.LastMessageAtUtc,
                c.Messages.Count(m => m.Author == ChatAuthor.Guest && (c.StaffReadAtUtc == null || m.SentAtUtc > c.StaffReadAtUtc))))
            .ToListAsync(ct);
    }

    public async Task<DateTime?> GuestReadAtAsync(Guid propertyId, Guid bookingId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.GuestConversations.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId && c.BookingId == bookingId)
            .Select(c => c.GuestReadAtUtc)
            .FirstOrDefaultAsync(ct);
    }

    public async Task MarkReadAsync(Guid propertyId, Guid bookingId, ChatAuthor reader, DateTime atUtc, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var conversation = await db.GuestConversations.IgnoreQueryFilters()
            .FirstOrDefaultAsync(c => c.PropertyId == propertyId && c.BookingId == bookingId, ct);
        if (conversation is null) return;

        if (reader == ChatAuthor.Staff) conversation.StaffReadAtUtc = atUtc;
        else conversation.GuestReadAtUtc = atUtc;

        await db.SaveChangesAsync(ct);
    }

    public async Task<int> CountGuestMessagesSinceAsync(Guid propertyId, Guid bookingId, DateTime sinceUtc, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await Messages(db, propertyId).CountAsync(m => m.Conversation!.BookingId == bookingId && m.Author == ChatAuthor.Guest && m.SentAtUtc >= sinceUtc, ct);
    }

    public async Task<bool> ArchiveAsync(Guid propertyId, Guid bookingId, DateTime closedAtUtc, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var conversation = await db.GuestConversations.IgnoreQueryFilters()
            .Include(c => c.Messages)
            .FirstOrDefaultAsync(c => c.PropertyId == propertyId && c.BookingId == bookingId, ct);
        if (conversation is null) return false;

        if (await db.GuestConversationArchives.IgnoreQueryFilters().AnyAsync(a => a.BookingId == bookingId, ct))
        {
            log.LogWarning("La reserva {BookingId} ya tenía histórico de chat y aún le quedaban mensajes sueltos; se conservan.", bookingId);
            return false;
        }

        var messages = conversation.Messages
            .Select(m => new StoredMessage(m.Id, m.PropertyId, bookingId, m.Author, m.IsInternal, m.StaffUserId, m.StaffName, m.Body, m.SentAtUtc))
            .ToList();

        db.GuestConversationArchives.Add(new E.GuestConversationArchive
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            BookingId = bookingId,
            OpenedAtUtc = conversation.CreatedAtUtc,
            ClosedAtUtc = closedAtUtc,
            MessageCount = messages.Count,
            Transcript = ChatRules.Compress(messages)
        });

        db.GuestConversations.Remove(conversation);
        await db.SaveChangesAsync(ct);

        log.LogInformation("Chat archivado: reserva {BookingId} · {Count} mensajes.", bookingId, messages.Count);
        return true;
    }

    private static IQueryable<E.GuestMessage> Messages(AppDbContext db, Guid propertyId) =>
        db.GuestMessages.IgnoreQueryFilters().AsNoTracking().Where(m => m.PropertyId == propertyId);

    private static readonly System.Linq.Expressions.Expression<Func<E.GuestMessage, StoredMessage>> Project = m =>
        new StoredMessage(m.Id, m.PropertyId, m.Conversation!.BookingId, m.Author, m.IsInternal, m.StaffUserId, m.StaffName, m.Body, m.SentAtUtc);
}
