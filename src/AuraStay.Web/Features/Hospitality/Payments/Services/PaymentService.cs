using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>Lo que recepción teclea para cobrar.</summary>
public sealed record PaymentDraft
{
    public required Guid BookingId { get; init; }
    public required PaymentProvider Provider { get; init; }
    public required PaymentType Concept { get; init; }
    public required decimal Amount { get; init; }
    public string? Reference { get; init; }

    /// <summary>Fecha del cobro en hora local. La hora la pone el servicio.</summary>
    public required DateOnly PaidOn { get; init; }
}

/// <summary>Lo que pide el modal de reembolso.</summary>
public sealed record RefundDraft
{
    public required Guid PaymentId { get; init; }
    public required decimal Amount { get; init; }
    public required string Reason { get; init; }
}

/// <summary>Resultado de una escritura: o salió, o hay un motivo.</summary>
public sealed record PaymentResult(bool Ok, string? Error, PaymentMovement? Movement)
{
    public static PaymentResult Fail(string error) => new(false, error, null);
    public static PaymentResult Done(PaymentMovement movement) => new(true, null, movement);
}

/// <summary>
/// El libro de cobros y reembolsos contra <c>core.Payments</c>.
/// </summary>
/// <remarks>
/// <para>
/// Va contra SQL como Cupones, Extras, Propiedad y Unidades. La tabla existe
/// desde la migración inicial, está sembrada desde las reservas y tiene
/// columnas que un mock no podría imitar: el índice único de
/// <c>(Provider, ProviderEventId)</c> que da idempotencia al webhook, y las
/// tres claves foráneas <c>Restrict</c> que impiden que una fila de dinero
/// desaparezca por arrastre.
/// </para>
/// <para>
/// <b>Todas las escrituras recalculan <c>Bookings.PaidAmount</c></b> sumando
/// las filas de pago de la reserva. Esa columna es una caché de lo que dice
/// <c>core.Payments</c>, y mantenerla sumando o restando el importe del
/// movimiento acumularía desvíos en cuanto un reembolso fallara a medias.
/// Recalcular cuesta una consulta y no puede divergir.
/// </para>
/// </remarks>
public sealed class PaymentService(AppDbContext db, ITenantContext tenant, SessionUser session)
{
    /// <summary>Los estados en los que una reserva todavía debe dinero.</summary>
    /// <remarks>
    /// Una cancelada no se cobra, y una que ya salió cerró su folio: si debe
    /// algo es una incidencia de cobranza y no saldo de operación.
    /// </remarks>
    private static readonly BookingStatus[] OwingStatuses =
    [
        BookingStatus.Pending,
        BookingStatus.Confirmed,
        BookingStatus.CheckedIn
    ];

    // ─────────────────────────── Lecturas ───────────────────────────

    /// <summary>
    /// Todos los movimientos, del más reciente al más antiguo.
    /// </summary>
    /// <remarks>
    /// Una sola consulta con los tres <c>join</c> resueltos. La página filtra
    /// en memoria sobre esto: el libro de una propiedad son cientos de filas,
    /// no millones, y repetir la consulta por cada tecla del buscador costaría
    /// más que recorrer la lista.
    /// </remarks>
    public async Task<IReadOnlyList<PaymentMovement>> AllAsync(CancellationToken ct = default)
    {
        var rows = await (
            from p in db.Payments.AsNoTracking()
            join b in db.Bookings.AsNoTracking() on p.BookingId equals b.Id
            join u in db.Units.AsNoTracking() on b.UnitId equals u.Id
            join g in db.Guests.AsNoTracking() on b.GuestId equals g.Id into guests
            from g in guests.DefaultIfEmpty()
            join r in db.Users.AsNoTracking() on p.RecordedByUserId equals r.Id into staff
            from r in staff.DefaultIfEmpty()

            // Un cobro puede venir de entregar un pedido de servicio. El
            // vínculo lo guarda el pedido, así que se busca desde ahí y no
            // leyendo la referencia tecleada.
            join s in db.ServiceOrders.AsNoTracking() on p.Id equals s.PaymentId into services
            from s in services.DefaultIfEmpty()

            // Y el reembolso de una entrega anulada, por el vínculo inverso.
            join v in db.ServiceOrders.AsNoTracking() on p.Id equals v.RefundPaymentId into reversals
            from v in reversals.DefaultIfEmpty()

            orderby p.PaidAtUtc descending, b.BookingCode
            select new
            {
                p.Id,
                p.BookingId,
                b.BookingCode,
                GuestFirst = g != null ? g.FirstName : null,
                GuestLast = g != null ? g.LastName : null,
                UnitName = u.Name,
                p.Provider,
                p.PaymentType,
                p.Status,
                p.Amount,
                p.Currency,
                p.ProviderPaymentRef,
                p.ProviderEventId,
                p.RefundsPaymentId,
                p.RefundReason,
                RecordedBy = r != null ? r.FullName : null,
                ServiceOrderCode = s != null ? s.Code : v != null ? v.Code : null,
                p.PaidAtUtc
            }).ToListAsync(ct);

        return [.. rows.Select(r => new PaymentMovement
        {
            Id = r.Id,
            BookingId = r.BookingId,
            BookingCode = r.BookingCode,
            GuestName = FullName(r.GuestFirst, r.GuestLast),
            UnitName = r.UnitName,
            Provider = r.Provider,
            Concept = r.PaymentType,
            Status = r.Status,
            Amount = r.Amount,
            Currency = r.Currency,
            Reference = r.ProviderPaymentRef,
            ProviderEventId = r.ProviderEventId,
            RefundsPaymentId = r.RefundsPaymentId,
            RefundReason = r.RefundReason,
            RecordedByName = r.RecordedBy,
            ServiceOrderCode = r.ServiceOrderCode,
            PaidAtUtc = r.PaidAtUtc,

            // La conversión ocurre aquí, una vez, y no en el modelo: así el
            // filtro de periodo trabaja sobre un dato y no sobre el reloj.
            PaidAtLocal = r.PaidAtUtc.ToLocalTime()
        })];
    }

    /// <summary>
    /// Lo que el hotel tiene pendiente de cobrar ahora mismo.
    /// </summary>
    /// <remarks>
    /// No lleva periodo a propósito: es una foto del presente, no un flujo. Un
    /// saldo «de la semana pasada» no significa nada —o se debe o no se debe—.
    /// </remarks>
    public async Task<decimal> OutstandingAsync(CancellationToken ct = default)
    {
        var owed = await db.Bookings.AsNoTracking()
            .Where(b => OwingStatuses.Contains(b.Status) && b.TotalAmount > b.PaidAmount)
            .SumAsync(b => b.TotalAmount - b.PaidAmount, ct);

        return owed;
    }

    /// <summary>Las reservas con saldo, para el selector del alta.</summary>
    public async Task<IReadOnlyList<PayableBooking>> PayableBookingsAsync(
        CancellationToken ct = default)
    {
        var rows = await (
            from b in db.Bookings.AsNoTracking()
            join u in db.Units.AsNoTracking() on b.UnitId equals u.Id
            join g in db.Guests.AsNoTracking() on b.GuestId equals g.Id into guests
            from g in guests.DefaultIfEmpty()
            where OwingStatuses.Contains(b.Status) && b.TotalAmount > b.PaidAmount
            orderby b.CheckIn, b.BookingCode
            select new
            {
                b.Id,
                b.BookingCode,
                GuestFirst = g != null ? g.FirstName : null,
                GuestLast = g != null ? g.LastName : null,
                UnitName = u.Name,
                b.TotalAmount,
                b.PaidAmount
            }).ToListAsync(ct);

        return [.. rows.Select(r => new PayableBooking
        {
            Id = r.Id,
            Code = r.BookingCode,
            GuestName = FullName(r.GuestFirst, r.GuestLast),
            UnitName = r.UnitName,
            Total = r.TotalAmount,
            Paid = r.PaidAmount
        })];
    }

    /// <summary>
    /// Cuánto queda por devolver de un cobro.
    /// </summary>
    /// <remarks>
    /// Suma los reembolsos que apuntan a él por <c>RefundsPaymentId</c>. Antes
    /// de que esa columna existiera había que adivinarlo comparando
    /// referencias, y los cobros en efectivo no traen ninguna.
    /// </remarks>
    public async Task<decimal> RefundableAsync(Guid paymentId, CancellationToken ct = default)
    {
        var payment = await db.Payments.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == paymentId, ct);

        if (payment is null || payment.Status != PaymentStatus.Succeeded
            || payment.PaymentType == PaymentType.Refund)
        {
            return 0m;
        }

        var already = await db.Payments.AsNoTracking()
            .Where(p => p.RefundsPaymentId == paymentId && p.Status == PaymentStatus.Succeeded)
            .SumAsync(p => p.Amount, ct);

        return Math.Max(0m, payment.Amount - already);
    }

    // ─────────────────────────── Escrituras ───────────────────────────

    /// <summary>
    /// Registra un cobro de recepción.
    /// </summary>
    /// <remarks>
    /// Solo los tres canales manuales. Un cobro de pasarela tecleado aquí
    /// entraría sin <c>ProviderEventId</c>, y cuando llegase el webhook con el
    /// suyo el índice único no lo pararía: la reserva quedaría cobrada dos
    /// veces y el corte cuadraría con el doble de dinero del que hay.
    /// </remarks>
    public async Task<PaymentResult> RegisterAsync(
        PaymentDraft draft, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId)
            return PaymentResult.Fail("No hay propiedad activa en la sesión.");

        if (!PaymentText.DeskProviders.Contains(draft.Provider))
            return PaymentResult.Fail("Desde recepción solo se registran efectivo, transferencia y terminal.");

        if (!PaymentText.DeskConcepts.Contains(draft.Concept))
            return PaymentResult.Fail("Un reembolso no se registra como cobro: usa el botón de reembolsar.");

        var amount = Math.Round(draft.Amount, 2);

        if (amount <= 0m)
            return PaymentResult.Fail("El importe tiene que ser mayor que cero.");

        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.Id == draft.BookingId, ct);

        if (booking is null)
            return PaymentResult.Fail("La reserva no existe o no pertenece a esta propiedad.");

        if (!OwingStatuses.Contains(booking.Status))
            return PaymentResult.Fail($"La reserva {booking.BookingCode} ya no admite cobros.");

        var balance = Math.Round(booking.TotalAmount - booking.PaidAmount, 2);

        if (balance <= 0m)
            return PaymentResult.Fail($"La reserva {booking.BookingCode} ya está liquidada.");

        // Cobrar de más no es un cobro: es un error de tecleo o un depósito
        // que necesita otro concepto. Se para aquí y no en el formulario
        // porque el saldo puede haber cambiado desde que se abrió el modal.
        if (amount > balance)
        {
            return PaymentResult.Fail(
                $"El importe supera el saldo pendiente de la reserva "
                + $"({Bookings.Models.Money.FormatExact(balance)}).");
        }

        var reference = Trim(draft.Reference, 150);

        var payment = new E.Payment
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            BookingId = booking.Id,
            Provider = draft.Provider,

            // Sin evento: no hubo webhook. El índice único está filtrado por
            // `IS NOT NULL` justo para que estas filas no compitan entre sí.
            ProviderEventId = null,

            ProviderPaymentRef = reference,
            PaymentType = draft.Concept,
            Amount = amount,
            Currency = booking.Currency,
            Status = PaymentStatus.Succeeded,
            RecordedByUserId = session.Id,
            PaidAtUtc = LocalDayToUtc(draft.PaidOn),

            // El turno se sella al registrar, no se deduce de `PaidOn`: un
            // cobro de ayer tecleado hoy entra en la caja de hoy, que es
            // donde está el dinero.
            CashShiftId = await CashShiftStamp.ForAsync(db, propertyId, draft.Provider, ct)
        };

        db.Payments.Add(payment);
        await db.SaveChangesAsync(ct);

        await SyncPaidAmountAsync(booking.Id, ct);

        return await ProjectAsync(payment.Id, ct);
    }

    /// <summary>
    /// Devuelve dinero de un cobro liquidado, entero o en parte.
    /// </summary>
    /// <remarks>
    /// Escribe una fila nueva en vez de tocar la original: el libro es un
    /// registro de hechos y el cobro ocurrió. La original solo cambia de
    /// estado a <c>Refunded</c> cuando ya no queda nada por devolver.
    /// </remarks>
    public async Task<PaymentResult> RefundAsync(
        RefundDraft draft, CancellationToken ct = default)
    {
        if (tenant.PropertyId is not { } propertyId)
            return PaymentResult.Fail("No hay propiedad activa en la sesión.");

        var reason = draft.Reason?.Trim() ?? "";

        if (reason.Length == 0)
            return PaymentResult.Fail("Escribe el motivo del reembolso.");

        var original = await db.Payments.FirstOrDefaultAsync(p => p.Id == draft.PaymentId, ct);

        if (original is null)
            return PaymentResult.Fail("El movimiento no existe o no pertenece a esta propiedad.");

        if (original.PaymentType == PaymentType.Refund)
            return PaymentResult.Fail("Un reembolso no se reembolsa.");

        if (original.Status != PaymentStatus.Succeeded)
            return PaymentResult.Fail("Solo se devuelve dinero de un cobro exitoso.");

        var amount = Math.Round(draft.Amount, 2);

        if (amount <= 0m)
            return PaymentResult.Fail("El importe tiene que ser mayor que cero.");

        var refundable = await RefundableAsync(original.Id, ct);

        if (refundable <= 0m)
            return PaymentResult.Fail("Este cobro ya se devolvió entero.");

        if (amount > refundable)
        {
            return PaymentResult.Fail(
                $"Solo quedan {Bookings.Models.Money.FormatExact(refundable)} por devolver de este cobro.");
        }

        var refund = new E.Payment
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            BookingId = original.BookingId,

            // Mismo canal que el cobro: el dinero vuelve por donde vino, y
            // mezclarlo descuadraría los dos cortes a la vez.
            Provider = original.Provider,

            ProviderEventId = null,
            ProviderPaymentRef = original.ProviderPaymentRef,
            PaymentType = PaymentType.Refund,

            // En positivo, como el resto. El signo lo pone el concepto.
            Amount = amount,

            Currency = original.Currency,
            Status = PaymentStatus.Succeeded,

            // Siempre hay una persona detrás, también si el cobro fue de
            // pasarela: el reembolso lo decide alguien desde esta pantalla.
            RecordedByUserId = session.Id,

            PaidAtUtc = DateTime.UtcNow,
            RefundsPaymentId = original.Id,
            RefundReason = Trim(reason, 300),

            // El reembolso sale de la caja abierta ahora, aunque el cobro
            // entrara en otro turno.
            CashShiftId = await CashShiftStamp.ForAsync(db, propertyId, original.Provider, ct)
        };

        db.Payments.Add(refund);

        // Entero: el cobro pasa a «Reembolsado» y deja de ofrecer el botón.
        // Parcial: sigue «Exitoso», porque todavía queda dinero devuelto a
        // medias que puede devolverse del todo más tarde.
        if (amount == refundable)
            original.Status = PaymentStatus.Refunded;

        await db.SaveChangesAsync(ct);

        await SyncPaidAmountAsync(original.BookingId, ct);

        return await ProjectAsync(refund.Id, ct);
    }

    // ─────────────────────────── Interno ───────────────────────────

    /// <summary>
    /// Recalcula <c>Bookings.PaidAmount</c> desde las filas de pago.
    /// </summary>
    /// <remarks>
    /// Cobros liquidados menos reembolsos liquidados. Lo pendiente y lo
    /// fallido no cuentan: la columna dice cuánto dinero ha entrado, no cuánto
    /// se ha intentado.
    /// </remarks>
    private async Task SyncPaidAmountAsync(Guid bookingId, CancellationToken ct)
    {
        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId, ct);

        if (booking is null)
            return;

        var rows = await db.Payments.AsNoTracking()
            .Where(p => p.BookingId == bookingId && p.Status == PaymentStatus.Succeeded)
            .Select(p => new { p.PaymentType, p.Amount })
            .ToListAsync(ct);

        var charged = rows.Where(r => r.PaymentType != PaymentType.Refund).Sum(r => r.Amount);
        var refunded = rows.Where(r => r.PaymentType == PaymentType.Refund).Sum(r => r.Amount);

        booking.PaidAmount = Math.Round(charged - refunded, 2);

        await db.SaveChangesAsync(ct);
    }

    /// <summary>Relee un movimiento recién escrito con sus nombres resueltos.</summary>
    private async Task<PaymentResult> ProjectAsync(Guid paymentId, CancellationToken ct)
    {
        var all = await AllAsync(ct);
        var movement = all.FirstOrDefault(m => m.Id == paymentId);

        return movement is null
            ? PaymentResult.Fail("El movimiento se guardó, pero no se pudo releer.")
            : PaymentResult.Done(movement);
    }

    private static string FullName(string? first, string? last)
    {
        var name = $"{first} {last}".Trim();

        // La reserva puede no tener huésped ligado: GuestId es anulable.
        return name.Length == 0 ? "Sin huésped" : name;
    }

    private static string? Trim(string? value, int max)
    {
        var trimmed = value?.Trim();

        if (string.IsNullOrEmpty(trimmed))
            return null;

        return trimmed.Length <= max ? trimmed : trimmed[..max];
    }

    /// <summary>
    /// Convierte el día del formulario al instante que se guarda.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Si es hoy se guarda la hora actual, porque el cobro acaba de ocurrir y
    /// esa hora es la que ordena el corte del día. Si es otro día se guarda el
    /// mediodía local: una hora inventada es inevitable —el formulario solo
    /// pide la fecha— y el mediodía es la única que no se desplaza de día al
    /// pasar a UTC en ninguna zona horaria del continente.
    /// </para>
    /// <para>
    /// <b>Esta es la única traducción de huso de la pantalla.</b> Se hace con
    /// la hora local del servidor porque <c>core.Properties</c> todavía no
    /// guarda la zona horaria del hotel; el día que la tenga, este método y la
    /// línea de <c>PaidAtLocal</c> son los dos únicos sitios que cambian.
    /// </para>
    /// </remarks>
    public static DateTime LocalDayToUtc(DateOnly day)
    {
        var now = DateTime.Now;

        var local = day == DateOnly.FromDateTime(now)
            ? now
            : day.ToDateTime(new TimeOnly(12, 0));

        return DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();
    }
}
