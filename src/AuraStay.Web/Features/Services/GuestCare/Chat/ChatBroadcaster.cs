using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Services.GuestCare.Chat;

/// <summary>
/// Qué clase de cambio avisa un <see cref="ChatEvent"/>.
/// </summary>
/// <remarks>
/// Sin esto, un pedido que acaba de nacer y un PIN revocado llegaban igual
/// (<c>ChatAuthor.System</c>), y quien escucha no podía decidir si suena la
/// campana o no.
/// </remarks>
public enum ChatEventKind
{
    /// <summary>Un mensaje nuevo en el hilo.</summary>
    Message,

    /// <summary>El huésped pidió un servicio desde el portal.</summary>
    OrderPlaced,

    /// <summary>Recepción movió o canceló un pedido.</summary>
    OrderUpdated,

    /// <summary>El acceso del portal cambió: PIN nuevo, o la estancia dejó de estar en casa.</summary>
    Session
}

/// <summary>Aviso de que un hilo cambió. Lleva ids, nunca el texto: quien lo recibe relee.</summary>
public sealed record ChatEvent(Guid PropertyId, Guid BookingId, Guid MessageId, ChatAuthor Author, bool IsInternal,
    ChatEventKind Kind = ChatEventKind.Message);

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

    /// <summary>
    /// Cuánto espera quien publica a que las pantallas terminen.
    /// </summary>
    /// <remarks>
    /// Una pestaña recargada deja su circuito anterior desconectado pero vivo
    /// unos minutos, y todavía suscrito: su llamada a JavaScript espera hasta el
    /// plazo de Blazor, un minuto. Esperarla entera colgaba a la recepción que
    /// acababa de crear un pedido. Pasado este plazo, la pantalla lenta sigue en
    /// segundo plano y quien publica vuelve.
    /// </remarks>
    public TimeSpan Patience { get; init; } = TimeSpan.FromSeconds(2);

    public async Task PublishAsync(ChatEvent chatEvent)
    {
        Subscription[] targets;
        lock (_gate) targets = [.. _subscriptions.Where(s => s.Filter(chatEvent))];

        // Una pantalla que falla no puede impedir que las demás se enteren.
        var all = Task.WhenAll(targets.Select(async s =>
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

        if (await Task.WhenAny(all, Task.Delay(Patience)) != all)
            log.LogInformation("Una pantalla tarda en procesar el aviso del mensaje {MessageId}; se sigue sin esperarla.", chatEvent.MessageId);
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
