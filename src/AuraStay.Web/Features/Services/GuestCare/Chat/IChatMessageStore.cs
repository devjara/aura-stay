using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>
/// Dónde viven los mensajes del chat.
/// </summary>
/// <remarks>
/// <para>
/// Hoy hay una sola implementación, <see cref="SqlChatMessageStore"/>. La
/// interfaz deja la puerta abierta a otro motor sin tocar el panel ni el
/// portal: MongoDB entra solo si la prueba de carga lo justifica
/// (<c>guestcarechat.md</c>, sección 4).
/// </para>
/// <para>
/// <b>Todo método recibe la propiedad</b> y la aplica él mismo. El portal del
/// huésped no tiene sesión de personal, así que no puede apoyarse en los
/// filtros globales. La propiedad la decide siempre el servidor: la sesión del
/// personal o la reserva que resolvió el PIN.
/// </para>
/// </remarks>
public interface IChatMessageStore
{
    /// <summary>
    /// Guarda un mensaje y abre la conversación si aún no existe.
    /// </summary>
    /// <returns><c>false</c> si ya había un mensaje con ese id: un reintento no duplica.</returns>
    Task<bool> AppendAsync(StoredMessage message, CancellationToken ct = default);

    /// <summary>El hilo de una estancia, en orden. Sin las notas internas si lo pide el portal.</summary>
    Task<IReadOnlyList<StoredMessage>> GetMessagesAsync(Guid propertyId, Guid bookingId, bool includeInternal, CancellationToken ct = default);

    /// <summary>Los mensajes de varias estancias enviados desde una fecha, para los indicadores.</summary>
    Task<IReadOnlyList<StoredMessage>> GetMessagesSinceAsync(Guid propertyId, IReadOnlyCollection<Guid> bookingIds, DateTime sinceUtc, CancellationToken ct = default);

    /// <summary>Último mensaje y no leídos del personal, por estancia.</summary>
    Task<IReadOnlyList<ConversationState>> GetStatesAsync(Guid propertyId, IReadOnlyCollection<Guid> bookingIds, CancellationToken ct = default);

    /// <summary>Marca como leído hasta ahora, por el lado que lee.</summary>
    Task MarkReadAsync(Guid propertyId, Guid bookingId, ChatAuthor reader, DateTime atUtc, CancellationToken ct = default);

    /// <summary>Cuántos mensajes mandó el huésped desde un instante: el límite contra abuso.</summary>
    Task<int> CountGuestMessagesSinceAsync(Guid propertyId, Guid bookingId, DateTime sinceUtc, CancellationToken ct = default);

    /// <summary>
    /// Pasa el hilo de una estancia al histórico y borra sus filas sueltas, en
    /// una sola transacción.
    /// </summary>
    /// <returns><c>false</c> si no había conversación o ya estaba archivada.</returns>
    Task<bool> ArchiveAsync(Guid propertyId, Guid bookingId, DateTime closedAtUtc, CancellationToken ct = default);
}
