using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>
/// Los pedidos de servicio en <c>ops.ServiceOrders</c>, y lo que cargan al folio. Cada operación abre su propio contexto.
/// </summary>
public sealed class GuestOrderStore(IDbContextFactory<AppDbContext> dbFactory, IChatBroadcaster broadcaster, TimeProvider clock,
    ILogger<GuestOrderStore> log)
{
    /// <summary>Cuántas veces se reintenta un folio que otro acaba de tomar.</summary>
    private const int CodeAttempts = 4;

    /// <summary>Violación de índice único de SQL Server: clave duplicada.</summary>
    private static readonly int[] Duplicate = [2601, 2627];

    /// <summary>Lo que se puede teclear en recepción. Stripe y Mercado Pago llegan por webhook.</summary>
    private static readonly PaymentProvider[] DeskMethods =
        [PaymentProvider.Cash, PaymentProvider.Transfer, PaymentProvider.PosTerminal];

    /// <summary>Los pedidos de unas estancias, el más antiguo primero.</summary>
    public async Task<IReadOnlyList<CareOrderRow>> GetAsync(
        Guid propertyId, IReadOnlyCollection<Guid> bookings, CancellationToken ct = default)
    {
        if (bookings.Count == 0) return [];

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await Query(db, propertyId)
            .AsNoTracking()
            .Where(o => bookings.Contains(o.BookingId))
            .Include(o => o.Lines)
            .OrderBy(o => o.CreatedAtUtc)
            .ToListAsync(ct);

        return [.. rows.Select(ServiceOrderMapping.ToRow)];
    }

    /// <summary>Un pedido suelto, para releerlo después de moverlo.</summary>
    public async Task<CareOrderRow?> FindAsync(Guid propertyId, Guid id, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var row = await Query(db, propertyId).AsNoTracking().Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        return row is null ? null : ServiceOrderMapping.ToRow(row);
    }

    /// <summary>
    /// Registra un pedido.
    /// </summary>
    public async Task<CareOrderRow> CreateAsync(Guid propertyId, InHouseStay stay, Guid command,
        IReadOnlyList<CareCatalogItem> catalog, CareOrderDraft draft, ServiceOrderChannel channel,
        Guid? staffUserId, Func<CareOrderRow, Task>? onPlaced = null, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();

        ServiceOrderRules.RequirePlaceable(stay, draft, command, now);

        var lines = ServiceOrderRules.Lines(catalog, draft);
        var scheduled = ServiceOrderRules.Scheduled(draft, stay, now);
        var notes = ServiceOrderRules.Notes(draft.Notes);
        var total = Math.Round(lines.Sum(x => x.Total), 2);
        var billing = ServiceOrderRules.Billing(total, draft.Billing, channel);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (await ByCommandAsync(db, propertyId, stay.Id, command, ct) is { } repeated) return repeated;

        var responsibles = channel == ServiceOrderChannel.Portal ? [] : draft.Responsibles;
        await RequireStaffAsync(db, propertyId, responsibles.Values, ct);

        for (var attempt = 1; ; attempt++)
        {
            var order = new E.ServiceOrder
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                BookingId = stay.Id,
                Code = await NextCodeAsync(db, propertyId, ct),
                CommandId = command,
                Channel = channel,
                Billing = billing,
                State = ServiceOrderState.Received,
                Notes = notes,
                ScheduledAtUtc = scheduled?.UtcDateTime,
                Total = total,
                CreatedByUserId = channel == ServiceOrderChannel.Portal ? null : staffUserId,
                CreatedAtUtc = now.UtcDateTime
            };

            foreach (var line in lines)
            {
                order.Lines.Add(new E.ServiceOrderLine
                {
                    Id = Guid.CreateVersion7(),
                    PropertyId = propertyId,
                    ServiceOrderId = order.Id,
                    CatalogKey = line.CatalogKey,
                    Name = line.Name,
                    Category = line.Category.Name,
                    CategoryTone = line.Category.Tone,
                    Area = line.Area,
                    AssignedToUserId = responsibles.TryGetValue(line.Area, out var person) ? person : null,
                    UnitPrice = line.UnitPrice,
                    Quantity = line.Quantity,
                    LineTotal = Math.Round(line.Total, 2)
                });
            }

            db.ServiceOrders.Add(order);

            try
            {
                await db.SaveChangesAsync(ct);

                var placed = ServiceOrderMapping.ToRow(order);

                if (onPlaced is not null) await onPlaced(placed);

                await NotifyAsync(propertyId, placed, ChatEventKind.OrderPlaced);
                return placed;
            }
            catch (DbUpdateException ex) when (IsDuplicate(ex))
            {
                db.ChangeTracker.Clear();

                if (await ByCommandAsync(db, propertyId, stay.Id, command, ct) is { } winner) return winner;

                if (attempt >= CodeAttempts)
                {
                    log.LogError(ex, "No se pudo asignar folio de pedido en la propiedad {PropertyId} tras {Attempts} intentos.",
                        propertyId, attempt);

                    throw new InvalidOperationException("No se pudo registrar el pedido. Inténtalo de nuevo.");
                }

                log.LogWarning("Folio de pedido repetido en la propiedad {PropertyId}; reintento {Attempt}.", propertyId, attempt);
            }
        }
    }

    /// <summary>
    /// Mueve un pedido al estado siguiente, y al entregar escribe el dinero.
    /// </summary>
    public async Task<CareDelivery> AdvanceAsync(Guid propertyId, InHouseStay stay, Guid id, CareState expected,
        bool confirmed, Guid? staffUserId, CareCollection? collection = null, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var order = await Query(db, propertyId).Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new InvalidOperationException("El pedido ya no está disponible para esta estancia.");

        var (next, delivering) = ServiceOrderRules.Advance(ServiceOrderMapping.ToRow(order), stay, expected, confirmed, now);

        order.State = next;

        if (!delivering)
        {
            await SaveAsync(db, ct);
            var moved = ServiceOrderMapping.ToRow(order);
            await NotifyAsync(propertyId, moved, ChatEventKind.OrderUpdated);
            return new CareDelivery(moved, 0m, null, null);
        }

        order.DeliveredAtUtc = now.UtcDateTime;
        order.ClosedByUserId = staffUserId;

        var charge = ServiceOrderRules.FolioCharge(order.Billing, order.Total);
        Guid? paymentId = null;

        if (charge > 0m)
        {
            var booking = await db.Bookings.IgnoreQueryFilters()
                .FirstOrDefaultAsync(b => b.Id == order.BookingId && b.PropertyId == propertyId, ct)
                ?? throw new InvalidOperationException("La reserva del pedido ya no existe.");

            if (booking.Status == BookingStatus.Cancelled)
                throw new InvalidOperationException("La reserva está cancelada: el pedido solo se puede cancelar.");

            booking.ServicesAmount = Math.Round(booking.ServicesAmount + charge, 2);
            booking.TotalAmount = Math.Round(booking.TotalAmount + charge, 2);
            booking.UpdatedAtUtc = now.UtcDateTime;

            order.ChargeReference = order.Code;

            if (collection is { } received)
            {
                if (!DeskMethods.Contains(received.Method))
                    throw new InvalidOperationException("En recepción solo se cobra en efectivo, por transferencia o con terminal.");

                var payment = new E.Payment
                {
                    Id = Guid.CreateVersion7(),
                    PropertyId = propertyId,
                    BookingId = booking.Id,
                    Provider = received.Method,

                    ProviderEventId = null,
                    ProviderPaymentRef = Common.Input.InputSanitizer.Text(received.Reference ?? "", 150),

                    PaymentType = PaymentType.Balance,
                    Amount = charge,
                    Currency = booking.Currency,
                    Status = PaymentStatus.Succeeded,
                    RecordedByUserId = staffUserId,
                    PaidAtUtc = now.UtcDateTime,

                    CashShiftId = await Hospitality.Payments.Services.CashShiftStamp.RequireAsync(
                        db, propertyId, staffUserId, received.Method, ct)
                };

                db.Payments.Add(payment);

                booking.PaidAmount = Math.Round(booking.PaidAmount + charge, 2);

                order.PaymentId = payment.Id;
                paymentId = payment.Id;
            }
        }

        await SaveAsync(db, ct);

        var delivered = ServiceOrderMapping.ToRow(order);

        log.LogInformation("Pedido {Code} entregado en la reserva {BookingId}; cargo {Charge} y cobro {PaymentId}.",
            delivered.Code, order.BookingId, charge, paymentId);

        await NotifyAsync(propertyId, delivered, ChatEventKind.OrderUpdated);

        return new CareDelivery(delivered, charge, order.ChargeReference, paymentId);
    }

    /// <summary>El equipo de la propiedad. Quien se dio de baja viene para poder nombrarlo, no para elegirlo.</summary>
    public async Task<IReadOnlyList<CareStaff>> StaffAsync(Guid propertyId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId)
            .OrderBy(u => u.FullName)
            .Select(u => new CareStaff(u.Id, u.FullName, u.IsActive))
            .ToListAsync(ct);
    }

    /// <summary>
    /// Pone o quita al responsable de un área del pedido. Devuelve el pedido y si cambió algo.
    /// </summary>
    public async Task<(CareOrderRow Order, bool Changed)> AssignAsync(Guid propertyId, Guid id, string area, Guid? userId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var order = await Query(db, propertyId).Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new InvalidOperationException("El pedido ya no está disponible.");

        if (order.State is not (ServiceOrderState.Received or ServiceOrderState.InProgress))
            throw new InvalidOperationException("El pedido ya se cerró: no se puede cambiar de responsable.");

        var lines = order.Lines.Where(l => l.Area == area).ToList();
        if (lines.Count == 0)
            throw new InvalidOperationException("Ese pedido no lleva nada de esa área.");

        if (lines.All(l => l.AssignedToUserId == userId))
            return (ServiceOrderMapping.ToRow(order), false);

        if (userId is { } person)
            await RequireStaffAsync(db, propertyId, [person], ct);

        foreach (var line in lines)
            line.AssignedToUserId = userId;

        await SaveAsync(db, ct);

        var assigned = ServiceOrderMapping.ToRow(order);
        await NotifyAsync(propertyId, assigned, ChatEventKind.OrderUpdated);
        return (assigned, true);
    }

    private static async Task RequireStaffAsync(AppDbContext db, Guid propertyId, IEnumerable<Guid> people, CancellationToken ct)
    {
        var ids = people.Distinct().ToArray();
        if (ids.Length == 0) return;

        var found = await db.Users.IgnoreQueryFilters().CountAsync(u => ids.Contains(u.Id) && u.PropertyId == propertyId && u.IsActive, ct);
        if (found != ids.Length)
            throw new InvalidOperationException("Esa persona ya no está activa. Elige a otra.");
    }

    /// <summary>
    /// Cancela un pedido activo, con motivo.
    /// </summary>
    public async Task<CareOrderRow> CancelAsync(Guid propertyId, Guid id, string reason, Guid? staffUserId,
        CancellationToken ct = default)
    {
        var motive = ServiceOrderRules.Reason(reason);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var order = await Query(db, propertyId).Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new InvalidOperationException("El pedido ya no se puede cancelar.");

        if (order.State is not (ServiceOrderState.Received or ServiceOrderState.InProgress))
            throw new InvalidOperationException("El pedido ya no se puede cancelar.");

        order.State = ServiceOrderState.Cancelled;
        order.CancelReason = motive;
        order.CancelledAtUtc = clock.GetUtcNow().UtcDateTime;
        order.ClosedByUserId = staffUserId;

        await SaveAsync(db, ct);

        var cancelled = ServiceOrderMapping.ToRow(order);
        await NotifyAsync(propertyId, cancelled, ChatEventKind.OrderUpdated);
        return cancelled;
    }

    /// <summary>
    /// Anula una entrega ya cargada: retira el cargo del folio y, si se cobró,
    /// lo reembolsa.
    /// </summary>
    public async Task<CareOrderRow> ReverseAsync(Guid propertyId, Guid id, string reason, Guid staffUserId,
        CancellationToken ct = default)
    {
        var motive = ServiceOrderRules.Reason(reason);
        var now = clock.GetUtcNow().UtcDateTime;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var order = await Query(db, propertyId).Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new InvalidOperationException("El pedido ya no está disponible.");

        if (order.State != ServiceOrderState.Delivered)
            throw new InvalidOperationException("Solo se anula un pedido entregado.");

        if (order.ChargeReference is null)
            throw new InvalidOperationException("Este pedido se entregó sin cargo: no hay nada que devolver.");

        var charge = Math.Round(order.Total, 2);

        var booking = await db.Bookings.IgnoreQueryFilters()
            .FirstOrDefaultAsync(b => b.Id == order.BookingId && b.PropertyId == propertyId, ct)
            ?? throw new InvalidOperationException("La reserva del pedido ya no existe.");

        if (booking.ServicesAmount < charge)
        {
            log.LogError("El folio {BookingId} tiene {Services} en servicios y el pedido {Code} cargó {Charge}.",
                booking.Id, booking.ServicesAmount, order.Code, charge);

            throw new InvalidOperationException("El folio no cuadra con el cargo del pedido. Revísalo en Pagos antes de anular.");
        }

        booking.ServicesAmount = Math.Round(booking.ServicesAmount - charge, 2);
        booking.TotalAmount = Math.Round(booking.TotalAmount - charge, 2);
        booking.UpdatedAtUtc = now;

        if (order.PaymentId is { } paymentId)
        {
            var original = await db.Payments.IgnoreQueryFilters()
                .FirstOrDefaultAsync(p => p.Id == paymentId && p.PropertyId == propertyId, ct)
                ?? throw new InvalidOperationException("El cobro del pedido ya no existe.");

            if (await db.Payments.IgnoreQueryFilters().AnyAsync(p => p.RefundsPaymentId == paymentId, ct))
                throw new InvalidOperationException("El cobro de este pedido ya tiene reembolsos en Pagos. Termina la devolución desde allí.");

            var refund = new E.Payment
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                BookingId = booking.Id,
                Provider = original.Provider,
                ProviderEventId = null,
                ProviderPaymentRef = original.ProviderPaymentRef,
                PaymentType = PaymentType.Refund,
                Amount = charge,
                Currency = original.Currency,
                Status = PaymentStatus.Succeeded,
                RecordedByUserId = staffUserId,
                PaidAtUtc = now,
                RefundsPaymentId = original.Id,
                RefundReason = Truncate($"Anulación de {order.Code}: {motive}", 300),
                CashShiftId = await Hospitality.Payments.Services.CashShiftStamp.RequireAsync(db, propertyId, staffUserId, original.Provider, ct)
            };

            db.Payments.Add(refund);
            original.Status = PaymentStatus.Refunded;
            booking.PaidAmount = Math.Round(booking.PaidAmount - charge, 2);
            order.RefundPaymentId = refund.Id;
        }

        order.State = ServiceOrderState.Reversed;
        order.ReverseReason = motive;
        order.ReversedAtUtc = now;
        order.ReversedByUserId = staffUserId;

        await SaveAsync(db, ct);

        log.LogInformation("Entrega del pedido {Code} anulada en la reserva {BookingId}; se retiran {Charge}.",
            order.Code, booking.Id, charge);

        var reversed = ServiceOrderMapping.ToRow(order);
        await NotifyAsync(propertyId, reversed, ChatEventKind.OrderUpdated);
        return reversed;
    }

    private static IQueryable<E.ServiceOrder> Query(AppDbContext db, Guid propertyId) =>
        db.ServiceOrders.IgnoreQueryFilters().Where(o => o.PropertyId == propertyId);

    private static async Task<CareOrderRow?> ByCommandAsync(AppDbContext db, Guid propertyId, Guid bookingId, Guid command, CancellationToken ct)
    {
        var row = await Query(db, propertyId).AsNoTracking().Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.BookingId == bookingId && o.CommandId == command, ct);

        return row is null ? null : ServiceOrderMapping.ToRow(row);
    }

    /// <summary>El folio siguiente de la propiedad, leído de la base.</summary>
    private static async Task<string> NextCodeAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        var codes = await Query(db, propertyId).AsNoTracking()
            .Where(o => o.Code.StartsWith(ServiceOrderRules.Prefix))
            .Select(o => o.Code)
            .ToListAsync(ct);

        return ServiceOrderRules.NextCode(codes);
    }

    /// <summary>
    /// Guarda y traduce la carrera perdida a algo que se pueda leer en pantalla.
    /// </summary>
    private async Task SaveAsync(AppDbContext db, CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            log.LogWarning(ex, "Dos cambios simultáneos sobre el mismo pedido o su reserva.");

            throw new InvalidOperationException(
                "Alguien más movió este pedido o su reserva hace un instante. Recarga la bandeja y vuelve a intentarlo.");
        }
    }

    private Task NotifyAsync(Guid propertyId, CareOrderRow order, ChatEventKind kind) =>
        broadcaster.PublishAsync(new(propertyId, order.StayId, order.Id, ChatAuthor.System, false, kind));

    private static string Truncate(string text, int max) => text.Length > max ? text[..max] : text;

    private static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is SqlException sql && Duplicate.Contains(sql.Number);
}
