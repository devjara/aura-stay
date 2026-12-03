using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Services.GuestCare.Chat;
using AuraStay.Web.Features.Services.GuestCare.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Services.GuestCare.Services;

/// <summary>
/// Los pedidos de servicio en <c>ops.ServiceOrders</c>, y lo que cargan al folio.
/// </summary>
/// <remarks>
/// <para>
/// <b>Sustituye a <c>GuestOrderMemoryStore</c>.</b> Mientras los pedidos
/// vivieron en memoria no podían cargarse a la estancia: un cargo que
/// desaparece al reiniciar el proceso no es un cargo, y el panel tenía que
/// decir «folio de prueba» en cada pantalla. Ahora la entrega escribe el
/// importe en la reserva.
/// </para>
/// <para>
/// <b>Una transacción por entrega.</b> El estado del pedido, el cargo en
/// <c>core.Bookings</c> y el cobro en <c>core.Payments</c> se guardan juntos o
/// no se guardan: un <c>SaveChanges</c> y no tres llamadas en fila. Si se
/// partiera, el primer fallo intermedio dejaría un pedido entregado sin cargo
/// —o un cargo sin pedido—, y eso no se arregla leyendo: hay que ir a la base
/// a mano.
/// </para>
/// <para>
/// <b>Lo que no se decide aquí.</b> Las reglas están en
/// <see cref="ServiceOrderRules"/>, que no toca la base y por eso se puede
/// probar. Aquí queda lo que solo sabe la base: la propiedad, el folio
/// siguiente, los índices que hacen la idempotencia y el <c>RowVersion</c> que
/// impide cobrar dos veces el mismo pedido.
/// </para>
/// <para>
/// <b>El portal no tiene sesión de personal</b>, así que todas las consultas
/// van con <see cref="EntityFrameworkQueryableExtensions.IgnoreQueryFilters{T}"/>
/// y la propiedad explícita, igual que el chat. La propiedad la resuelve quien
/// llama: del <c>ITenantContext</c> si es el panel, del token del portal si es
/// el huésped. Nunca de un id que mande el navegador.
/// </para>
/// </remarks>
public sealed class GuestOrderStore(AppDbContext db, IChatBroadcaster broadcaster, TimeProvider clock,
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

        var rows = await Query(propertyId)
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
        var row = await Query(propertyId).AsNoTracking().Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.Id == id, ct);

        return row is null ? null : ServiceOrderMapping.ToRow(row);
    }

    /// <summary>
    /// Registra un pedido.
    /// </summary>
    /// <param name="channel">
    /// De dónde viene. Del portal el huésped no elige forma de pago; por
    /// teléfono recepción sí.
    /// </param>
    /// <param name="command">
    /// El identificador del envío, generado por quien pide antes de mandar. Un
    /// reintento con el mismo valor devuelve el pedido que ya existe, sin
    /// avisar ni repartir otra vez.
    /// </param>
    /// <param name="onPlaced">
    /// Lo que hay que dejar escrito antes de que las pantallas se enteren: hoy,
    /// el aviso al centro de notificaciones.
    /// </param>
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

        // Se mira antes por cortesía con el caso normal -el reintento del
        // huésped que vuelve a pulsar-, pero lo que de verdad sostiene la
        // idempotencia es el índice único: dos envíos a la vez llegan los dos
        // aquí con la tabla vacía.
        if (await ByCommandAsync(propertyId, stay.Id, command, ct) is { } repeated) return repeated;

        for (var attempt = 1; ; attempt++)
        {
            var order = new E.ServiceOrder
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                BookingId = stay.Id,
                Code = await NextCodeAsync(propertyId, ct),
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
                    Category = ServiceOrderMapping.ToDomain(line.Category),
                    Area = line.Area,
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

                // El aviso al personal se escribe antes de repartir el del
                // chat, para que la campana ya encuentre la fila cuando relea.
                if (onPlaced is not null) await onPlaced(placed);

                await NotifyAsync(propertyId, placed, ChatEventKind.OrderPlaced);
                return placed;
            }
            catch (DbUpdateException ex) when (IsDuplicate(ex))
            {
                db.ChangeTracker.Clear();

                // Si lo que choca es el comando, el pedido ya existe: ganó el
                // otro envío y es el bueno. Si lo que choca es el folio, dos
                // recepciones lo tomaron a la vez y se reintenta con el
                // siguiente.
                if (await ByCommandAsync(propertyId, stay.Id, command, ct) is { } winner) return winner;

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
    /// <param name="collection">
    /// Cómo se recibió el dinero, si se cobró al entregar. <c>null</c> deja el
    /// importe cargado al folio, que es lo que se liquida en recepción con el
    /// resto de la estancia.
    /// </param>
    /// <remarks>
    /// Todo en un <c>SaveChanges</c>: estado, cargo y cobro. El
    /// <c>RowVersion</c> del pedido y el de la reserva son los testigos; si
    /// otro se adelantó, esto falla y no cobra dos veces.
    /// </remarks>
    public async Task<CareDelivery> AdvanceAsync(Guid propertyId, InHouseStay stay, Guid id, CareState expected,
        bool confirmed, Guid? staffUserId, CareCollection? collection = null, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow();

        var order = await Query(propertyId).Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new InvalidOperationException("El pedido ya no está disponible para esta estancia.");

        var (next, delivering) = ServiceOrderRules.Advance(ServiceOrderMapping.ToRow(order), stay, expected, confirmed, now);

        order.State = next;

        if (!delivering)
        {
            await SaveAsync(ct);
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

            // Una reserva cancelada no tiene folio al que cargar. El pedido se
            // cancela, no se entrega.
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

                    // Sin webhook no hay evento del proveedor, y el índice
                    // único está filtrado por `IS NOT NULL` para que estas
                    // filas no compitan entre sí.
                    ProviderEventId = null,
                    ProviderPaymentRef = Common.Input.InputSanitizer.Text(received.Reference ?? "", 150),

                    // El consumo de un servicio se cobra contra el saldo, no es
                    // un anticipo ni la liquidación de la estancia.
                    PaymentType = PaymentType.Balance,
                    Amount = charge,
                    Currency = booking.Currency,
                    Status = PaymentStatus.Succeeded,
                    RecordedByUserId = staffUserId,
                    PaidAtUtc = now.UtcDateTime,

                    // Lo cobrado al entregar entra en la caja abierta.
                    CashShiftId = await Hospitality.Payments.Services.CashShiftStamp.ForAsync(
                        db, propertyId, received.Method, ct)
                };

                db.Payments.Add(payment);

                // Se suma en vez de recalcular desde las filas: el cobro que
                // acaba de nacer todavía no está en la base, y recalcular aquí
                // daría el saldo de antes. `PaymentService` recalcula al
                // siguiente movimiento y coincide, porque la fila ya existe.
                booking.PaidAmount = Math.Round(booking.PaidAmount + charge, 2);

                order.PaymentId = payment.Id;
                paymentId = payment.Id;
            }
        }

        await SaveAsync(ct);

        var delivered = ServiceOrderMapping.ToRow(order);

        log.LogInformation("Pedido {Code} entregado en la reserva {BookingId}; cargo {Charge} y cobro {PaymentId}.",
            delivered.Code, order.BookingId, charge, paymentId);

        await NotifyAsync(propertyId, delivered, ChatEventKind.OrderUpdated);

        return new CareDelivery(delivered, charge, order.ChargeReference, paymentId);
    }

    /// <summary>
    /// Cancela un pedido activo, con motivo.
    /// </summary>
    /// <remarks>
    /// No pide que la estancia siga en casa: lo que quedó a medias de quien ya
    /// salió hay que poder cerrarlo. Lo entregado no se cancela desde aquí,
    /// porque deshacer una entrega es devolver dinero.
    /// </remarks>
    public async Task<CareOrderRow> CancelAsync(Guid propertyId, Guid id, string reason, Guid? staffUserId,
        CancellationToken ct = default)
    {
        var motive = ServiceOrderRules.Reason(reason);

        var order = await Query(propertyId).Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, ct)
            ?? throw new InvalidOperationException("El pedido ya no se puede cancelar.");

        if (order.State is not (ServiceOrderState.Received or ServiceOrderState.InProgress))
            throw new InvalidOperationException("El pedido ya no se puede cancelar.");

        order.State = ServiceOrderState.Cancelled;
        order.CancelReason = motive;
        order.CancelledAtUtc = clock.GetUtcNow().UtcDateTime;
        order.ClosedByUserId = staffUserId;

        await SaveAsync(ct);

        var cancelled = ServiceOrderMapping.ToRow(order);
        await NotifyAsync(propertyId, cancelled, ChatEventKind.OrderUpdated);
        return cancelled;
    }

    /// <summary>
    /// Anula una entrega ya cargada: retira el cargo del folio y, si se cobró,
    /// lo reembolsa.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Todo en un <c>SaveChanges</c></b>, igual que la entrega: el estado del
    /// pedido, la resta en <c>Bookings.ServicesAmount</c> y
    /// <c>TotalAmount</c>, y el reembolso en <c>core.Payments</c> con la resta
    /// en <c>PaidAmount</c>. Partirlo dejaría un folio que dice que se devolvió
    /// algo que sigue cargado, o al revés.
    /// </para>
    /// <para>
    /// <b>El reembolso sale por donde entró el dinero</b>, como en Pagos, y se
    /// sella con la caja abierta: es efectivo que sale hoy.
    /// </para>
    /// <para>
    /// Si el cobro ya tiene reembolsos hechos desde Pagos, no se toca: el
    /// importe a devolver ya no es el del pedido y decidirlo es de quien hizo
    /// aquellos reembolsos. La autorización crítica la pone quien llama.
    /// </para>
    /// </remarks>
    public async Task<CareOrderRow> ReverseAsync(Guid propertyId, Guid id, string reason, Guid staffUserId,
        CancellationToken ct = default)
    {
        var motive = ServiceOrderRules.Reason(reason);
        var now = clock.GetUtcNow().UtcDateTime;

        var order = await Query(propertyId).Include(o => o.Lines).FirstOrDefaultAsync(o => o.Id == id, ct)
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
                CashShiftId = await Hospitality.Payments.Services.CashShiftStamp.ForAsync(db, propertyId, original.Provider, ct)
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

        await SaveAsync(ct);

        log.LogInformation("Entrega del pedido {Code} anulada en la reserva {BookingId}; se retiran {Charge}.",
            order.Code, booking.Id, charge);

        var reversed = ServiceOrderMapping.ToRow(order);
        await NotifyAsync(propertyId, reversed, ChatEventKind.OrderUpdated);
        return reversed;
    }

    // ──────────────────────────────── interno ────────────────────────────────

    private IQueryable<E.ServiceOrder> Query(Guid propertyId) =>
        db.ServiceOrders.IgnoreQueryFilters().Where(o => o.PropertyId == propertyId);

    private async Task<CareOrderRow?> ByCommandAsync(Guid propertyId, Guid bookingId, Guid command, CancellationToken ct)
    {
        var row = await Query(propertyId).AsNoTracking().Include(o => o.Lines)
            .FirstOrDefaultAsync(o => o.BookingId == bookingId && o.CommandId == command, ct);

        return row is null ? null : ServiceOrderMapping.ToRow(row);
    }

    /// <summary>El folio siguiente de la propiedad, leído de la base.</summary>
    private async Task<string> NextCodeAsync(Guid propertyId, CancellationToken ct)
    {
        var codes = await Query(propertyId).AsNoTracking()
            .Where(o => o.Code.StartsWith(ServiceOrderRules.Prefix))
            .Select(o => o.Code)
            .ToListAsync(ct);

        return ServiceOrderRules.NextCode(codes);
    }

    /// <summary>
    /// Guarda y traduce la carrera perdida a algo que se pueda leer en pantalla.
    /// </summary>
    private async Task SaveAsync(CancellationToken ct)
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
