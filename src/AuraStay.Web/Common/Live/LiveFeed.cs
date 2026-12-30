namespace AuraStay.Web.Common.Live;

/// <summary>Avisa a las pantallas abiertas de una propiedad que algo cambió, para que relean. No lleva datos. Singleton.</summary>
public sealed class LiveFeed(ILogger<LiveFeed> log)
{
    /// <summary>Hay avisos nuevos en la campana.</summary>
    public const string Alerts = "alerts";

    /// <summary>Cambió la comanda de una mesa.</summary>
    public const string Tables = "tables";

    private readonly Lock _gate = new();
    private readonly List<Subscription> _subscriptions = [];

    /// <summary>Escucha un tema de la propiedad hasta que se suelte lo que devuelve.</summary>
    public IDisposable Subscribe(Guid propertyId, string topic, object owner, Func<Task> handler)
    {
        var subscription = new Subscription(this, propertyId, topic, owner, handler);
        lock (_gate) _subscriptions.Add(subscription);
        return subscription;
    }

    /// <summary>Avisa sin esperar a las pantallas. Quien lo provocó, <paramref name="except"/>, ya tiene lo nuevo y no se avisa.</summary>
    public void Publish(Guid propertyId, string topic, object? except = null)
    {
        Subscription[] targets;
        lock (_gate) targets = [.. _subscriptions.Where(s => s.PropertyId == propertyId && s.Topic == topic && !ReferenceEquals(s.Owner, except))];

        foreach (var target in targets)
            _ = Task.Run(() => RunAsync(target));
    }

    private async Task RunAsync(Subscription target)
    {
        try
        {
            await target.Handler();
        }
        catch (Exception ex)
        {
            log.LogWarning(ex, "Una pantalla no pudo ponerse al día con {Topic}.", target.Topic);
        }
    }

    private void Remove(Subscription subscription)
    {
        lock (_gate) _subscriptions.Remove(subscription);
    }

    private sealed record Subscription(LiveFeed Feed, Guid PropertyId, string Topic, object Owner, Func<Task> Handler) : IDisposable
    {
        public void Dispose() => Feed.Remove(this);
    }
}
