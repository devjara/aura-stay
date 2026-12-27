using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Admin.Roles.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Admin.Roles.Services;

/// <summary>
/// Lee lo que una persona fue registrando: para ella en «Mi actividad» y para quien ve Usuarios y roles en su ficha.
/// </summary>
public sealed class MyActivityService(
    IDbContextFactory<AppDbContext> dbFactory,
    ITenantContext tenant,
    SessionUser session,
    StaffCardService cards,
    StaffGoalStore goals,
    TimeProvider clock)
{
    public const int TipsShown = 4;

    /// <summary>El tope de registros que se leen de cada tipo.</summary>
    public const int EventsPerSource = 200;

    /// <summary>La actividad de quien tiene la sesión.</summary>
    public Task<MyActivityData> GetAsync(CancellationToken ct = default) =>
        LoadMineAsync(session.Id ?? throw new InvalidOperationException("No hay una sesión abierta."), ct);

    /// <summary>
    /// La ficha de una persona en un día: sus permisos y lo que registró. Pide ver Usuarios y roles si es de otra persona.
    /// </summary>
    public async Task<StaffSheet> GetForAsync(Guid userId, DateOnly? day = null, CancellationToken ct = default)
    {
        var card = await cards.GetAsync(userId, ct);
        var propertyId = Property();
        var today = Today();

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var created = await db.Users.IgnoreQueryFilters().Where(u => u.Id == userId).Select(u => u.CreatedAtUtc).FirstAsync(ct);
        var since = MyActivityRules.Since(Local(created), today);
        var chosen = day is not { } asked || asked > today ? today : asked < since ? since : asked;

        var events = await EventsAsync(db, propertyId, userId, StartUtc(chosen), StartUtc(chosen.AddDays(1)), ct);

        return new StaffSheet(card, chosen, since, today, [.. events.Select(e => e with { What = MyActivityRules.InThirdPerson(e.What) })]);
    }

    private async Task<MyActivityData> LoadMineAsync(Guid me, CancellationToken ct)
    {
        var card = await cards.GetAsync(me, ct);
        var propertyId = Property();
        var today = Today();
        var month = new DateOnly(today.Year, today.Month, 1);

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var events = await EventsAsync(db, propertyId, me, StartUtc(today.AddDays(1 - MyActivityRules.DaysShown)), StartUtc(today.AddDays(1)), ct);

        var monthStart = StartUtc(month);
        var counts = await db.SupplyCounts.IgnoreQueryFilters().AsNoTracking()
            .CountAsync(c => c.PropertyId == propertyId && c.CounterUserId == me && c.CreatedAtUtc >= monthStart, ct);

        var approvals =
            await db.Payments.IgnoreQueryFilters().CountAsync(p => p.PropertyId == propertyId && p.ApprovedByUserId == me && p.RecordedByUserId != me && p.PaidAtUtc >= monthStart, ct)
            + await db.CashOutflows.IgnoreQueryFilters().CountAsync(o => o.PropertyId == propertyId && o.ApprovedByUserId == me && o.RegisteredByUserId != me && o.AtUtc >= monthStart, ct);
        var reviews = await db.CashCuts.IgnoreQueryFilters()
            .CountAsync(c => c.PropertyId == propertyId && c.ReviewedByUserId == me && c.ReviewedAtUtc >= monthStart, ct);

        return new MyActivityData(card, today, events,
            await PendingCutsAsync(db, propertyId, me, ct),
            await goals.MemberGoalsAsync(propertyId, me, month, ct),
            await TipsAsync(db, propertyId, me, month, ct),
            counts) { ApprovalsThisMonth = approvals, ReviewsThisMonth = reviews };
    }

    private async Task<IReadOnlyList<MyActivityEvent>> EventsAsync(AppDbContext db, Guid propertyId, Guid me, DateTime from, DateTime to, CancellationToken ct)
    {
        List<MyActivityEvent> events =
        [
            .. await MoneyEventsAsync(db, propertyId, me, from, to, ct),
            .. await GuestEventsAsync(db, propertyId, me, from, to, ct),
            .. await LuggageEventsAsync(db, propertyId, me, from, to, ct),
            .. await StockEventsAsync(db, propertyId, me, from, to, ct),
            .. await ApprovalEventsAsync(db, propertyId, me, from, to, ct),
            .. await ChangeEventsAsync(db, propertyId, me, from, to, ct)
        ];

        return [.. events.OrderByDescending(e => e.At)];
    }

    private Guid Property() =>
        tenant.PropertyId ?? throw new InvalidOperationException("Selecciona una propiedad antes de abrir la actividad.");

    private DateOnly Today() => DateOnly.FromDateTime(Local(clock.GetUtcNow().UtcDateTime).DateTime);

    private static async Task<IReadOnlyList<MyPendingCut>> PendingCutsAsync(AppDbContext db, Guid propertyId, Guid me, CancellationToken ct) =>
        await db.CashCuts.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId && c.Shift!.OpenedByUserId == me && c.IsFlagged && c.Notes == "" && c.ReviewedAtUtc == null)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(3)
            .Select(c => new MyPendingCut(c.Id, c.Code, c.CountedCash - c.ExpectedCash))
            .ToListAsync(ct);

    private static async Task<MyTips> TipsAsync(AppDbContext db, Guid propertyId, Guid me, DateOnly month, CancellationToken ct)
    {
        var mine = db.TipPayoutShares.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.UserId == me && s.Payout!.PropertyId == propertyId);

        var next = month.AddMonths(1);
        var total = await mine.Where(s => s.Payout!.ServiceDate >= month && s.Payout.ServiceDate < next).SumAsync(s => s.Amount, ct);
        var last = await mine.OrderByDescending(s => s.Payout!.ServiceDate).ThenByDescending(s => s.Payout!.CreatedAtUtc)
            .Take(TipsShown)
            .Select(s => new MyTip(s.Payout!.ServiceDate, s.Amount))
            .ToListAsync(ct);

        return new MyTips(total, last);
    }

    private async Task<IEnumerable<MyActivityEvent>> MoneyEventsAsync(AppDbContext db, Guid propertyId, Guid me, DateTime from, DateTime to, CancellationToken ct)
    {
        var payments = await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.RecordedByUserId == me && p.PaidAtUtc >= from && p.PaidAtUtc < to
                && !db.TableChecks.IgnoreQueryFilters().Any(c => c.PaymentId == p.Id || c.TipPaymentId == p.Id))
            .OrderByDescending(p => p.PaidAtUtc)
            .Take(EventsPerSource)
            .Select(p => new
            {
                p.PaidAtUtc, p.PaymentType, p.Provider, p.Status, p.Amount,
                Event = db.PrivateEventInquiries.IgnoreQueryFilters().Where(i => i.Id == p.InquiryId).Select(i => i.Title).FirstOrDefault(),
                Booking = db.Bookings.IgnoreQueryFilters().Where(b => b.Id == p.BookingId).Select(b => b.BookingCode).FirstOrDefault()
            })
            .ToListAsync(ct);

        var shifts = await db.CashShifts.IgnoreQueryFilters().AsNoTracking()
            .Where(s => s.PropertyId == propertyId && s.OpenedByUserId == me && s.OpenedAtUtc >= from && s.OpenedAtUtc < to)
            .OrderByDescending(s => s.OpenedAtUtc)
            .Take(EventsPerSource)
            .Select(s => new { s.OpenedAtUtc, s.Code, s.OpeningFloat })
            .ToListAsync(ct);

        var cuts = await db.CashCuts.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId && c.Shift!.OpenedByUserId == me && c.CreatedAtUtc >= from && c.CreatedAtUtc < to)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(EventsPerSource)
            .Select(c => new { c.CreatedAtUtc, c.Code, c.Type, c.CountedCash, c.ExpectedCash })
            .ToListAsync(ct);

        var outflows = await db.CashOutflows.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.PropertyId == propertyId && o.RegisteredByUserId == me && o.AtUtc >= from && o.AtUtc < to)
            .OrderByDescending(o => o.AtUtc)
            .Take(EventsPerSource)
            .Select(o => new { o.AtUtc, o.Concept, o.Amount })
            .ToListAsync(ct);

        return
        [
            .. payments.Select(p => new MyActivityEvent(Local(p.PaidAtUtc), MyActivityKind.Payments,
                p.PaymentType == PaymentType.Refund ? "ti ti-receipt-refund" : "ti ti-credit-card",
                MyActivityRules.PaymentText(p.PaymentType, p.Provider, p.Status),
                p.Booking is not null ? $"Reserva {p.Booking}" : p.Event is not null ? $"Evento {p.Event}" : "Sin reserva",
                p.PaymentType == PaymentType.Refund ? -p.Amount : p.Amount)
            {
                IsCharge = p.PaymentType is not (PaymentType.Refund or PaymentType.Tip)
                    && p.Status is PaymentStatus.Succeeded or PaymentStatus.Refunded
            }),
            .. shifts.Select(s => new MyActivityEvent(Local(s.OpenedAtUtc), MyActivityKind.Cash, "ti ti-lock-open", "Abriste tu caja",
                $"{s.Code} · con {MyActivityRules.Money(s.OpeningFloat)} de fondo")),
            .. cuts.Select(c => new MyActivityEvent(Local(c.CreatedAtUtc), MyActivityKind.Cash, "ti ti-lock",
                c.Type == CashCutType.Final ? "Cerraste tu caja" : "Hiciste un corte parcial",
                $"Corte {c.Code} · {(c.CountedCash == c.ExpectedCash ? "cuadró" : $"contó {MyActivityRules.Money(c.CountedCash)} de {MyActivityRules.Money(c.ExpectedCash)}")}",
                c.CountedCash == c.ExpectedCash ? null : c.CountedCash - c.ExpectedCash)),
            .. outflows.Select(o => new MyActivityEvent(Local(o.AtUtc), MyActivityKind.Cash, "ti ti-arrow-up-right",
                "Registraste una salida de caja", o.Concept, -o.Amount))
        ];
    }

    private async Task<IEnumerable<MyActivityEvent>> GuestEventsAsync(AppDbContext db, Guid propertyId, Guid me, DateTime from, DateTime to, CancellationToken ct)
    {
        var bookings = await db.Bookings.IgnoreQueryFilters().AsNoTracking()
            .Where(b => b.PropertyId == propertyId && b.CreatedByUserId == me && b.CreatedAtUtc >= from && b.CreatedAtUtc < to)
            .OrderByDescending(b => b.CreatedAtUtc)
            .Take(EventsPerSource)
            .Select(b => new
            {
                b.CreatedAtUtc, b.BookingCode, b.CheckIn, b.CheckOut,
                Unit = db.Units.IgnoreQueryFilters().Where(u => u.Id == b.UnitId).Select(u => u.Name).FirstOrDefault()
            })
            .ToListAsync(ct);

        var wristbands = await db.WristbandAssignments.IgnoreQueryFilters().AsNoTracking()
            .Where(w => w.PropertyId == propertyId
                && ((w.AssignedByUserId == me && w.AssignedAtUtc >= from && w.AssignedAtUtc < to) || (w.ReturnedByUserId == me && w.ReturnedAtUtc >= from && w.ReturnedAtUtc < to)))
            .OrderByDescending(w => w.AssignedAtUtc)
            .Take(EventsPerSource)
            .Select(w => new
            {
                w.AssignedAtUtc, w.AssignedByUserId, w.ReturnedAtUtc, w.ReturnedByUserId,
                Tag = db.LuggageTags.IgnoreQueryFilters().Where(t => t.Id == w.LuggageTagId).Select(t => t.Code).FirstOrDefault(),
                Booking = db.Bookings.IgnoreQueryFilters().Where(b => b.Id == w.BookingId).Select(b => b.BookingCode).FirstOrDefault()
            })
            .ToListAsync(ct);

        var orders = await db.ServiceOrders.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.PropertyId == propertyId
                && ((o.CreatedByUserId == me && o.CreatedAtUtc >= from && o.CreatedAtUtc < to)
                    || (o.ClosedByUserId == me && (o.DeliveredAtUtc >= from && o.DeliveredAtUtc < to || o.CancelledAtUtc >= from && o.CancelledAtUtc < to))
                    || (o.ReversedByUserId == me && o.ReversedAtUtc >= from && o.ReversedAtUtc < to)))
            .OrderByDescending(o => o.CreatedAtUtc)
            .Take(EventsPerSource)
            .Select(o => new
            {
                o.Code, o.CreatedAtUtc, o.CreatedByUserId, o.ClosedByUserId, o.DeliveredAtUtc, o.CancelledAtUtc, o.ReversedAtUtc, o.ReversedByUserId,
                Booking = db.Bookings.IgnoreQueryFilters().Where(b => b.Id == o.BookingId).Select(b => b.BookingCode).FirstOrDefault()
            })
            .ToListAsync(ct);

        var checks = await db.TableChecks.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId && c.ClosedByUserId == me && c.ClosedAtUtc >= from && c.ClosedAtUtc < to)
            .OrderByDescending(c => c.ClosedAtUtc)
            .Take(EventsPerSource)
            .Select(c => new { c.ClosedAtUtc, c.Code, c.Label, c.Total })
            .ToListAsync(ct);

        IEnumerable<(DateTime? At, Guid? By, MyActivityKind Kind, string Icon, string What, string Reference)> steps =
        [
            .. wristbands.Select(w => ((DateTime?)w.AssignedAtUtc, w.AssignedByUserId, MyActivityKind.Bookings, "ti ti-nfc", "Pusiste una pulsera", $"{w.Tag} · {w.Booking}")),
            .. wristbands.Select(w => (w.ReturnedAtUtc, w.ReturnedByUserId, MyActivityKind.Bookings, "ti ti-nfc-off", "Recibiste una pulsera", $"{w.Tag} · {w.Booking}")),
            .. orders.Select(o => ((DateTime?)o.CreatedAtUtc, o.CreatedByUserId, MyActivityKind.Orders, "ti ti-bell", "Levantaste un pedido", $"{o.Code} · {o.Booking}")),
            .. orders.Select(o => (o.DeliveredAtUtc, o.ClosedByUserId, MyActivityKind.Orders, "ti ti-checks", "Entregaste un pedido", $"{o.Code} · {o.Booking}")),
            .. orders.Select(o => (o.CancelledAtUtc, o.ClosedByUserId, MyActivityKind.Orders, "ti ti-x", "Cancelaste un pedido", $"{o.Code} · {o.Booking}")),
            .. orders.Select(o => (o.ReversedAtUtc, o.ReversedByUserId, MyActivityKind.Orders, "ti ti-arrow-back-up", "Anulaste una entrega", $"{o.Code} · {o.Booking}"))
        ];

        return
        [
            .. bookings.Select(b => new MyActivityEvent(Local(b.CreatedAtUtc), MyActivityKind.Bookings, MyActivityRules.BookingIcon,
                "Creaste una reserva", MyActivityRules.BookingText(b.BookingCode, b.Unit, b.CheckOut.DayNumber - b.CheckIn.DayNumber))),
            .. steps.Where(s => s.By == me && s.At >= from && s.At < to)
                .Select(s => new MyActivityEvent(Local(s.At!.Value), s.Kind, s.Icon, s.What, s.Reference)),
            .. checks.Select(c => new MyActivityEvent(Local(c.ClosedAtUtc!.Value), MyActivityKind.Tables, "ti ti-receipt",
                "Cerraste una cuenta", $"{c.Code} · {c.Label}", c.Total))
        ];
    }

    private async Task<IEnumerable<MyActivityEvent>> LuggageEventsAsync(AppDbContext db, Guid propertyId, Guid me, DateTime from, DateTime to, CancellationToken ct)
    {
        var received = await db.LuggageTickets.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.PropertyId == propertyId && t.ReceivedByUserId == me && t.ReceivedAtUtc >= from && t.ReceivedAtUtc < to)
            .OrderByDescending(t => t.ReceivedAtUtc)
            .Take(EventsPerSource)
            .Select(t => new { t.ReceivedAtUtc, t.Code, Pieces = t.Pieces.Count })
            .ToListAsync(ct);

        var delivered = await db.LuggageTickets.IgnoreQueryFilters().AsNoTracking()
            .Where(t => t.PropertyId == propertyId && t.DeliveredByUserId == me && t.DeliveredAtUtc >= from && t.DeliveredAtUtc < to)
            .OrderByDescending(t => t.DeliveredAtUtc)
            .Take(EventsPerSource)
            .Select(t => new { t.DeliveredAtUtc, t.Code, t.PartialReason, Pieces = t.Pieces.Count, Verified = t.Pieces.Count(p => p.VerifiedAtUtc != null) })
            .ToListAsync(ct);

        return
        [
            .. received.Select(t => new MyActivityEvent(Local(t.ReceivedAtUtc), MyActivityKind.Luggage, "ti ti-luggage", "Recibiste equipaje",
                $"{t.Code} · {MyActivityRules.PiecesText(t.Pieces, t.Pieces)}")),
            .. delivered.Select(t => new MyActivityEvent(Local(t.DeliveredAtUtc!.Value), MyActivityKind.Luggage, "ti ti-checks",
                t.PartialReason is null ? "Entregaste equipaje" : "Entregaste equipaje incompleto",
                $"{t.Code} · {MyActivityRules.PiecesText(t.Verified, t.Pieces)}"))
        ];
    }

    private async Task<IEnumerable<MyActivityEvent>> StockEventsAsync(AppDbContext db, Guid propertyId, Guid me, DateTime from, DateTime to, CancellationToken ct)
    {
        var counts = await db.SupplyCounts.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId && c.CounterUserId == me && c.CreatedAtUtc >= from && c.CreatedAtUtc < to)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(EventsPerSource)
            .Select(c => new { c.CreatedAtUtc, c.Code, Lines = c.Lines.Count })
            .ToListAsync(ct);

        var moves = await db.SupplyMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.PropertyId == propertyId && m.StaffUserId == me && m.AtUtc >= from && m.AtUtc < to
                && !(m.Type == StockMovementType.Count
                    && db.SupplyCounts.IgnoreQueryFilters().Any(c => c.PropertyId == propertyId && c.Code == m.Reference)))
            .OrderByDescending(m => m.AtUtc)
            .Take(EventsPerSource)
            .Select(m => new
            {
                m.AtUtc, m.Type, m.Before, m.After, m.ItemName,
                Unit = db.Units.IgnoreQueryFilters().Where(u => u.Id == m.UnitId).Select(u => u.Name).FirstOrDefault()
            })
            .ToListAsync(ct);

        return
        [
            .. counts.Select(c => new MyActivityEvent(Local(c.CreatedAtUtc), MyActivityKind.Counts, "ti ti-list-check", "Contaste el almacén",
                $"{c.Code} · {c.Lines} {(c.Lines == 1 ? "artículo" : "artículos")}")),
            .. moves.Select(m => new MyActivityEvent(Local(m.AtUtc), MyActivityKind.Supplies, "ti ti-box", MyActivityRules.SupplyText(m.Type),
                $"{m.ItemName} · {Math.Abs(m.After - m.Before):0.##}{(m.Unit is null ? "" : $" · {m.Unit}")}"))
        ];
    }

    private async Task<IEnumerable<MyActivityEvent>> ApprovalEventsAsync(AppDbContext db, Guid propertyId, Guid me, DateTime from, DateTime to, CancellationToken ct)
    {
        var payments = await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.ApprovedByUserId == me && p.RecordedByUserId != me && p.PaidAtUtc >= from && p.PaidAtUtc < to)
            .OrderByDescending(p => p.PaidAtUtc)
            .Take(EventsPerSource)
            .Select(p => new
            {
                p.PaidAtUtc, p.PaymentType, p.Amount,
                Booking = db.Bookings.IgnoreQueryFilters().Where(b => b.Id == p.BookingId).Select(b => b.BookingCode).FirstOrDefault()
            })
            .ToListAsync(ct);

        var outflows = await db.CashOutflows.IgnoreQueryFilters().AsNoTracking()
            .Where(o => o.PropertyId == propertyId && o.ApprovedByUserId == me && o.RegisteredByUserId != me && o.AtUtc >= from && o.AtUtc < to)
            .OrderByDescending(o => o.AtUtc)
            .Take(EventsPerSource)
            .Select(o => new { o.AtUtc, o.Concept, o.Amount, o.RegisteredByName })
            .ToListAsync(ct);

        var reviews = await db.CashCuts.IgnoreQueryFilters().AsNoTracking()
            .Where(c => c.PropertyId == propertyId && c.ReviewedByUserId == me && c.ReviewedAtUtc >= from && c.ReviewedAtUtc < to)
            .OrderByDescending(c => c.ReviewedAtUtc)
            .Take(EventsPerSource)
            .Select(c => new { c.ReviewedAtUtc, c.Code, c.Shift!.OpenedByName })
            .ToListAsync(ct);

        return
        [
            .. payments.Select(p => new MyActivityEvent(Local(p.PaidAtUtc), MyActivityKind.Approvals, "ti ti-shield-check",
                p.PaymentType == PaymentType.Refund ? "Autorizaste un reembolso" : "Autorizaste un cobro",
                p.Booking is null ? "Sin reserva" : $"Reserva {p.Booking}", p.Amount)),
            .. outflows.Select(o => new MyActivityEvent(Local(o.AtUtc), MyActivityKind.Approvals, "ti ti-shield-check",
                "Autorizaste una salida de caja", $"{o.Concept} · {o.RegisteredByName}", o.Amount)),
            .. reviews.Select(c => new MyActivityEvent(Local(c.ReviewedAtUtc!.Value), MyActivityKind.Approvals, "ti ti-clipboard-check",
                "Revisaste un corte", $"{c.Code} · {c.OpenedByName}"))
        ];
    }

    private async Task<IEnumerable<MyActivityEvent>> ChangeEventsAsync(AppDbContext db, Guid propertyId, Guid me, DateTime from, DateTime to, CancellationToken ct)
    {
        var changes = await db.AuditEntries.IgnoreQueryFilters().AsNoTracking()
            .Where(a => a.PropertyId == propertyId && a.ActorUserId == me && a.AtUtc >= from && a.AtUtc < to)
            .OrderByDescending(a => a.AtUtc)
            .Take(EventsPerSource)
            .Select(a => new { a.AtUtc, a.Module, a.Action })
            .ToListAsync(ct);

        return changes.Select(a => new MyActivityEvent(Local(a.AtUtc), MyActivityKind.Changes, "ti ti-edit", a.Action, MyActivityRules.ChangeModule(a.Module)));
    }

    private DateTime StartUtc(DateOnly day) => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), clock.LocalTimeZone);

    private DateTimeOffset Local(DateTime utc) =>
        TimeZoneInfo.ConvertTime(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)), clock.LocalTimeZone);
}
