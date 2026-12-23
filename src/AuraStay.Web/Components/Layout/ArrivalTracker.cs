using AuraStay.Web.Features.Notifications.Center.Models;

namespace AuraStay.Web.Components.Layout;

/// <summary>
/// Los avisos de la campana que llegaron mientras la pestaña estaba abierta, para
/// el panel «Acaban de llegar». De la primera lectura solo entra lo muy reciente.
/// </summary>
public sealed class ArrivalTracker
{
    /// <summary>Cuántas llegadas se enseñan; el resto solo cuenta.</summary>
    public const int Visible = 3;

    /// <summary>Lo reciente que ha de ser un aviso para entrar en la primera lectura.</summary>
    public static readonly TimeSpan JustArrived = TimeSpan.FromMinutes(2);

    private readonly List<AlertCard> _items = [];
    private HashSet<Guid>? _known;

    /// <summary>Las llegadas, de la más nueva a la más vieja.</summary>
    public IReadOnlyList<AlertCard> Items => _items;

    public IEnumerable<AlertCard> Shown => _items.Take(Visible);

    /// <summary>
    /// Pone al día la lista con la última lectura de la campana y devuelve cuántas
    /// llegadas son nuevas. Lo que ya se leyó o desapareció de la campana sale del panel.
    /// </summary>
    public int Observe(IReadOnlyList<AlertCard> alerts, DateTime nowUtc)
    {
        _known ??= [.. alerts.Where(a => a.CreatedAtUtc < nowUtc - JustArrived).Select(a => a.Id)];

        var current = alerts.ToDictionary(a => a.Id);

        _items.RemoveAll(a => !current.TryGetValue(a.Id, out var now) || now.IsRead);
        for (var i = 0; i < _items.Count; i++)
            _items[i] = current[_items[i].Id];

        var fresh = alerts.Where(a => _known.Add(a.Id) && !a.IsRead).OrderByDescending(a => a.CreatedAtUtc).ToList();
        _items.InsertRange(0, fresh);

        return fresh.Count;
    }

    public void Remove(Guid id) => _items.RemoveAll(a => a.Id == id);

    public void Clear() => _items.Clear();
}
