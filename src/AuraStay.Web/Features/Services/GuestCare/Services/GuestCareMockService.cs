using System.Security.Cryptography;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Features.Hospitality.Bookings.Services;
using AuraStay.Web.Features.Restaurant.Menus.Models;
using AuraStay.Web.Features.Restaurant.Menus.Services;
using AuraStay.Web.Features.Services.GuestCare.Models;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>Atención local por página; reutiliza los catálogos existentes y nunca escribe en SQL.</summary>
public sealed class GuestCareMockService(MenuMockService menus, BookingMockService bookings, TimeProvider? clock = null)
{
    private readonly TimeProvider _clock = clock ?? TimeProvider.System;
    private readonly List<InHouseStay> _stays = [];
    private readonly List<CareCatalogItem> _catalog = [];
    private readonly List<CareOrderRow> _orders = [];
    private readonly List<CareMessageRow> _messages = [];
    private readonly List<CareChargeRow> _charges = [];
    private bool _initialized;
    private int _nextCode = 145;
    private DateTimeOffset Now => _clock.GetUtcNow();

    /// <summary>
    /// Carga catálogo, estancias y ejemplos.
    /// </summary>
    /// <remarks>
    /// Con <paramref name="stays"/> (las reservas reales en casa) el mock solo
    /// pone los pedidos sobre ellas: los mensajes del chat ya viven en SQL.
    /// Sin ellas inventa tres estancias, como antes, para las pruebas.
    /// </remarks>
    public async Task InitializeAsync(IReadOnlyList<InHouseStay>? stays = null)
    {
        if (_initialized) return;
        foreach (var venue in (await menus.VenuesAsync()).Where(x => x.IsActive))
            foreach (var dish in (await menus.DishesAsync(venue.Id)).Where(x => x.IsAvailableToday))
                _catalog.Add(new("dish:" + dish.Id, dish.Name, dish.Price, CareCategory.Food, "Cocina", venue.Name));
        foreach (var addon in await bookings.GetAddonsAsync())
            _catalog.Add(new("addon:" + addon.Name, addon.Name == "Masaje en suite" ? "Masaje relajante 60 min" : addon.Name,
                addon.UnitPrice, CareCategory.Spa, "Spa", "Servicios premium · " + addon.Name));
        foreach (var name in new[] { "Toallas", "Limpieza", "Hielo", "Pedir cuenta", "Falla de luz / agua" })
            _catalog.Add(new("assist:" + name, name, 0, name.StartsWith("Falla") ? CareCategory.Maintenance : CareCategory.Assistance,
                name.StartsWith("Falla") ? "Mantenimiento" : name == "Pedir cuenta" ? "Recepción" : "Limpieza", "Asistencia rápida"));

        var today = DateOnly.FromDateTime(Now.ToLocalTime().DateTime);
        DateTimeOffset Checkout(int days) => new(today.AddDays(days).ToDateTime(new TimeOnly(12, 0), DateTimeKind.Local));
        if (stays is not null)
        {
            _stays.AddRange(stays);
            SeedOrders();
            _initialized = true;
            return;
        }
        _stays.AddRange([
            new(Guid.NewGuid(), "Suite Aura", "Roberto Méndez", "AUR-2026-0087", today.AddDays(-1), today.AddDays(2), Checkout(2), "4829"),
            new(Guid.NewGuid(), "Cabaña Coral", "Sofía Castro", "AUR-2026-0091", today, today.AddDays(3), Checkout(3), "7361"),
            new(Guid.NewGuid(), "Unidad Jardín", "Elena Ruiz", "AUR-2026-0092", today.AddDays(-2), today.AddDays(1), Checkout(1), "1954")]);
        SeedOrders();
        _messages.Add(new(Guid.NewGuid(), _stays[0].Id, Now.AddMinutes(-12), CareMessageKind.Guest, "Hola, ¿tienen servicio de masaje en la unidad?"));
        _messages.Add(new(Guid.NewGuid(), _stays[0].Id, Now.AddMinutes(-8), CareMessageKind.Staff, "Sí, Roberto. Podemos llevar tu servicio a la unidad."));
        _messages.Add(new(Guid.NewGuid(), _stays[0].Id, Now.AddMinutes(-2), CareMessageKind.Guest, "Ya envié el pedido con alimentos y bebidas. ¿Me confirman el masaje, por favor?", Read: false));
        _messages.Add(new(Guid.NewGuid(), _stays[1].Id, Now.AddMinutes(-1), CareMessageKind.Guest, "Estamos descansando, pueden dejar las toallas sin tocar.", Read: false));
        _messages.Add(new(Guid.NewGuid(), _stays[2].Id, Now.AddMinutes(-3), CareMessageKind.Internal, "Mantenimiento ya recibió el aviso. Revisar antes de las 16:00."));
        _initialized = true;
    }

    /// <summary>Los cinco pedidos de ejemplo, repartidos entre las estancias que haya.</summary>
    private void SeedOrders()
    {
        if (_stays.Count == 0) return;
        InHouseStay Stay(int index) => _stays[index % _stays.Count];
        var massage = _catalog.First(x => x.Key == "addon:Masaje en suite");
        var food = _catalog.FirstOrDefault(x => x.Name.Contains("Chilaquiles")) ?? _catalog.FirstOrDefault(x => x.Category == CareCategory.Food);
        var drink = _catalog.FirstOrDefault(x => x.Category == CareCategory.Food && x.Name.StartsWith("Agua de", StringComparison.OrdinalIgnoreCase));
        var sampleLines = new List<CareOrderLine> { Line(massage, 1) };
        if (food is not null) sampleLines.Add(Line(food, 2));
        if (drink is not null && drink.Key != food?.Key) sampleLines.Add(Line(drink, 2));
        SeedOrder("SRV-0142", Stay(0), CareChannel.Portal, CareBilling.Room, sampleLines.ToArray(), "Por favor, sin picante. El masaje a las 17:00.", Now.AddMinutes(-8));
        SeedOrder("SRV-0143", Stay(1), CareChannel.Portal, CareBilling.Free, [Line(_catalog.First(x => x.Name == "Toallas"), 2)], "Dejar en la puerta, por favor.", Now.AddMinutes(-5));
        SeedOrder("SRV-0144", Stay(2), CareChannel.Phone, CareBilling.Free, [Line(_catalog.First(x => x.Category == CareCategory.Maintenance), 1)], "La regadera no tiene agua caliente. Ext. 0.", Now.AddMinutes(-15), CareState.InProgress);
        var deliveredItem = food ?? massage;
        SeedOrder("SRV-0140", Stay(1), CareChannel.Phone, CareBilling.Room, [Line(deliveredItem, 1)], "Servicio entregado en la unidad.", Now.AddMinutes(-45), CareState.Delivered);
        var deliveredIndex = _orders.FindIndex(x => x.Code == "SRV-0140");
        _orders[deliveredIndex] = _orders[deliveredIndex] with { DeliveredAt = Now.AddMinutes(-20), ChargeReference = "CST-0140" };
        _charges.Add(new(_orders[deliveredIndex].Id, Stay(1).Id, deliveredItem.Price, Now.AddMinutes(-20), "CST-0140"));
        SeedOrder("SRV-0141", Stay(2), CareChannel.Phone, CareBilling.Free, [Line(_catalog.First(x => x.Name == "Hielo"), 1)], "Cancelado por el huésped antes de preparar.", Now.AddMinutes(-30), CareState.Cancelled);
    }
    private static CareOrderLine Line(CareCatalogItem item, int quantity) => new(item.Key, item.Name, item.Price, quantity, item.Category, item.Area);
    private void SeedOrder(string code, InHouseStay stay, CareChannel channel, CareBilling billing, IReadOnlyList<CareOrderLine> lines, string notes, DateTimeOffset at, CareState state = CareState.Received)
    {
        var order = new CareOrderRow(Guid.NewGuid(), code, stay.Id, at, channel, billing, lines, notes, State: state);
        _orders.Add(order);
        if (channel == CareChannel.Phone) _messages.Add(new(Guid.NewGuid(), stay.Id, at, CareMessageKind.Phone, "Llamada telefónica registrada · Ext. 0"));
        _messages.Add(new(Guid.NewGuid(), stay.Id, at, CareMessageKind.Order, notes, order.Id));
    }

    /// <summary>
    /// Sustituye las estancias por las que hay ahora en casa, sin tocar los pedidos.
    /// </summary>
    /// <remarks>El panel lo llama en cada refresco: entran check-ins nuevos y salen los check-outs.</remarks>
    public void SyncStays(IReadOnlyList<InHouseStay> stays)
    {
        _stays.Clear();
        _stays.AddRange(stays);
    }

    public Task<CareSnapshot> GetSnapshotAsync()
    {
        var conversations = _stays.Select(stay => new CareConversation(stay,
            _messages.Where(x => x.StayId == stay.Id).OrderBy(x => x.At).ToArray(),
            _messages.Count(x => x.StayId == stay.Id && x.Kind == CareMessageKind.Guest && !x.Read), _orders.Any(x => x.StayId == stay.Id && x.Active))).ToArray();
        var responseTimes = new List<double>();
        foreach (var conversation in conversations)
        {
            DateTimeOffset? pending = null;
            foreach (var message in conversation.Messages.Where(x => x.At.ToLocalTime().Date == Now.ToLocalTime().Date))
            {
                if (message.Kind == CareMessageKind.Guest) pending ??= message.At;
                else if (message.Kind == CareMessageKind.Staff && pending is { } at) { responseTimes.Add((message.At - at).TotalMinutes); pending = null; }
            }
        }
        return Task.FromResult(new CareSnapshot(conversations, _orders.Select(x => x with { Lines = x.Lines.ToArray() }).ToArray(), _catalog.ToArray(), _charges.ToArray(),
            new(conversations.Count(x => x.Unread > 0), _orders.Count(x => x.Active), responseTimes.Count == 0 ? 0 : (int)Math.Round(responseTimes.Average()),
                _charges.Where(x => x.At.ToLocalTime().Date == Now.ToLocalTime().Date).Sum(x => x.Amount))));
    }
    private InHouseStay RequireStay(Guid id) => _stays.FirstOrDefault(x => x.Id == id && x.HasAccess(Now))
        ?? throw new InvalidOperationException("La estancia ya no está en casa o su PIN ha caducado al check-out.");
    // Los pedidos dependen de que la estancia siga en casa, no del PIN: quien
    // tiene la salida vencida y aún no hace el check-out puede pedir hielo por
    // teléfono aunque ya no pueda entrar al portal.
    private InHouseStay RequireInHouse(Guid id) => _stays.FirstOrDefault(x => x.Id == id && x.CheckedIn)
        ?? throw new InvalidOperationException("La estancia ya no está en casa.");
    public Task MarkReadAsync(Guid stayId)
    {
        for (var i = 0; i < _messages.Count; i++) if (_messages[i].StayId == stayId && !_messages[i].Read) _messages[i] = _messages[i] with { Read = true };
        return Task.CompletedTask;
    }
    public Task SendAsync(Guid stayId, string text, bool internalNote)
    {
        RequireStay(stayId);
        var cleaned = CleanMessage(text);
        _messages.Add(new(Guid.NewGuid(), stayId, Now, internalNote ? CareMessageKind.Internal : CareMessageKind.Staff, cleaned));
        return Task.CompletedTask;
    }
    private static string CleanMessage(string text)
    {
        if (text.Length > 1000) throw new InvalidOperationException("El mensaje admite hasta 1000 caracteres.");
        return InputSanitizer.Text(text, 1000) ?? throw new InvalidOperationException("Escribe un mensaje antes de enviarlo.");
    }
    public Task ReceiveGuestAsync(Guid stayId, string pin, string text)
    {
        var stay = RequireStay(stayId);
        if (stay.Pin != pin) throw new InvalidOperationException("PIN inválido o reemplazado. Solicita uno nuevo en recepción.");
        _messages.Add(new(Guid.NewGuid(), stayId, Now, CareMessageKind.Guest, CleanMessage(text), Read: false));
        return Task.CompletedTask;
    }
    public Task<IReadOnlyList<CareMessageRow>> GetPortalMessagesAsync(Guid stayId, string pin)
    {
        if (RequireStay(stayId).Pin != pin) throw new InvalidOperationException("PIN inválido o reemplazado.");
        return Task.FromResult<IReadOnlyList<CareMessageRow>>(_messages.Where(x => x.StayId == stayId && x.Kind != CareMessageKind.Internal).OrderBy(x => x.At).ToArray());
    }
    public Task<string> RegeneratePinAsync(Guid stayId)
    {
        RequireStay(stayId);
        var index = _stays.FindIndex(x => x.Id == stayId);
        string pin;
        do { pin = RandomNumberGenerator.GetInt32(1000, 10000).ToString(); } while (_stays.Any(x => x.Pin == pin));
        _stays[index] = _stays[index] with { Pin = pin };
        return Task.FromResult(pin);
    }
    public Task CheckoutAsync(Guid stayId)
    {
        var index = _stays.FindIndex(x => x.Id == stayId);
        if (index < 0) throw new InvalidOperationException("Estancia inexistente.");
        _stays[index] = _stays[index] with { CheckedIn = false, Pin = "" };
        return Task.CompletedTask;
    }
    public Task<CareOrderRow> CreateOrderAsync(CareOrderDraft draft)
    {
        var stay = RequireInHouse(draft.StayId);
        if (!Enum.IsDefined(draft.Channel) || !Enum.IsDefined(draft.Billing)) throw new InvalidOperationException("Selecciona canal y forma de cobro válidos.");
        var lines = new List<CareOrderLine>();
        foreach (var (key, count) in draft.Quantities)
        {
            if (count is < 1 or > 20) throw new InvalidOperationException("Cada cantidad debe estar entre 1 y 20.");
            var item = _catalog.FirstOrDefault(x => x.Key == key) ?? throw new InvalidOperationException("Un servicio ya no está disponible en su catálogo.");
            lines.Add(Line(item, count));
        }
        if (lines.Count == 0 || lines.Count > 30) throw new InvalidOperationException("Añade entre 1 y 30 servicios al pedido.");
        var total = lines.Sum(x => x.Total);
        if (total > 0 && draft.Billing == CareBilling.Free) throw new InvalidOperationException("Un consumo con precio no puede registrarse sin costo.");
        DateTimeOffset? scheduled = null;
        if (draft.Scheduled)
        {
            if (draft.ScheduledAt is not { } date) throw new InvalidOperationException("Indica la fecha y hora de entrega.");
            scheduled = new DateTimeOffset(DateTime.SpecifyKind(date, DateTimeKind.Local));
            if (scheduled <= Now || scheduled >= stay.CheckoutAt) throw new InvalidOperationException("Programa la entrega después de ahora y antes del check-out.");
        }
        var order = new CareOrderRow(Guid.NewGuid(), $"SRV-{_nextCode++:0000}", stay.Id, Now, draft.Channel,
            total == 0 ? CareBilling.Free : draft.Billing, lines.ToArray(), InputSanitizer.Text(draft.Notes, 1000) ?? "", scheduled);
        _orders.Add(order);
        if (draft.Channel == CareChannel.Phone) _messages.Add(new(Guid.NewGuid(), stay.Id, Now, CareMessageKind.Phone, "Llamada telefónica registrada · Ext. 0"));
        _messages.Add(new(Guid.NewGuid(), stay.Id, Now, CareMessageKind.Order, order.Notes, order.Id));
        _messages.Add(new(Guid.NewGuid(), stay.Id, Now, CareMessageKind.Internal, "Aviso al área responsable: " + order.Areas));
        return Task.FromResult(order);
    }
    public Task AdvanceAsync(Guid id, CareState expected, bool chargeConfirmed = false)
    {
        var index = _orders.FindIndex(x => x.Id == id);
        if (index < 0) throw new InvalidOperationException("El pedido ya no existe.");
        var order = _orders[index];
        if (order.State != expected || !order.Active) throw new InvalidOperationException("El pedido ya cambió de estado. Revisa la bandeja actualizada.");
        RequireInHouse(order.StayId);
        var delivered = order.State == CareState.InProgress;
        if (delivered && order.Total > 0 && !chargeConfirmed) throw new InvalidOperationException("Confirma el cargo o el cobro antes de entregar.");
        if (delivered && order.ScheduledAt > Now) throw new InvalidOperationException("Aún no llega la hora programada de este servicio.");
        string? charge = null;
        if (delivered && order.Billing == CareBilling.Room && order.Total > 0)
        {
            charge = "CST-" + order.Code[4..];
            if (_charges.Any(x => x.OrderId == id)) throw new InvalidOperationException("Este cargo ya está registrado en la estancia.");
            _charges.Add(new(id, order.StayId, order.Total, Now, charge));
        }
        _orders[index] = order with { State = delivered ? CareState.Delivered : CareState.InProgress, DeliveredAt = delivered ? Now : null, ChargeReference = charge };
        _messages.Add(new(Guid.NewGuid(), order.StayId, Now, CareMessageKind.System,
            $"{order.Code} · {(delivered ? "Entregada" : "En proceso")}{(charge is null ? "" : $" · Cargo {charge}: {order.Total:0.00}")}"));
        return Task.CompletedTask;
    }
    public Task CancelAsync(Guid id, string reason)
    {
        var index = _orders.FindIndex(x => x.Id == id);
        if (index < 0 || !_orders[index].Active) throw new InvalidOperationException("Solo se puede cancelar un pedido activo.");
        var clean = InputSanitizer.Text(reason, 300) ?? throw new InvalidOperationException("Indica el motivo de cancelación.");
        var order = _orders[index];
        _orders[index] = order with { State = CareState.Cancelled };
        _messages.Add(new(Guid.NewGuid(), order.StayId, Now, CareMessageKind.System, $"{order.Code} · Cancelado: {clean}"));
        return Task.CompletedTask;
    }
}
