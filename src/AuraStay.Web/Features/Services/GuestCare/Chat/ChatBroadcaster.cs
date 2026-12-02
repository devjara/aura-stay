using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>Aviso de que un hilo cambió. Lleva ids, nunca el texto: quien lo recibe relee.</summary>
public sealed record ChatEvent(Guid PropertyId, Guid BookingId, Guid MessageId, ChatAuthor Author, bool IsInternal);

/// <summary>
/// Reparte los avisos del chat a las pantallas abiertas: el panel y el portal.
/// </summary>
/// <remarks>
/// <para>
/// El panel y el portal son circuitos de Blazor Server, que ya viajan por
/// SignalR. Para avisar entre circuitos del mismo proceso basta este
/// repartidor en memoria, y no hace falta un Hub aparte.
/// </para>
/// <para>
/// <b>Con varias instancias</b> (nube con escalado) un aviso tiene que
/// cruzar procesos. Ahí se sustituye la implementación por una sobre Redis
/// pub/sub o Azure SignalR, sin tocar el panel ni el portal
/// (<c>guestcarechat.md</c>, sección 7).
/// </para>
/// </remarks>
public interface IChatBroadcaster
{
    /// <summary>
    /// Se suscribe a los avisos que pasen el filtro.
    /// </summary>
    /// <remarks>
    /// El filtro lo pone el servidor a partir de la sesión: la propiedad del
    /// personal, o la reserva y «sin notas internas» del portal.
    /// </remarks>
    IDisposable Subscribe(Func<ChatEvent, bool> filter, Func<ChatEvent, Task> handler);

    Task PublishAsync(ChatEvent chatEvent);
}

/// <summary>El repartidor de un solo proceso. Singleton.</summary>
public sealed class InMemoryChatBroadcaster(ILogger<InMemoryChatBroadcaster> log) : IChatBroadcaster
{
    private readonly Lock _gate = new();
    private readonly List<Subscription> _subscriptions = [];

    public IDisposable Subscribe(Func<ChatEvent, bool> filter, Func<ChatEvent, Task> handler)
    {
        var subscription = new Subscription(this, filter, handler);
        lock (_gate) _subscriptions.Add(subscription);
        return subscription;
    }

    public async Task PublishAsync(ChatEvent chatEvent)
    {
        Subscription[] targets;
        lock (_gate) targets = [.. _subscriptions.Where(s => s.Filter(chatEvent))];

        // Una pantalla que falla no puede impedir que las demás se enteren.
        await Task.WhenAll(targets.Select(async s =>
        {
            try
            {
                await s.Handler(chatEvent);
            }
            catch (Exception ex)
            {
                log.LogWarning(ex, "Una pantalla no pudo procesar el aviso del mensaje {MessageId}.", chatEvent.MessageId);
            }
        }));
    }

    /// <summary>Cuántas pantallas escuchan ahora. Para las pruebas.</summary>
    public int Count
    {
        get { lock (_gate) return _subscriptions.Count; }
    }

    private void Remove(Subscription subscription)
    {
        lock (_gate) _subscriptions.Remove(subscription);
    }

    private sealed class Subscription(InMemoryChatBroadcaster owner, Func<ChatEvent, bool> filter, Func<ChatEvent, Task> handler) : IDisposable
    {
        public Func<ChatEvent, bool> Filter { get; } = filter;
        public Func<ChatEvent, Task> Handler { get; } = handler;
        public void Dispose() => owner.Remove(this);
    }
}
