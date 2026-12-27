using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Events.Leads.Models;
using AuraStay.Web.Features.Hospitality.Availability.Services;
using AuraStay.Web.Features.Hospitality.Bookings.Models;
using AuraStay.Web.Features.Hospitality.Payments.Services;
using Microsoft.EntityFrameworkCore;
using BookingStatus = AuraStay.Web.Common.Domain.BookingStatus;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Events.Leads.Services;

/// <summary>
/// La ficha de un evento privado: sus unidades, su dinero, sus pendientes y las reglas de su tipo. Los métodos devuelven el motivo si algo no se pudo, o <c>null</c>.
/// </summary>
public sealed class EventPlanService(IDbContextFactory<AppDbContext> dbFactory, IEditGuard guard, SessionUser session,
    ILogger<EventPlanService> log)
{
    public const string GoneMessage = "Esa solicitud ya no existe.";
    public const string DiscardedMessage = "Esta solicitud está descartada. Pásala a En revisión para seguir con ella.";
    public const string NoNightsMessage = "Este evento no tiene noches de hospedaje. Edítalo y pon cuántas se quedan.";
    public const int MaxTasks = 30;

    private const int MaxTaskName = 120;

    private static readonly BookingStatus[] Occupying = [BookingStatus.Pending, BookingStatus.Confirmed, BookingStatus.CheckedIn];

    /// <summary>Los pendientes con los que nace cada evento.</summary>
    public static readonly string[] DefaultTasks = ["Lista de invitados", "Menú definitivo", "Horario de proveedores", "Depósito por daños"];

    internal static List<E.InquiryTask> NewTasks() =>
        [.. DefaultTasks.Select((name, i) => new E.InquiryTask { Id = Guid.CreateVersion7(), Name = name, SortOrder = i + 1 })];

    /// <summary>Todo lo de la ficha. <c>null</c> si la solicitud ya no está.</summary>
    public async Task<EventPlan?> LoadAsync(Guid inquiryId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var inquiry = await db.PrivateEventInquiries.AsNoTracking()
            .Include(i => i.Units).Include(i => i.Tasks)
            .AsSplitQuery()
            .FirstOrDefaultAsync(i => i.Id == inquiryId, ct);

        if (inquiry is null)
            return null;

        var rule = await db.EventTypeRules.AsNoTracking()
            .FirstOrDefaultAsync(r => r.PropertyId == inquiry.PropertyId && r.EventType == inquiry.EventType, ct);

        var payments = await (
            from p in db.Payments.AsNoTracking()
            join u in db.Users.AsNoTracking() on p.RecordedByUserId equals u.Id into staff
            from u in staff.DefaultIfEmpty()
            where p.InquiryId == inquiryId && (p.Status == PaymentStatus.Succeeded || p.Status == PaymentStatus.Refunded)
            orderby p.PaidAtUtc descending
            select new { p.Id, p.PaidAtUtc, p.Provider, p.Amount, p.Currency, p.PaymentType, p.RefundsPaymentId, RecordedBy = u != null ? u.FullName : null })
            .ToListAsync(ct);

        return new EventPlan(inquiryId,
            await UnitsAsync(db, inquiry, ct),
            [.. inquiry.Tasks.OrderBy(t => t.SortOrder).Select(t => new EventTask(t.Id, t.Name, t.IsDone))],
            rule is null ? new EventRule(inquiry.EventType) : new EventRule(rule.EventType, rule.MaxGuests, rule.MusicUntil, rule.DamageDeposit),
            [.. payments.Select(p => new EventPayment(p.Id, p.PaidAtUtc.ToLocalTime(), p.Provider, p.Amount, p.RecordedBy)
            {
                Currency = p.Currency,
                IsRefund = p.PaymentType == PaymentType.Refund,
                Refundable = p.PaymentType == PaymentType.Refund ? 0m : p.Amount - payments.Where(r => r.RefundsPaymentId == p.Id).Sum(r => r.Amount)
            })]);
    }

    /// <summary>Elige o quita una unidad del grupo. En un evento confirmado, además la aparta o la suelta.</summary>
    public async Task<string?> SetUnitAsync(Guid inquiryId, Guid unitId, bool picked, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Events);
        return await UnderNightsLockAsync(inquiryId, async (db, inquiry) =>
        {
            if (inquiry.Status == InquiryStatus.Discarded)
                return DiscardedMessage;

            var current = inquiry.Units.FirstOrDefault(u => u.UnitId == unitId);

            if (!picked)
            {
                if (current is null)
                    return null;

                await ReleaseAsync(db, [current], ct);
                db.InquiryUnits.Remove(current);
                return null;
            }

            if (current is not null)
                return null;

            if (inquiry.Nights == 0)
                return NoNightsMessage;

            var unit = await db.Units.AsNoTracking()
                .Where(u => u.Id == unitId && u.PropertyId == inquiry.PropertyId && u.Status == UnitStatus.Active)
                .Select(u => new { u.Name, u.BasePrice })
                .FirstOrDefaultAsync(ct);

            if (unit is null)
                return "Esa unidad ya no está a la venta.";

            var until = inquiry.DesiredDate.AddDays(inquiry.Nights);
            var conflicts = await ManualBlockStore.ConflictsAsync(db, inquiry.PropertyId, unitId, inquiry.DesiredDate, until, null, ct);

            if (conflicts.Count > 0)
                return $"{unit.Name} ya está ocupada: {conflicts[0]}.";

            var rules = await EventQuote.RulesAsync(db, inquiry.PropertyId, inquiry.DesiredDate, inquiry.Nights, ct);
            var row = new E.InquiryUnit
            {
                Id = Guid.CreateVersion7(),
                InquiryId = inquiry.Id,
                UnitId = unitId,
                StayAmount = EventQuote.Stay(rules, unit.Name, unit.BasePrice, inquiry.DesiredDate, inquiry.Nights)
            };
            db.InquiryUnits.Add(row);

            if (inquiry.Status == InquiryStatus.Confirmed)
                return Hold(db, inquiry, row);

            return null;
        }, ct);
    }

    /// <summary>
    /// Cambia el estado. Confirmar aparta todas las unidades elegidas o ninguna; dejar de estar confirmada las suelta.
    /// </summary>
    public async Task<string?> SetStatusAsync(Guid inquiryId, InquiryStatus status, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Events);
        return await UnderNightsLockAsync(inquiryId, async (db, inquiry) =>
        {
            if (inquiry.Status == status)
                return null;

            if (status == InquiryStatus.Confirmed)
            {
                if (inquiry.BlocksWeddingDate && await LeadService.WeddingClashAsync(db, inquiry.DesiredDate, inquiry.Id, ct) is { } clash)
                    return clash.Message;

                if (await HoldAllAsync(db, inquiry, ct) is { } problem)
                    return problem;

                inquiry.ConfirmedAtUtc = DateTime.UtcNow;
            }
            else if (inquiry.Status == InquiryStatus.Confirmed)
            {
                await ReleaseAsync(db, inquiry.Units, ct);
            }

            inquiry.Status = status;
            Audit(db, inquiry, $"Pasó «{inquiry.Title}» a {StatusText.Label(status)}");
            return null;
        }, ct);
    }

    /// <summary>Marca o desmarca un pendiente.</summary>
    public async Task<string?> SetTaskAsync(Guid taskId, bool done, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Events);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var task = await db.InquiryTasks.FirstOrDefaultAsync(t => t.Id == taskId, ct);

        if (task is null)
            return "Ese pendiente ya no está en la lista.";

        task.IsDone = done;
        await db.SaveChangesAsync(ct);
        return null;
    }

    public async Task<string?> AddTaskAsync(Guid inquiryId, string name, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Events);
        var clean = name?.Trim() ?? "";

        if (clean.Length is 0 or > MaxTaskName)
            return $"Escribe el pendiente, con hasta {MaxTaskName} caracteres.";

        await using var db = await dbFactory.CreateDbContextAsync(ct);

        if (!await db.PrivateEventInquiries.AnyAsync(i => i.Id == inquiryId, ct))
            return GoneMessage;

        var orders = await db.InquiryTasks.Where(t => t.InquiryId == inquiryId).Select(t => t.SortOrder).ToListAsync(ct);

        if (orders.Count >= MaxTasks)
            return $"Un evento admite hasta {MaxTasks} pendientes.";

        db.InquiryTasks.Add(new E.InquiryTask
        {
            Id = Guid.CreateVersion7(),
            InquiryId = inquiryId,
            Name = clean,
            SortOrder = orders.DefaultIfEmpty(0).Max() + 1
        });
        await db.SaveChangesAsync(ct);
        return null;
    }

    public async Task<string?> RemoveTaskAsync(Guid taskId, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Events);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var task = await db.InquiryTasks.FirstOrDefaultAsync(t => t.Id == taskId, ct);

        if (task is null)
            return null;

        db.InquiryTasks.Remove(task);
        await db.SaveChangesAsync(ct);
        return null;
    }

    /// <summary>Guarda las reglas de un tipo de evento, para todos los eventos de ese tipo de la propiedad.</summary>
    public async Task<string?> SaveRuleAsync(Guid inquiryId, EventRule rule, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Events);

        if (rule.MaxGuests is < 1 or > 5000)
            return "El máximo de personas va de 1 a 5,000.";

        if (rule.DamageDeposit is < 0 or > 9_999_999 || rule.DamageDeposit is { } deposit && decimal.Round(deposit, 2) != deposit)
            return "El depósito no es un importe válido.";

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var propertyId = await db.PrivateEventInquiries.Where(i => i.Id == inquiryId).Select(i => (Guid?)i.PropertyId).FirstOrDefaultAsync(ct);

        if (propertyId is not { } property)
            return GoneMessage;

        var row = await db.EventTypeRules.FirstOrDefaultAsync(r => r.PropertyId == property && r.EventType == rule.Type, ct);

        if (row is null)
        {
            row = new E.EventTypeRule { PropertyId = property, EventType = rule.Type };
            db.EventTypeRules.Add(row);
        }

        row.MaxGuests = rule.MaxGuests;
        row.MusicUntil = rule.MusicUntil;
        row.DamageDeposit = rule.DamageDeposit;

        try
        {
            await db.SaveChangesAsync(ct);
            return null;
        }
        catch (DbUpdateException ex) when (SqlConflicts.IsDuplicate(ex))
        {
            return "Otra persona acaba de guardar estas reglas. Vuelve a abrirlas.";
        }
    }

    /// <summary>
    /// Registra un cobro del evento y lo sella con la caja de quien lo recibe. El primero saca la solicitud de Nuevas.
    /// </summary>
    public async Task<string?> RegisterPaymentAsync(EventPaymentDraft draft, CancellationToken ct = default)
    {
        await guard.RequireAsync(ModuleAccess.Payments);
        var amount = Math.Round(draft.Amount, 2);

        if (amount <= 0m)
            return "El importe tiene que ser mayor que cero.";

        if (!CashCutRules.DeskProviders.Contains(draft.Provider))
            return "Elige efectivo, transferencia o terminal.";

        if (session.Id is not { } actor)
            return PaymentService.NoRegisterMessage;

        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Event(draft.InquiryId), ct);

        var saved = await db.Payments.AsNoTracking().Where(p => p.Id == draft.Command)
            .Select(p => new { p.InquiryId, p.Amount }).FirstOrDefaultAsync(ct);

        if (saved is not null)
            return saved.InquiryId == draft.InquiryId && saved.Amount == amount
                ? null
                : $"Esta operación ya se registró por {Money.FormatExact(saved.Amount)}. Cierra la ventana y revisa el evento.";

        var inquiry = await db.PrivateEventInquiries.FirstOrDefaultAsync(i => i.Id == draft.InquiryId, ct);

        if (inquiry is null)
            return GoneMessage;

        if (inquiry.Status == InquiryStatus.Discarded)
            return DiscardedMessage;

        var lodging = await db.InquiryUnits.Where(u => u.InquiryId == inquiry.Id).SumAsync(u => u.StayAmount, ct);
        var paid = await db.Payments
            .Where(p => p.InquiryId == inquiry.Id && (p.Status == PaymentStatus.Succeeded || p.Status == PaymentStatus.Refunded))
            .SumAsync(p => p.PaymentType == PaymentType.Refund ? -p.Amount : p.Amount, ct);
        var net = inquiry.VenueFee + lodging;
        var owed = net + InquiryRow.TaxesOn(net, inquiry.TaxRatePercent) - paid;

        if (owed <= 0m)
            return paid > 0m ? "Este evento ya está pagado." : "Primero pon la renta del lugar o elige las unidades del grupo.";

        if (amount > owed)
            return $"El importe supera lo que falta por pagar ({Money.FormatExact(owed)}).";

        var shift = await CashShiftStamp.ForAsync(db, inquiry.PropertyId, actor, draft.Provider, ct);

        if (CashShiftStamp.MissingCashBox(draft.Provider, shift))
            return CashShiftStamp.NoOpenBoxMessage;

        var currency = await db.Properties.Where(p => p.Id == inquiry.PropertyId).Select(p => p.DefaultCurrency).FirstAsync(ct);

        db.Payments.Add(new E.Payment
        {
            Id = draft.Command,
            PropertyId = inquiry.PropertyId,
            InquiryId = inquiry.Id,
            Provider = draft.Provider,
            ProviderPaymentRef = InputSanitizer.Text(draft.Reference ?? "", 150) is { Length: > 0 } reference ? reference : null,
            PaymentType = amount == owed ? PaymentType.Balance : PaymentType.Deposit,
            Amount = amount,
            Currency = currency,
            Status = PaymentStatus.Succeeded,
            RecordedByUserId = actor,
            PaidAtUtc = DateTime.UtcNow,
            CashShiftId = shift
        });

        if (inquiry.Status == InquiryStatus.New)
            inquiry.Status = InquiryStatus.InReview;

        Audit(db, inquiry, $"Registró un cobro de {Money.FormatExact(amount)} del evento «{inquiry.Title}»");

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return null;
        }
        catch (DbUpdateConcurrencyException)
        {
            return "Tu caja cambió hace un instante. Revisa si sigue abierta y vuelve a intentarlo.";
        }
    }

    private async Task<string?> UnderNightsLockAsync(Guid inquiryId, Func<AppDbContext, E.PrivateEventInquiry, Task<string?>> change, CancellationToken ct)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var propertyId = await db.PrivateEventInquiries.Where(i => i.Id == inquiryId).Select(i => (Guid?)i.PropertyId).FirstOrDefaultAsync(ct);

        if (propertyId is not { } property)
            return GoneMessage;

        await using var tx = await DbLocks.BeginAsync(db, DbLocks.Nights(property), ct);
        var inquiry = await db.PrivateEventInquiries.Include(i => i.Units).FirstOrDefaultAsync(i => i.Id == inquiryId, ct);

        if (inquiry is null)
            return GoneMessage;

        if (await change(db, inquiry) is { } problem)
            return problem;

        try
        {
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return null;
        }
        catch (DbUpdateException ex) when (SqlConflicts.IsDuplicate(ex))
        {
            log.LogWarning(ex, "Choque al guardar el evento {Inquiry}.", inquiryId);
            return "Otra persona acaba de cambiar este evento o confirmó una boda ese día. Actualiza la página.";
        }
    }

    private async Task<string?> HoldAllAsync(AppDbContext db, E.PrivateEventInquiry inquiry, CancellationToken ct)
    {
        if (inquiry.Units.Count == 0)
            return null;

        var ids = inquiry.Units.Select(u => u.UnitId).ToArray();
        var names = await db.Units.IgnoreQueryFilters().AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.Name, ct);
        var until = inquiry.DesiredDate.AddDays(inquiry.Nights);
        var taken = new List<string>();

        foreach (var unit in inquiry.Units)
        {
            var conflicts = await ManualBlockStore.ConflictsAsync(db, inquiry.PropertyId, unit.UnitId, inquiry.DesiredDate, until, unit.ManualBlockId, ct);
            if (conflicts.Count > 0)
                taken.Add(names[unit.UnitId]);
        }

        if (taken.Count > 0)
            return $"No se confirmó: {string.Join(", ", taken)} ya {(taken.Count == 1 ? "está ocupada" : "están ocupadas")} esas noches. Quítalas o elige otras.";

        foreach (var unit in inquiry.Units.Where(u => u.ManualBlockId is null))
        {
            if (Hold(db, inquiry, unit) is { } problem)
                return problem;
        }

        return null;
    }

    private string? Hold(AppDbContext db, E.PrivateEventInquiry inquiry, E.InquiryUnit unit)
    {
        if (session.Id is not { } actor)
            return EditDeniedException.Text;

        var block = new E.ManualBlock
        {
            Id = Guid.CreateVersion7(),
            PropertyId = inquiry.PropertyId,
            UnitId = unit.UnitId,
            StartDate = inquiry.DesiredDate,
            EndDate = inquiry.DesiredDate.AddDays(inquiry.Nights),
            Reason = BlockKind.PrivateEvent,
            Notes = inquiry.Title,
            CreatedByUserId = actor,
            CreatedAtUtc = DateTime.UtcNow
        };
        db.ManualBlocks.Add(block);
        unit.ManualBlockId = block.Id;
        return null;
    }

    /// <summary>Devuelve a la venta lo apartado. De una estancia en curso solo se sueltan las noches que faltan.</summary>
    private static async Task ReleaseAsync(AppDbContext db, IEnumerable<E.InquiryUnit> units, CancellationToken ct)
    {
        var today = DateOnly.FromDateTime(DateTime.Today);
        var held = units.Where(u => u.ManualBlockId is not null).ToArray();
        var ids = held.Select(u => u.ManualBlockId!.Value).ToArray();
        var blocks = await db.ManualBlocks.Where(b => ids.Contains(b.Id)).ToListAsync(ct);

        foreach (var unit in held)
            unit.ManualBlockId = null;

        foreach (var block in blocks)
        {
            if (block.StartDate >= today)
            {
                db.ManualBlocks.Remove(block);
            }
            else if (block.EndDate > today)
            {
                block.EndDate = today;
                block.ReleasedAtUtc = DateTime.UtcNow;
            }
        }
    }

    private static async Task<IReadOnlyList<EventUnitOption>> UnitsAsync(AppDbContext db, E.PrivateEventInquiry inquiry, CancellationToken ct)
    {
        var picks = inquiry.Units.ToDictionary(u => u.UnitId);
        var picked = picks.Keys.ToArray();
        var units = await db.Units.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == inquiry.PropertyId && (!u.IsDeleted && u.Status == UnitStatus.Active || picked.Contains(u.Id)))
            .OrderBy(u => u.Name)
            .Select(u => new { u.Id, u.Name, u.BasePrice, Places = u.MaxAdults + u.MaxChildren })
            .ToListAsync(ct);

        if (inquiry.Nights == 0)
            return [];

        var from = inquiry.DesiredDate;
        var until = from.AddDays(inquiry.Nights);
        var own = inquiry.Units.Where(u => u.ManualBlockId is not null).Select(u => u.ManualBlockId!.Value).ToArray();
        var now = DateTime.UtcNow;

        var booked = await db.Bookings.AsNoTracking()
            .Where(b => b.PropertyId == inquiry.PropertyId && Occupying.Contains(b.Status) && b.CheckIn < until && from < b.CheckOut)
            .Select(b => b.UnitId).ToListAsync(ct);
        var blocked = await db.ManualBlocks.AsNoTracking()
            .Where(b => b.PropertyId == inquiry.PropertyId && b.StartDate < until && from < b.EndDate && !own.Contains(b.Id))
            .Select(b => b.UnitId).ToListAsync(ct);
        var holding = await db.BookingLocks.AsNoTracking()
            .Where(l => l.PropertyId == inquiry.PropertyId && l.BookingId == null && l.ExpiresAtUtc > now && l.CheckIn < until && from < l.CheckOut)
            .Select(l => l.UnitId).ToListAsync(ct);

        var rules = await EventQuote.RulesAsync(db, inquiry.PropertyId, from, inquiry.Nights, ct);

        return
        [
            .. units.Select(u =>
            {
                var pick = picks.GetValueOrDefault(u.Id);
                return new EventUnitOption(u.Id, u.Name, u.Places,
                    pick?.StayAmount ?? EventQuote.Stay(rules, u.Name, u.BasePrice, from, inquiry.Nights),
                    pick is not null,
                    pick?.ManualBlockId is not null,
                    booked.Contains(u.Id) ? "Ya reservada" : blocked.Contains(u.Id) ? "Bloqueada" : holding.Contains(u.Id) ? "La están reservando" : null);
            })
        ];
    }

    private void Audit(AppDbContext db, E.PrivateEventInquiry inquiry, string action)
    {
        if (session.Id is not { } actor)
            return;

        db.AuditEntries.Add(new E.AuditEntry
        {
            Id = Guid.CreateVersion7(),
            PropertyId = inquiry.PropertyId,
            ActorUserId = actor,
            ActorName = session.FullName ?? "Usuario",
            ActorRole = "",
            Module = "events",
            Action = action.Length > 500 ? action[..500] : action,
            AtUtc = DateTime.UtcNow
        });
    }
}
