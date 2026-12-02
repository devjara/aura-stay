using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>Pedidos del portal compartidos entre circuitos, sin cargos ni escrituras en Pagos.</summary>
public sealed class GuestOrderMemoryStore(IChatBroadcaster broadcaster, TimeProvider clock)
{
    private readonly Lock _gate = new();
    private readonly Dictionary<Guid, (Guid Property, CareOrderRow Order)> _orders = [];
    private readonly Dictionary<(Guid Property, Guid Booking, Guid Command), Guid> _commands = [];
    private int _nextCode = 8000;

    public Task<IReadOnlyList<CareOrderRow>> GetAsync(Guid propertyId, IReadOnlyCollection<Guid> bookings)
    {
        lock (_gate) return Task.FromResult<IReadOnlyList<CareOrderRow>>(_orders.Values
            .Where(x => x.Property == propertyId && bookings.Contains(x.Order.StayId))
            .Select(x => x.Order with { Lines = x.Order.Lines.ToArray() }).OrderBy(x => x.CreatedAt).ToArray());
    }

    public async Task<CareOrderRow> CreateAsync(Guid propertyId, InHouseStay stay, Guid command,
        IReadOnlyList<CareCatalogItem> catalog, CareOrderDraft draft)
    {
        CareOrderRow order;
        lock (_gate)
        {
            if (!stay.HasAccess(clock.GetUtcNow()) || draft.StayId != stay.Id || command == Guid.Empty)
                throw new InvalidOperationException("La estancia ya no tiene acceso. Solicita apoyo en recepción.");
            var key = (propertyId, stay.Id, command);
            if (_commands.TryGetValue(key, out var existing)) return _orders[existing].Order;
            if (draft.Quantities.Count is < 1 or > 30) throw new InvalidOperationException("Selecciona entre 1 y 30 servicios.");
            var lines = draft.Quantities.Select(pair =>
            {
                var item = catalog.FirstOrDefault(x => x.Key == pair.Key) ?? throw new InvalidOperationException("Un servicio ya no está disponible.");
                if (pair.Value is < 1 or > 20) throw new InvalidOperationException("Cada servicio admite entre 1 y 20 unidades.");
                return new CareOrderLine(item.Key, item.Name, item.Price, pair.Value, item.Category, item.Area);
            }).ToArray();
            DateTimeOffset? scheduled = null;
            if (draft.Scheduled)
            {
                if (draft.ScheduledAt is not { } date) throw new InvalidOperationException("Selecciona la hora de entrega.");
                scheduled = new DateTimeOffset(DateTime.SpecifyKind(date, DateTimeKind.Local));
                if (scheduled <= clock.GetUtcNow() || scheduled >= stay.CheckoutAt) throw new InvalidOperationException("La entrega debe ser después de ahora y antes de tu salida.");
            }
            if (draft.Notes.Length > 500) throw new InvalidOperationException("Las indicaciones admiten hasta 500 caracteres.");
            order = new(Guid.CreateVersion7(), $"SRV-{++_nextCode:0000}", stay.Id, clock.GetUtcNow(), CareChannel.Portal,
                lines.Sum(x => x.Total) == 0 ? CareBilling.Free : CareBilling.Room, lines,
                InputSanitizer.Text(draft.Notes, 500) ?? "", scheduled);
            _orders.Add(order.Id, (propertyId, order));
            _commands.Add(key, order.Id);
        }
        await NotifyAsync(propertyId, order);
        return order;
    }

    public async Task AdvanceAsync(Guid propertyId, InHouseStay stay, Guid id, CareState expected, bool confirmed)
    {
        CareOrderRow updated;
        lock (_gate)
        {
            if (!_orders.TryGetValue(id, out var row) || row.Property != propertyId || row.Order.StayId != stay.Id || !stay.CheckedIn)
                throw new InvalidOperationException("El pedido ya no está disponible para esta estancia.");
            var order = row.Order;
            if (!order.Active || order.State != expected) throw new InvalidOperationException("El pedido cambió de estado. Revisa la bandeja.");
            var delivering = order.State == CareState.InProgress;
            if (delivering && order.Total > 0 && !confirmed) throw new InvalidOperationException("Confirma la entrega antes de continuar.");
            if (delivering && order.ScheduledAt > clock.GetUtcNow()) throw new InvalidOperationException("Aún no llega la hora programada.");
            updated = order with { State = delivering ? CareState.Delivered : CareState.InProgress, DeliveredAt = delivering ? clock.GetUtcNow() : null };
            _orders[id] = (propertyId, updated);
        }
        await NotifyAsync(propertyId, updated);
    }

    public async Task CancelAsync(Guid propertyId, Guid id, string reason)
    {
        CareOrderRow updated;
        lock (_gate)
        {
            if (string.IsNullOrWhiteSpace(InputSanitizer.Text(reason, 300))) throw new InvalidOperationException("Indica un motivo de cancelación.");
            if (!_orders.TryGetValue(id, out var row) || row.Property != propertyId || !row.Order.Active)
                throw new InvalidOperationException("El pedido ya no se puede cancelar.");
            updated = row.Order with { State = CareState.Cancelled, Notes = $"{row.Order.Notes}\nCancelación: {InputSanitizer.Text(reason, 300)}".Trim() };
            _orders[id] = (propertyId, updated);
        }
        await NotifyAsync(propertyId, updated);
    }

    private Task NotifyAsync(Guid propertyId, CareOrderRow order) => broadcaster.PublishAsync(new(propertyId, order.StayId, order.Id, ChatAuthor.System, false));
}
