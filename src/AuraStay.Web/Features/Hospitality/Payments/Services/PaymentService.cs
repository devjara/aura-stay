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
    /// <summary>La operación: repetirla no cobra dos veces.</summary>
    public Guid Command { get; init; } = Guid.CreateVersion7();

    public required Guid BookingId { get; init; }
    public required PaymentProvider Provider { get; init; }
    public required PaymentType Concept { get; init; }
    public required decimal Amount { get; init; }
    public string? Reference { get; init; }

    /// <summary>Fecha del cobro en hora local. La hora la pone el servicio.</summary>
    public required DateOnly PaidOn { get; init; }

    /// <summary>El PIN de mostrador de quien cobra. Solo hace falta si la fecha no es hoy y no tiene el permiso crítico de Pagos.</summary>
    public string RequesterPin { get; init; } = "";

    /// <summary>Quien autoriza fechar el cobro en otro día: otra persona con el permiso crítico de Pagos.</summary>
    public Guid? ApproverId { get; init; }

    public string ApproverPin { get; init; } = "";
}

/// <summary>Qué pide la fecha de un cobro.</summary>
public enum PaymentDating
{
    Today,
    PastAllowed,
    PastNeedsApproval,
    Future
}

/// <summary>Lo que pide el modal de reembolso.</summary>
public sealed record RefundDraft
{
    /// <summary>La operación: repetirla no devuelve dos veces.</summary>
    public Guid Command { get; init; } = Guid.CreateVersion7();

    public required Guid PaymentId { get; init; }
    public required decimal Amount { get; init; }
    public required string Reason { get; init; }

    /// <summary>El PIN de mostrador de quien pide el reembolso.</summary>
    public string RequesterPin { get; init; } = "";

    /// <summary>Quien lo autoriza: otra persona con el permiso crítico de Pagos.</summary>
    public Guid? ApproverId { get; init; }

    public string ApproverPin { get; init; } = "";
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
public sealed class PaymentService(IDbContextFactory<AppDbContext> dbFactory, ITenantContext tenant, SessionUser session,
    PrincipalAccessor principal, AccessGrantCache grants, TwoPinVerifier approvals)
{
    public const string NoRegisterMessage = "Tu perfil permite ver los pagos, pero no registrar cobros.";
    public const string NoRefundMessage = "Tu perfil permite ver los pagos, pero no pedir reembolsos.";
    public const string TipRefundMessage = "La propina es del personal y no se devuelve desde aquí.";
    public const string FutureDateMessage = "Un cobro no se registra con fecha futura.";
    public const string BeforeBookingMessage = "Un cobro no puede ser anterior al día en que se hizo la reserva.";

    /// <summary>El día local en que se hizo la reserva.</summary>
    public static DateOnly BookedOn(DateTime createdAtUtc) =>
        DateOnly.FromDateTime(DateTime.SpecifyKind(createdAtUtc, DateTimeKind.Utc).ToLocalTime());

    /// <summary>
    /// Qué pide la fecha de un cobro: hoy pasa sin más; un día anterior pasa con el permiso crítico de Pagos o con la autorización de dos PIN; una fecha futura no pasa.
    /// </summary>
    public static PaymentDating Dating(DateOnly paidOn, DateOnly today, bool critical) =>
        paidOn == today ? PaymentDating.Today
        : paidOn > today ? PaymentDating.Future
        : critical ? PaymentDating.PastAllowed
        : PaymentDating.PastNeedsApproval;

    /// <summary>
    /// Por qué estos permisos no dejan registrar un cobro (<c>refund</c> falso) o pedir un reembolso; <c>null</c> si sí. El reembolso lo autoriza además otra persona (<see cref="TwoPinApproval"/>).
    /// </summary>
    public static string? Denied(UserGrants grants, bool refund) =>
        refund
            ? grants.Allows(ModuleAccess.Payments, AccessLevel.Edit) ? null : NoRefundMessage
            : grants.Allows(ModuleAccess.Payments, AccessLevel.Edit) ? null : NoRegisterMessage;

    private async Task<string?> DeniedAsync(bool refund) =>
        principal.Current is { } user
            ? Denied(await grants.ForAsync(user), refund)
            : refund ? NoRefundMessage : NoRegisterMessage;

    /// <summary>Los estados en los que una reserva todavía debe dinero.</summary>
    private static readonly BookingStatus[] OwingStatuses =
    [
        BookingStatus.Pending,
        BookingStatus.Confirmed,
        BookingStatus.CheckedIn
    ];

    /// <summary>
    /// Todos los movimientos, del más reciente al más antiguo: los de reservas, los de mesas y los de eventos, para que cuadre con el corte de caja.
    /// </summary>
    public async Task<IReadOnlyList<PaymentMovement>> AllAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var rows = await (
            from p in db.Payments.AsNoTracking()
            join b in db.Bookings.AsNoTracking() on p.BookingId equals b.Id into stays
            from b in stays.DefaultIfEmpty()
            join u in db.Units.AsNoTracking() on b.UnitId equals u.Id into units
            from u in units.DefaultIfEmpty()
            join g in db.Guests.AsNoTracking() on b.GuestId equals g.Id into guests
            from g in guests.DefaultIfEmpty()

            join c in db.TableChecks.AsNoTracking() on p.TableCheckId equals c.Id into checks
            from c in checks.DefaultIfEmpty()
            join t in db.RestaurantReservations.AsNoTracking() on c.RestaurantReservationId equals t.Id into tables
            from t in tables.DefaultIfEmpty()
            join h in db.Restaurants.AsNoTracking() on t.RestaurantId equals h.Id into venues
            from h in venues.DefaultIfEmpty()

            join i in db.PrivateEventInquiries.AsNoTracking() on p.InquiryId equals i.Id into inquiries
            from i in inquiries.DefaultIfEmpty()

            join r in db.Users.AsNoTracking() on p.RecordedByUserId equals r.Id into staff
            from r in staff.DefaultIfEmpty()

            join a in db.Users.AsNoTracking() on p.ApprovedByUserId equals a.Id into approvers
            from a in approvers.DefaultIfEmpty()

            join s in db.ServiceOrders.AsNoTracking() on p.Id equals s.PaymentId into services
            from s in services.DefaultIfEmpty()

            join v in db.ServiceOrders.AsNoTracking() on p.Id equals v.RefundPaymentId into reversals
            from v in reversals.DefaultIfEmpty()

            orderby p.PaidAtUtc descending, p.Id
            select new
            {
                p.Id,
                p.BookingId,
                BookingCode = b != null ? b.BookingCode : null,
                GuestFirst = g != null ? g.FirstName : null,
                GuestLast = g != null ? g.LastName : null,
                UnitName = u != null ? u.Name : null,
                p.TableCheckId,
                CheckCode = c != null ? c.Code : null,
                CheckLabel = c != null ? c.Label : null,
                TableId = t != null ? (Guid?)t.Id : null,
                TableGuest = t != null ? t.GuestName : null,
                TableBooking = t != null ? t.BookingId : null,
                Venue = h != null ? h.Name : null,
                EventTitle = i != null ? i.Title : null,
                EventClient = i != null ? i.ClientName : null,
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
                ApprovedBy = a != null ? a.FullName : null,
                ServiceOrderCode = s != null ? s.Code : v != null ? v.Code : null,
                p.PaidAtUtc
            }).ToListAsync(ct);

        return [.. rows.Select(r => new PaymentMovement
        {
            Id = r.Id,
            BookingId = r.BookingId,
            Source = r.BookingId is not null ? PaymentSource.Stay
                : r.TableCheckId is null ? PaymentSource.Event
                : r.TableBooking is null ? PaymentSource.RestaurantExternal : PaymentSource.RestaurantGuest,
            TableId = r.TableId,
            CheckLabel = r.CheckLabel,
            BookingCode = r.BookingCode ?? r.CheckCode ?? r.EventTitle ?? "Sin origen",
            GuestName = r.BookingId is not null ? FullName(r.GuestFirst, r.GuestLast) : r.TableGuest ?? r.EventClient ?? "Sin nombre",
            UnitName = r.BookingId is not null ? r.UnitName ?? "Unidad retirada" : r.TableCheckId is not null ? r.Venue ?? "Restaurante retirado" : "Evento privado",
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
            ApprovedByName = r.ApprovedBy,
            ServiceOrderCode = r.ServiceOrderCode,
            PaidAtUtc = r.PaidAtUtc,

            PaidAtLocal = r.PaidAtUtc.ToLocalTime()
        })];
    }

    /// <summary>
    /// Lo que el hotel tiene pendiente de cobrar ahora mismo.
    /// </summary>
    public async Task<decimal> OutstandingAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var owed = await db.Bookings.AsNoTracking()
            .Where(b => OwingStatuses.Contains(b.Status) && b.TotalAmount > b.PaidAmount)
            .SumAsync(b => b.TotalAmount - b.PaidAmount, ct);

        return owed;
    }

    /// <summary>Las reservas con saldo, para el selector del alta.</summary>
    public async Task<IReadOnlyList<PayableBooking>> PayableBookingsAsync(
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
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
                b.PaidAmount,
                b.CreatedAtUtc
            }).ToListAsync(ct);

        return [.. rows.Select(r => new PayableBooking
        {
            Id = r.Id,
            Code = r.BookingCode,
            GuestName = FullName(r.GuestFirst, r.GuestLast),
            UnitName = r.UnitName,
            Total = r.TotalAmount,
            Paid = r.PaidAmount,
            BookedOn = BookedOn(r.CreatedAtUtc)
        })];
    }

    /// <summary>
    /// Cuánto queda por devolver de un cobro.
    /// </summary>
    public async Task<decimal> RefundableAsync(Guid paymentId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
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

    /// <summary>
    /// Registra un cobro de recepción.
    /// </summary>
    public async Task<PaymentResult> RegisterAsync(
        PaymentDraft draft, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (tenant.PropertyId is not { } propertyId)
            return PaymentResult.Fail("No hay propiedad activa en la sesión.");

        if (await DeniedAsync(refund: false) is { } denied)
            return PaymentResult.Fail(denied);

        if (!PaymentText.DeskProviders.Contains(draft.Provider))
            return PaymentResult.Fail("Desde recepción solo se registran efectivo, transferencia y terminal.");

        if (!PaymentText.DeskConcepts.Contains(draft.Concept))
            return PaymentResult.Fail("Un reembolso no se registra como cobro: usa el botón de reembolsar.");

        var amount = Math.Round(draft.Amount, 2);

        if (amount <= 0m)
            return PaymentResult.Fail("El importe tiene que ser mayor que cero.");

        if (await RepeatedAsync(db, draft.Command, draft.BookingId, null, amount, ct) is { } repeated)
            return repeated;

        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.Id == draft.BookingId, ct);

        if (booking is null)
            return PaymentResult.Fail("La reserva no existe o no pertenece a esta propiedad.");

        if (!OwingStatuses.Contains(booking.Status))
            return PaymentResult.Fail($"La reserva {booking.BookingCode} ya no admite cobros.");

        var balance = Math.Round(booking.TotalAmount - booking.PaidAmount, 2);

        if (balance <= 0m)
            return PaymentResult.Fail($"La reserva {booking.BookingCode} ya está liquidada.");

        if (amount > balance)
        {
            return PaymentResult.Fail(
                $"El importe supera el saldo pendiente de la reserva "
                + $"({Bookings.Models.Money.FormatExact(balance)}).");
        }

        var reference = Trim(draft.Reference, 150);

        var dating = Dating(draft.PaidOn, DateOnly.FromDateTime(DateTime.Now), await CanBackdateAloneAsync());
        Guid? approvedBy = null;

        if (dating == PaymentDating.Future)
            return PaymentResult.Fail(FutureDateMessage);

        if (draft.PaidOn < BookedOn(booking.CreatedAtUtc))
            return PaymentResult.Fail(BeforeBookingMessage);

        if (dating == PaymentDating.PastNeedsApproval)
        {
            if (session.Id is not { } requesterId)
                return PaymentResult.Fail(NoRegisterMessage);

            if (await approvals.FailureAsync(propertyId, requesterId, draft.RequesterPin, draft.ApproverId,
                    draft.ApproverPin, "fechar un cobro en otro día", ct) is { } refused)
                return PaymentResult.Fail(refused);

            approvedBy = draft.ApproverId;
        }

        var shift = await CashShiftStamp.ForAsync(db, propertyId, session.Id, draft.Provider, ct);

        if (CashShiftStamp.MissingCashBox(draft.Provider, shift))
            return PaymentResult.Fail(CashShiftStamp.NoOpenBoxMessage);

        var payment = new E.Payment
        {
            Id = draft.Command,
            PropertyId = propertyId,
            BookingId = booking.Id,
            Provider = draft.Provider,

            ProviderEventId = null,

            ProviderPaymentRef = reference,
            PaymentType = draft.Concept,
            Amount = amount,
            Currency = booking.Currency,
            Status = PaymentStatus.Succeeded,
            RecordedByUserId = session.Id,
            PaidAtUtc = LocalDayToUtc(draft.PaidOn),
            ApprovedByUserId = approvedBy,

            CashShiftId = shift
        };

        booking.PaidAmount = Math.Round(await CollectedAsync(db, booking.Id, ct) + amount, 2);
        booking.UpdatedAtUtc = DateTime.UtcNow;
        db.Payments.Add(payment);

        return await SaveAsync(db, draft.Command, booking.Id, null, amount, ct);
    }

    /// <summary>
    /// Devuelve dinero de un cobro liquidado, entero o en parte.
    /// </summary>
    public async Task<PaymentResult> RefundAsync(
        RefundDraft draft, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (tenant.PropertyId is not { } propertyId)
            return PaymentResult.Fail("No hay propiedad activa en la sesión.");

        if (await DeniedAsync(refund: true) is { } denied)
            return PaymentResult.Fail(denied);

        var reason = draft.Reason?.Trim() ?? "";

        if (reason.Length == 0)
            return PaymentResult.Fail("Escribe el motivo del reembolso.");

        var original = await db.Payments.FirstOrDefaultAsync(p => p.Id == draft.PaymentId, ct);

        if (original is null)
            return PaymentResult.Fail("El movimiento no existe o no pertenece a esta propiedad.");

        if (await RepeatedAsync(db, draft.Command, original.BookingId, original.Id, Math.Round(draft.Amount, 2), ct) is { } repeated)
            return repeated;

        if (original.BookingId is not { } bookingId
            || await db.Bookings.FirstOrDefaultAsync(b => b.Id == bookingId, ct) is not { } booking)
            return PaymentResult.Fail("Desde aquí solo se devuelven cobros de una reserva.");

        if (await AddRefundAsync(db, propertyId, original, draft, reason, ct) is { } refused)
            return PaymentResult.Fail(refused);

        var amount = Math.Round(draft.Amount, 2);
        booking.PaidAmount = Math.Round(await CollectedAsync(db, booking.Id, ct) - amount, 2);
        booking.UpdatedAtUtc = DateTime.UtcNow;

        return await SaveAsync(db, draft.Command, booking.Id, original.Id, amount, ct);
    }

    /// <summary>
    /// Devuelve dinero de un cobro de un evento privado, con las mismas reglas que el de una reserva. Trae el motivo si no se pudo, o <c>null</c>.
    /// </summary>
    public async Task<string?> RefundEventAsync(RefundDraft draft, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (tenant.PropertyId is not { } propertyId)
            return "No hay propiedad activa en la sesión.";

        if (await DeniedAsync(refund: true) is { } denied)
            return denied;

        var reason = draft.Reason?.Trim() ?? "";

        if (reason.Length == 0)
            return "Escribe el motivo del reembolso.";

        var inquiryId = await db.Payments.Where(p => p.Id == draft.PaymentId).Select(p => p.InquiryId).FirstOrDefaultAsync(ct);

        if (inquiryId is not { } inquiry)
            return "Ese cobro no es de un evento de esta propiedad.";

        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Event(inquiry), ct);
        var original = await db.Payments.FirstAsync(p => p.Id == draft.PaymentId, ct);
        var amount = Math.Round(draft.Amount, 2);
        var (done, mismatch) = await PaymentCommands.FindAsync(db, draft.Command, null, original.Id, amount, ct);

        if (done || mismatch is not null)
            return mismatch;

        if (await AddRefundAsync(db, propertyId, original, draft, reason, ct) is { } refused)
            return refused;

        var title = await db.PrivateEventInquiries.Where(i => i.Id == inquiry).Select(i => i.Title).FirstAsync(ct);
        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            ActorUserId = session.Id!.Value,
            ActorName = session.FullName ?? "Usuario",
            ActorRole = "",
            Module = "events",
            Action = $"Devolvió {Bookings.Models.Money.FormatExact(amount)} del evento «{title}»",
            AtUtc = DateTime.UtcNow
        });

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return null;
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlConflicts.IsDuplicate(ex))
        {
            return "Los pagos de este evento o tu caja cambiaron hace un instante. Revísalos y vuelve a intentarlo.";
        }
    }

    /// <summary>
    /// Devuelve dinero del cobro de una mesa, con las mismas reglas que el de una reserva. La propina no: es del personal y puede estar ya repartida.
    /// </summary>
    public async Task<PaymentResult> RefundTableAsync(RefundDraft draft, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        if (tenant.PropertyId is not { } propertyId)
            return PaymentResult.Fail("No hay propiedad activa en la sesión.");

        if (await DeniedAsync(refund: true) is { } denied)
            return PaymentResult.Fail(denied);

        var reason = draft.Reason?.Trim() ?? "";

        if (reason.Length == 0)
            return PaymentResult.Fail("Escribe el motivo del reembolso.");

        var check = await (
            from p in db.Payments.AsNoTracking()
            join c in db.TableChecks.AsNoTracking() on p.TableCheckId equals c.Id
            where p.Id == draft.PaymentId
            select new { c.Code, c.RestaurantReservationId, p.PaymentType }).FirstOrDefaultAsync(ct);

        if (check is null)
            return PaymentResult.Fail("Ese cobro no es de una mesa de esta propiedad.");

        if (check.PaymentType == PaymentType.Tip)
            return PaymentResult.Fail(TipRefundMessage);

        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Table(check.RestaurantReservationId), ct);
        var original = await db.Payments.FirstAsync(p => p.Id == draft.PaymentId, ct);
        var amount = Math.Round(draft.Amount, 2);

        if (await RepeatedAsync(db, draft.Command, null, original.Id, amount, ct) is { } repeated)
            return repeated;

        if (await AddRefundAsync(db, propertyId, original, draft, reason, ct) is { } refused)
            return PaymentResult.Fail(refused);

        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            ActorUserId = session.Id!.Value,
            ActorName = session.FullName ?? "Usuario",
            ActorRole = "",
            Module = ModuleAccess.Restaurant,
            Action = $"Devolvió {Bookings.Models.Money.FormatExact(amount)} de la cuenta {check.Code}",
            AtUtc = DateTime.UtcNow
        });

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlConflicts.IsDuplicate(ex))
        {
            return PaymentResult.Fail("La cuenta de esta mesa o tu caja cambió hace un instante. Revísala y vuelve a intentarlo.");
        }

        return await ProjectAsync(draft.Command, ct);
    }

    /// <summary>Si quien está en sesión puede devolver dinero.</summary>
    public async Task<bool> CanRefundAsync() => await DeniedAsync(refund: true) is null;

    /// <summary>
    /// Comprueba el reembolso y lo deja listo para guardar, sea de una reserva, de una mesa o de un evento. Trae el motivo si no se puede.
    /// </summary>
    private async Task<string?> AddRefundAsync(AppDbContext db, Guid propertyId, E.Payment original, RefundDraft draft, string reason,
        CancellationToken ct)
    {
        if (original.PaymentType == PaymentType.Refund)
            return "Un reembolso no se reembolsa.";

        if (original.Status != PaymentStatus.Succeeded)
            return "Solo se devuelve dinero de un cobro exitoso.";

        var amount = Math.Round(draft.Amount, 2);

        if (amount <= 0m)
            return "El importe tiene que ser mayor que cero.";

        var refundable = await RefundableAsync(original.Id, ct);

        if (refundable <= 0m)
            return "Este cobro ya se devolvió entero.";

        if (amount > refundable)
            return $"Solo quedan {Bookings.Models.Money.FormatExact(refundable)} por devolver de este cobro.";

        if (await ApprovalFailureAsync(propertyId, draft, ct) is { } refused)
            return refused;

        var refundShift = await CashShiftStamp.ForAsync(db, propertyId, session.Id, original.Provider, ct);

        if (CashShiftStamp.MissingCashBox(original.Provider, refundShift))
            return CashShiftStamp.NoOpenBoxMessage;

        db.Payments.Add(new E.Payment
        {
            Id = draft.Command,
            PropertyId = propertyId,
            BookingId = original.BookingId,
            InquiryId = original.InquiryId,
            TableCheckId = original.TableCheckId,

            Provider = original.Provider,

            ProviderEventId = null,
            ProviderPaymentRef = original.ProviderPaymentRef,
            PaymentType = PaymentType.Refund,

            Amount = amount,

            Currency = original.Currency,
            Status = PaymentStatus.Succeeded,

            RecordedByUserId = session.Id,

            PaidAtUtc = DateTime.UtcNow,
            RefundsPaymentId = original.Id,
            RefundReason = Trim(reason, 300),
            ApprovedByUserId = draft.ApproverId,

            CashShiftId = refundShift
        });

        if (amount == refundable)
            original.Status = PaymentStatus.Refunded;

        return null;
    }

    /// <summary>
    /// Quienes pueden autorizar a quien está en sesión: activos de la propiedad, con PIN sin bloquear y con el permiso crítico de Pagos.
    /// </summary>
    public async Task<IReadOnlyList<CashApprover>> ApproversAsync(CancellationToken ct = default) =>
        tenant.PropertyId is { } propertyId && session.Id is { } me
            ? await approvals.ApproversAsync(propertyId, me, ct)
            : [];

    /// <summary>
    /// Si quien está en sesión tiene el permiso crítico de Pagos: con él, un cobro de otro día no pide autorización.
    /// </summary>
    public async Task<bool> CanBackdateAloneAsync() =>
        principal.Current is { } user && (await grants.ForAsync(user)).Allows(ModuleAccess.Payments, AccessLevel.Critical);

    private async Task<string?> ApprovalFailureAsync(Guid propertyId, RefundDraft draft, CancellationToken ct) =>
        session.Id is { } requesterId
            ? await approvals.FailureAsync(propertyId, requesterId, draft.RequesterPin, draft.ApproverId,
                draft.ApproverPin, "autorizar un reembolso", ct)
            : NoRefundMessage;

    /// <summary>
    /// Lo cobrado de una reserva menos lo devuelto, según sus filas de pago. Un cobro devuelto entero sigue contando como cobrado: lo resta su reembolso.
    /// </summary>
    private static async Task<decimal> CollectedAsync(AppDbContext db, Guid bookingId, CancellationToken ct) =>
        await db.Payments.AsNoTracking()
            .Where(p => p.BookingId == bookingId && (p.Status == PaymentStatus.Succeeded || p.Status == PaymentStatus.Refunded))
            .SumAsync(p => p.PaymentType == PaymentType.Refund ? -p.Amount : p.Amount, ct);

    /// <summary>El movimiento que esta misma operación ya guardó, o <c>null</c> si es la primera vez.</summary>
    private async Task<PaymentResult?> RepeatedAsync(AppDbContext db, Guid command, Guid? bookingId, Guid? refunds, decimal amount,
        CancellationToken ct)
    {
        var (done, mismatch) = await PaymentCommands.FindAsync(db, command, bookingId, refunds, amount, ct);

        return mismatch is not null ? PaymentResult.Fail(mismatch) : done ? await ProjectAsync(command, ct) : null;
    }

    /// <summary>
    /// Guarda el movimiento y el saldo de la reserva juntos. Si otro movimiento se cruzó, no guarda nada.
    /// </summary>
    private async Task<PaymentResult> SaveAsync(AppDbContext db, Guid command, Guid bookingId, Guid? refunds, decimal amount,
        CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex is DbUpdateConcurrencyException || SqlConflicts.IsDuplicate(ex))
        {
            db.ChangeTracker.Clear();
            return await RepeatedAsync(db, command, bookingId, refunds, amount, ct) ?? PaymentResult.Fail(PaymentCommands.RaceMessage);
        }

        return await ProjectAsync(command, ct);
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
    public static DateTime LocalDayToUtc(DateOnly day)
    {
        var now = DateTime.Now;

        var local = day == DateOnly.FromDateTime(now)
            ? now
            : day.ToDateTime(new TimeOnly(12, 0));

        return DateTime.SpecifyKind(local, DateTimeKind.Local).ToUniversalTime();
    }
}
