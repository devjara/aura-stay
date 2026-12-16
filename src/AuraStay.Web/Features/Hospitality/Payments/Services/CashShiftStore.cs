using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Hospitality.Payments.Models;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>
/// Turnos y cortes de caja en <c>ops.CashShifts</c> y <c>ops.CashCuts</c>.
/// </summary>
public sealed class CashShiftStore(IDbContextFactory<AppDbContext> dbFactory, TimeProvider clock, ILogger<CashShiftStore> log)
{
    /// <summary>Cuántas veces se reintenta un folio que otro acaba de tomar.</summary>
    private const int CodeAttempts = 4;

    /// <summary>Cuántos cortes enseña el historial.</summary>
    public const int HistorySize = 30;

    private static readonly int[] Duplicate = [2601, 2627];

    private const string RaceMessage =
        "Alguien más registró un corte o una salida en este turno hace un instante. Actualiza la vista y vuelve a contar.";

    /// <summary>El turno abierto con sus importes a esta hora, el historial y el personal.</summary>
    public async Task<CashShiftSnapshot> GetSnapshotAsync(Guid propertyId, Guid holderUserId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var open = await OpenShiftAsync(db, propertyId, holderUserId, tracked: false, ct);
        var active = open is null ? null : await LiveAsync(db, open, clock.GetUtcNow().UtcDateTime, ct);

        var cuts = await Cuts(db, propertyId)
            .Where(c => c.Shift!.OpenedByUserId == holderUserId)
            .AsNoTracking()
            .Include(c => c.Shift)
            .Include(c => c.Denominations)
            .Include(c => c.Outflows)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(HistorySize)
            .AsSplitQuery()
            .ToListAsync(ct);

        return new CashShiftSnapshot(active, [.. cuts.Select(ToRow)], await StaffAsync(db, propertyId, ct));
    }

    /// <summary>
    /// El fondo que se propone al abrir la cajita: el de la persona, o el del hotel si no tiene uno propio.
    /// </summary>
    public async Task<decimal> SuggestedOpeningFloatAsync(Guid propertyId, Guid holderUserId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var own = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Id == holderUserId && u.PropertyId == propertyId)
            .Select(u => u.CashFloat)
            .FirstOrDefaultAsync(ct);

        return own ?? (await SettingsAsync(propertyId, ct)).DefaultFloat;
    }

    /// <summary>Las reglas de caja del hotel; sin fila, las de por defecto.</summary>
    public async Task<E.PropertyCashSettings> SettingsAsync(Guid propertyId, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.PropertyCashSettings.IgnoreQueryFilters().AsNoTracking()
            .FirstOrDefaultAsync(s => s.PropertyId == propertyId, ct)
        ?? new E.PropertyCashSettings { PropertyId = propertyId };
    }

    /// <summary>
    /// Un borrador de arqueo a ciegas: las confirmaciones de banco empiezan en cero y las pone quien cuenta.
    /// </summary>
    public async Task<CashCutDraft> CreateDraftAsync(Guid propertyId, CashCutKind kind, Guid countedBy,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var open = await OpenShiftAsync(db, propertyId, countedBy, tracked: false, ct)
            ?? throw new InvalidOperationException("No hay un turno abierto para arquear.");

        return new CashCutDraft
        {
            ShiftId = open.Id,
            Kind = kind,
            CountedById = countedBy.ToString(),
            RetainedFloat = open.OpeningFloat
        };
    }

    /// <summary>
    /// Abre la caja con un fondo.
    /// </summary>
    public async Task<CashShiftRow> OpenAsync(Guid propertyId, Guid command, decimal openingFloat,
        CashStaffCard openedBy, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var amount = CashCutRules.OpeningFloat(openingFloat);
        var userId = ParseStaff(openedBy.Id);

        if (await Shifts(db, propertyId).AsNoTracking().FirstOrDefaultAsync(s => s.CommandId == command, ct) is { } repeated)
            return await LiveAsync(db, repeated, clock.GetUtcNow().UtcDateTime, ct);

        if (await OpenShiftAsync(db, propertyId, userId, tracked: false, ct) is not null)
            throw new InvalidOperationException("Ya tienes tu caja abierta. Ciérrala con un corte Z antes de abrir otra.");

        var personal = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.Id == userId && u.PropertyId == propertyId)
            .Select(u => u.CashFloat)
            .FirstOrDefaultAsync(ct);
        var source = CashCutRules.FloatSource(amount, personal, (await SettingsAsync(propertyId, ct)).DefaultFloat);

        for (var attempt = 1; ; attempt++)
        {
            var now = clock.GetUtcNow();
            var day = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
            var codes = await Shifts(db, propertyId).AsNoTracking().Select(s => s.Code).ToListAsync(ct);

            var shift = new E.CashShift
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                Code = CashCutRules.NextShiftCode(day, codes),
                CommandId = command,
                Status = CashShiftStatus.Open,
                OpeningFloat = amount,
                FloatSource = source,
                OpenedByUserId = userId,
                OpenedByName = openedBy.Name,
                OpenedAtUtc = now.UtcDateTime,
                UpdatedAtUtc = now.UtcDateTime
            };

            db.CashShifts.Add(shift);

            try
            {
                await db.SaveChangesAsync(ct);
                log.LogInformation("Turno de caja {Code} abierto con fondo {Float}.", shift.Code, amount);
                return await LiveAsync(db, shift, now.UtcDateTime, ct);
            }
            catch (DbUpdateException ex) when (IsDuplicate(ex))
            {
                db.ChangeTracker.Clear();

                if (await Shifts(db, propertyId).AsNoTracking().FirstOrDefaultAsync(s => s.CommandId == command, ct) is { } winner)
                    return await LiveAsync(db, winner, clock.GetUtcNow().UtcDateTime, ct);

                if (await OpenShiftAsync(db, propertyId, userId, tracked: false, ct) is not null)
                    throw new InvalidOperationException("Tu caja se acaba de abrir en otra pantalla. Actualiza la vista.");

                if (attempt >= CodeAttempts) throw new InvalidOperationException("No se pudo abrir el turno. Inténtalo de nuevo.");
            }
        }
    }

    /// <summary>
    /// Registra efectivo que sale de la caja: un retiro a gerencia, un pago menor.
    /// </summary>
    public async Task<CashOutflowRow> RegisterOutflowAsync(Guid propertyId, Guid shiftId, Guid command, string concept,
        decimal amount, CashStaffCard registeredBy, Guid? approvedBy = null, CancellationToken ct = default,
        bool computedByServer = false)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var userId = ParseStaff(registeredBy.Id);

        if (await Outflows(db, propertyId).AsNoTracking().FirstOrDefaultAsync(o => o.CommandId == command, ct) is { } repeated)
            return ToRow(repeated);

        var shift = await OpenShiftAsync(db, propertyId, userId, tracked: true, ct);

        if (shift is null || shift.Id != shiftId)
            throw new InvalidOperationException("El turno ya no está abierto. Actualiza la vista.");

        var now = clock.GetUtcNow().UtcDateTime;
        var live = await LiveAsync(db, shift, now, ct);
        var (clean, value) = CashCutRules.Outflow(concept, amount, live.ExpectedCash);

        if (!computedByServer && approvedBy is null
            && CashCutRules.NeedsApproval(value, (await SettingsAsync(propertyId, ct)).OutflowLimit))
            throw new InvalidOperationException(CashCutRules.OutflowApprovalMessage);

        var outflow = new E.CashOutflow
        {
            Id = Guid.CreateVersion7(),
            PropertyId = propertyId,
            CashShiftId = shift.Id,
            CommandId = command,
            Concept = clean,
            Amount = value,
            RegisteredByUserId = userId,
            RegisteredByName = registeredBy.Name,
            AtUtc = now,
            ApprovedByUserId = approvedBy
        };

        db.CashOutflows.Add(outflow);
        shift.UpdatedAtUtc = now;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateConcurrencyException ex)
        {
            log.LogWarning(ex, "Salida de efectivo en el turno {Code} cruzada con otro movimiento.", shift.Code);
            throw new InvalidOperationException(RaceMessage);
        }
        catch (DbUpdateException ex) when (IsDuplicate(ex))
        {
            db.ChangeTracker.Clear();

            if (await Outflows(db, propertyId).AsNoTracking().FirstOrDefaultAsync(o => o.CommandId == command, ct) is { } winner)
                return ToRow(winner);

            throw;
        }

        return ToRow(outflow);
    }

    /// <summary>
    /// Guarda un arqueo. El Z cierra el turno.
    /// </summary>
    public async Task<CashCutRow> SaveCutAsync(Guid propertyId, CashCutDraft draft, CashStaffCard recordedBy,
        CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var recorderId = ParseStaff(recordedBy.Id);

        draft.CounterPin = "";

        if (await CutByCommandAsync(db, propertyId, draft.CommandId, ct) is { } repeated) return repeated;

        for (var attempt = 1; ; attempt++)
        {
            var shift = await OpenShiftAsync(db, propertyId, recorderId, tracked: true, ct);

            if (shift is null || shift.Id != draft.ShiftId)
                throw new InvalidOperationException("El turno ya no está abierto. Actualiza la vista.");

            var now = clock.GetUtcNow().UtcDateTime;
            var live = await LiveAsync(db, shift, now, ct);
            var staff = await StaffAsync(db, propertyId, ct);

            if (CashCutRules.Validate(live, draft, staff) is { } error)
                throw new InvalidOperationException(error);

            if (draft.CountedById != shift.OpenedByUserId.ToString())
                throw new InvalidOperationException("La caja la cuenta quien la tiene: elige a su dueño en «Contó».");

            var limit = (await SettingsAsync(propertyId, ct)).DiscrepancyLimit;
            var counter = staff.Single(s => s.Id == draft.CountedById);
            var receiver = staff.FirstOrDefault(s => s.Id == draft.ReceiverId);
            var banks = CashCutRules.Reconcile(live, draft);
            var codes = await Cuts(db, propertyId).AsNoTracking().Select(c => c.Code).ToListAsync(ct);

            var cut = new E.CashCut
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                CashShiftId = shift.Id,
                Code = CashCutRules.NextCutCode(draft.Kind, codes),
                CommandId = draft.CommandId,
                Type = CashCutRules.ToEntity(draft.Kind),
                OpeningFloat = live.OpeningFloat,
                CashReceipts = live.CashReceipts,
                CashRefunds = live.CashRefunds,
                OutflowsTotal = live.Outflows.Sum(o => o.Amount),
                ExpectedCash = live.ExpectedCash,
                CountedCash = draft.CountedCash,
                RetainedFloat = draft.RetainedFloat,
                TransferExpected = Bank(live, CashBankMethod.Transfer).Expected,
                TransferConfirmed = Bank(banks, CashBankMethod.Transfer).Confirmed,
                PosExpected = Bank(live, CashBankMethod.Pos).Expected,
                PosConfirmed = Bank(banks, CashBankMethod.Pos).Confirmed,
                StripeExpected = Bank(live, CashBankMethod.Stripe).Expected,
                MercadoPagoExpected = Bank(live, CashBankMethod.MercadoPago).Expected,
                CountedByUserId = Guid.Parse(counter.Id),
                CountedByName = counter.Name,
                ReceivedByUserId = receiver is null ? null : Guid.Parse(receiver.Id),
                ReceivedByName = receiver?.Name,
                RecordedByUserId = recorderId,
                RecordedByName = recordedBy.Name,
                IdentitySource = CashCutRules.IdentitySource(counter.Id, recordedBy.Id),
                Notes = draft.Notes.Trim(),
                CreatedAtUtc = now,
                DiscrepancyLimit = limit,
                IsFlagged = CashCutRules.IsFlagged(draft.Kind, live.ExpectedCash, draft.CountedCash, limit)
            };

            foreach (var d in draft.Denominations)
            {
                cut.Denominations.Add(new E.CashCutDenomination
                {
                    Id = Guid.CreateVersion7(), PropertyId = propertyId, CashCutId = cut.Id,
                    Value = d.Value, IsBill = d.IsBill, Quantity = d.Quantity
                });
            }

            foreach (var o in live.Outflows)
            {
                cut.Outflows.Add(new E.CashCutOutflow
                {
                    Id = Guid.CreateVersion7(), PropertyId = propertyId, CashCutId = cut.Id,
                    SourceId = o.Id, IsSupplyPurchase = o.IsSupplyPurchase, Concept = o.Concept, Amount = o.Amount,
                    RegisteredByUserId = Guid.TryParse(o.RegisteredBy.StaffId, out var by) ? by : null,
                    RegisteredByName = o.RegisteredBy.Name, AtUtc = o.At.UtcDateTime
                });
            }

            db.CashCuts.Add(cut);

            shift.UpdatedAtUtc = now;

            if (draft.Kind == CashCutKind.Final)
            {
                shift.Status = CashShiftStatus.Closed;
                shift.ClosedAtUtc = now;
            }

            try
            {
                await db.SaveChangesAsync(ct);

                log.LogInformation("Corte {Code} del turno {Shift}: esperado {Expected}, contado {Counted}.",
                    cut.Code, shift.Code, cut.ExpectedCash, cut.CountedCash);

                return (await CutByCommandAsync(db, propertyId, draft.CommandId, ct))!;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                db.ChangeTracker.Clear();
                log.LogWarning(ex, "Corte del turno {Code} cruzado con otro movimiento.", shift.Code);

                return await CutByCommandAsync(db, propertyId, draft.CommandId, ct)
                    ?? throw new InvalidOperationException(RaceMessage);
            }
            catch (DbUpdateException ex) when (IsDuplicate(ex))
            {
                db.ChangeTracker.Clear();

                if (await CutByCommandAsync(db, propertyId, draft.CommandId, ct) is { } winner) return winner;

                if (attempt >= CodeAttempts) throw new InvalidOperationException("No se pudo registrar el corte. Inténtalo de nuevo.");

                log.LogWarning("Folio de corte repetido en la propiedad {PropertyId}; reintento {Attempt}.", propertyId, attempt);
            }
        }
    }

    /// <summary>
    /// Las cajitas del día en la hora del hotel: las que se abrieron ese día y las que siguen abiertas.
    /// </summary>
    public async Task<CashBoxDay> DayAsync(Guid propertyId, DateOnly day, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var zone = clock.LocalTimeZone;
        var from = TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(TimeOnly.MinValue), zone);
        var to = TimeZoneInfo.ConvertTimeToUtc(day.AddDays(1).ToDateTime(TimeOnly.MinValue), zone);
        var monthStart = TimeZoneInfo.ConvertTimeToUtc(new DateTime(day.Year, day.Month, 1), zone);

        var shifts = await Shifts(db, propertyId).AsNoTracking()
            .Where(s => (s.OpenedAtUtc >= from && s.OpenedAtUtc < to) || s.Status == CashShiftStatus.Open)
            .OrderBy(s => s.OpenedAtUtc)
            .Select(s => new
            {
                s.Id, s.Code, s.OpenedByUserId, s.OpenedByName, s.OpenedAtUtc, s.ClosedAtUtc, s.OpeningFloat,
                Final = s.Cuts.Where(c => c.Type == CashCutType.Final)
                    .Select(c => new { c.Id, c.Code, c.ExpectedCash, c.CountedCash, c.Notes, c.IsFlagged, c.ReviewedByName, c.ReviewNote })
                    .FirstOrDefault()
            })
            .ToListAsync(ct);

        var holders = shifts.Select(s => s.OpenedByUserId).Distinct().ToList();

        var flags = await Cuts(db, propertyId).AsNoTracking()
            .Where(c => c.IsFlagged && c.CreatedAtUtc >= monthStart && c.CreatedAtUtc < to && holders.Contains(c.Shift!.OpenedByUserId))
            .GroupBy(c => c.Shift!.OpenedByUserId)
            .Select(g => new { Holder = g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Holder, g => g.Count, ct);

        var rows = shifts.Select(s => new CashBoxDayRow(
            s.Id, s.Code, new CashStaffCard(s.OpenedByUserId.ToString(), s.OpenedByName), Local(s.OpenedAtUtc),
            s.ClosedAtUtc is { } closed ? Local(closed) : null, s.OpeningFloat,
            s.Final?.ExpectedCash, s.Final?.CountedCash, s.Final?.Id, s.Final?.Code, s.Final?.Notes ?? "",
            s.Final?.IsFlagged ?? false, flags.GetValueOrDefault(s.OpenedByUserId),
            s.Final?.ReviewedByName, s.Final?.ReviewNote)).ToList();

        return new CashBoxDay(day, (await SettingsAsync(propertyId, ct)).DiscrepancyLimit, rows);
    }

    /// <summary>
    /// Gerencia revisa una bandera roja y deja su nota. La bandera se queda; solo se marca revisada.
    /// </summary>
    public async Task ReviewAsync(Guid propertyId, Guid cutId, string note, CashStaffCard reviewer, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var reviewerId = ParseStaff(reviewer.Id);
        var clean = note?.Trim() ?? "";

        if (clean.Length == 0)
            throw new InvalidOperationException("Escribe la nota de la revisión.");
        if (clean.Length > 300)
            throw new InvalidOperationException("La nota admite hasta 300 caracteres.");

        var cut = await Cuts(db, propertyId).Include(c => c.Shift).FirstOrDefaultAsync(c => c.Id == cutId, ct)
            ?? throw new InvalidOperationException("Ese corte ya no existe.");

        if (!cut.IsFlagged)
            throw new InvalidOperationException("Ese corte no tiene bandera roja.");
        if (cut.ReviewedAtUtc is not null)
            throw new InvalidOperationException($"Ya lo revisó {cut.ReviewedByName}.");
        if (cut.Shift!.OpenedByUserId == reviewerId)
            throw new InvalidOperationException("No puedes revisar el descuadre de tu propia caja.");

        cut.ReviewedByUserId = reviewerId;
        cut.ReviewedByName = reviewer.Name;
        cut.ReviewedAtUtc = clock.GetUtcNow().UtcDateTime;
        cut.ReviewNote = clean;

        await db.SaveChangesAsync(ct);
        log.LogInformation("Bandera roja del corte {Code} revisada.", cut.Code);
    }

    /// <summary>
    /// Quien contó deja el motivo de la diferencia de su corte, ya con el resultado a la vista. Una sola vez y antes de la revisión de gerencia.
    /// </summary>
    public async Task ExplainAsync(Guid propertyId, Guid cutId, string note, CashStaffCard author, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var authorId = ParseStaff(author.Id);
        var clean = note?.Trim() ?? "";

        if (clean.Length == 0)
            throw new InvalidOperationException("Escribe el motivo de la diferencia.");
        if (clean.Length > CashCutRules.MaxNotes)
            throw new InvalidOperationException($"El motivo admite hasta {CashCutRules.MaxNotes} caracteres.");

        var cut = await Cuts(db, propertyId).AsNoTracking().Include(c => c.Shift).FirstOrDefaultAsync(c => c.Id == cutId, ct)
            ?? throw new InvalidOperationException("Ese corte ya no existe.");

        if (cut.Shift!.OpenedByUserId != authorId)
            throw new InvalidOperationException("Solo quien tiene la caja explica la diferencia de su corte.");
        if (!CashCutRules.HasDifference(cut))
            throw new InvalidOperationException("Ese corte cuadró: no hay diferencia que explicar.");
        if (cut.ReviewedAtUtc is not null)
            throw new InvalidOperationException($"Ya lo revisó {cut.ReviewedByName}.");
        if (cut.Notes.Length > 0)
            throw new InvalidOperationException("Ese corte ya tiene su explicación.");

        var written = await Cuts(db, propertyId)
            .Where(c => c.Id == cutId && c.Notes == "" && c.ReviewedAtUtc == null)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.Notes, clean), ct);

        if (written == 0)
            throw new InvalidOperationException("El corte cambió hace un instante. Actualiza la vista.");

        log.LogInformation("Diferencia del corte {Code} explicada por quien contó.", cut.Code);
    }

    /// <summary>Guarda las reglas de caja del hotel.</summary>
    public async Task<CashRules> SaveRulesAsync(Guid propertyId, CashRules rules, CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        decimal[] amounts = [rules.DiscrepancyLimit, rules.OutflowLimit, rules.DefaultFloat];

        if (amounts.Any(x => x < 0 || x > 1_000_000 || decimal.Round(x, 2) != x))
            throw new InvalidOperationException("Los importes deben ser cero o más, hasta un millón y con hasta dos decimales.");

        var row = await db.PropertyCashSettings.IgnoreQueryFilters().FirstOrDefaultAsync(s => s.PropertyId == propertyId, ct);

        if (row is null)
        {
            row = new E.PropertyCashSettings { PropertyId = propertyId };
            db.PropertyCashSettings.Add(row);
        }

        row.DiscrepancyLimit = rules.DiscrepancyLimit;
        row.OutflowLimit = rules.OutflowLimit;
        row.DefaultFloat = rules.DefaultFloat;
        row.UpdatedAtUtc = clock.GetUtcNow().UtcDateTime;

        await db.SaveChangesAsync(ct);
        return rules;
    }

    /// <summary>El turno con lo que debería haber en caja a <paramref name="untilUtc"/>.</summary>
    private async Task<CashShiftRow> LiveAsync(AppDbContext db, E.CashShift shift, DateTime untilUtc, CancellationToken ct)
    {
        var propertyId = shift.PropertyId;

        var desk = await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.CashShiftId == shift.Id)
            .Select(p => new Movement(p.Provider, p.PaymentType, p.Status, p.Amount))
            .ToListAsync(ct);

        var all = desk;

        CashBankRow BankOf(CashBankMethod method, PaymentProvider provider)
        {
            var net = Net(all, provider);
            return new CashBankRow(method, net, net);
        }

        var outflows = await OutflowsOfAsync(db, shift, untilUtc, ct);

        return new CashShiftRow(shift.Id, shift.Code,
            new CashAuditStamp(shift.OpenedByUserId.ToString(), shift.OpenedByName, Local(shift.OpenedAtUtc)),
            shift.OpeningFloat,
            Receipts(all, PaymentProvider.Cash),
            Refunds(all, PaymentProvider.Cash),
            outflows,
            [
                BankOf(CashBankMethod.Transfer, PaymentProvider.Transfer),
                BankOf(CashBankMethod.Pos, PaymentProvider.PosTerminal),
                BankOf(CashBankMethod.Stripe, PaymentProvider.Stripe),
                BankOf(CashBankMethod.MercadoPago, PaymentProvider.MercadoPago)
            ]) { FloatSource = shift.FloatSource };
    }

    /// <summary>
    /// Las salidas del turno: retiros registrados aquí y compras de Insumos en efectivo.
    /// </summary>
    private async Task<IReadOnlyList<CashOutflowRow>> OutflowsOfAsync(AppDbContext db, E.CashShift shift, DateTime untilUtc,
        CancellationToken ct)
    {
        var manual = await Outflows(db, shift.PropertyId).AsNoTracking()
            .Where(o => o.CashShiftId == shift.Id && o.AtUtc <= untilUtc)
            .ToListAsync(ct);

        var purchases = await db.SupplyMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.PropertyId == shift.PropertyId
                && m.Type == StockMovementType.Entry
                && m.Payment == StockPayment.Cash
                && m.PurchaseUnitCost != null
                && m.StaffUserId == shift.OpenedByUserId
                && m.AtUtc >= shift.OpenedAtUtc && m.AtUtc <= untilUtc)
            .Select(m => new { m.Id, m.AtUtc, m.ItemName, m.PurchaseUnitCost, m.Before, m.After, m.StaffUserId, m.StaffName })
            .ToListAsync(ct);

        return
        [
            .. manual.Select(ToRow),
            .. purchases
                .Select(m => new CashOutflowRow(m.Id, Local(m.AtUtc), $"Compra de insumos · {m.ItemName}",
                    Math.Round(m.PurchaseUnitCost!.Value * (m.After - m.Before), 2),
                    new CashAuditStamp(m.StaffUserId?.ToString() ?? "", m.StaffName, Local(m.AtUtc)), true))
                .Where(o => o.Amount > 0)
        ];
    }

    private sealed record Movement(PaymentProvider Provider, PaymentType Type, PaymentStatus Status, decimal Amount);

    /// <summary>
    /// Cobros de un canal. Un cobro reembolsado entero sigue contando como
    /// cobro: el reembolso se resta aparte, que es como se movió el dinero.
    /// </summary>
    private static decimal Receipts(IEnumerable<Movement> rows, PaymentProvider provider) =>
        rows.Where(r => r.Provider == provider && r.Type != PaymentType.Refund
                && r.Status is PaymentStatus.Succeeded or PaymentStatus.Refunded)
            .Sum(r => r.Amount);

    private static decimal Refunds(IEnumerable<Movement> rows, PaymentProvider provider) =>
        rows.Where(r => r.Provider == provider && r.Type == PaymentType.Refund && r.Status == PaymentStatus.Succeeded)
            .Sum(r => r.Amount);

    private static decimal Net(IEnumerable<Movement> rows, PaymentProvider provider)
    {
        var list = rows as IReadOnlyCollection<Movement> ?? [.. rows];
        return Receipts(list, provider) - Refunds(list, provider);
    }

    private static CashBankRow Bank(CashShiftRow shift, CashBankMethod method) => Bank(shift.Banks, method);

    private static CashBankRow Bank(IEnumerable<CashBankRow> banks, CashBankMethod method) => banks.First(b => b.Method == method);

    private IQueryable<E.CashShift> Shifts(AppDbContext db, Guid propertyId) =>
        db.CashShifts.IgnoreQueryFilters().Where(s => s.PropertyId == propertyId);

    private IQueryable<E.CashOutflow> Outflows(AppDbContext db, Guid propertyId) =>
        db.CashOutflows.IgnoreQueryFilters().Where(o => o.PropertyId == propertyId);

    private IQueryable<E.CashCut> Cuts(AppDbContext db, Guid propertyId) =>
        db.CashCuts.IgnoreQueryFilters().Where(c => c.PropertyId == propertyId);

    private async Task<E.CashShift?> OpenShiftAsync(AppDbContext db, Guid propertyId, Guid holderUserId, bool tracked, CancellationToken ct)
    {
        var query = Shifts(db, propertyId).Where(s => s.Status == CashShiftStatus.Open && s.OpenedByUserId == holderUserId);
        return await (tracked ? query : query.AsNoTracking()).FirstOrDefaultAsync(ct);
    }

    private async Task<CashCutRow?> CutByCommandAsync(AppDbContext db, Guid propertyId, Guid command, CancellationToken ct)
    {
        var cut = await Cuts(db, propertyId).AsNoTracking()
            .Include(c => c.Shift).Include(c => c.Denominations).Include(c => c.Outflows)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.CommandId == command, ct);

        return cut is null ? null : ToRow(cut);
    }

    /// <summary>
    /// El personal activo de la propiedad: quienes pueden contar o recibir.
    /// </summary>
    private async Task<IReadOnlyList<CashStaffCard>> StaffAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        var users = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId && u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName })
            .ToListAsync(ct);

        return [.. users.Select(u => new CashStaffCard(u.Id.ToString(), u.FullName))];
    }

    private CashCutRow ToRow(E.CashCut c)
    {
        var shift = c.Shift!;
        var outflows = c.Outflows.OrderBy(o => o.AtUtc)
            .Select(o => new CashOutflowRow(o.SourceId, Local(o.AtUtc), o.Concept, o.Amount,
                new CashAuditStamp(o.RegisteredByUserId?.ToString() ?? "", o.RegisteredByName, Local(o.AtUtc)),
                o.IsSupplyPurchase))
            .ToArray();

        var frozen = new CashShiftRow(shift.Id, shift.Code,
            new CashAuditStamp(shift.OpenedByUserId.ToString(), shift.OpenedByName, Local(shift.OpenedAtUtc)),
            c.OpeningFloat, c.CashReceipts, c.CashRefunds, outflows,
            [
                new(CashBankMethod.Transfer, c.TransferExpected, c.TransferExpected),
                new(CashBankMethod.Pos, c.PosExpected, c.PosExpected),
                new(CashBankMethod.Stripe, c.StripeExpected, c.StripeExpected),
                new(CashBankMethod.MercadoPago, c.MercadoPagoExpected, c.MercadoPagoExpected)
            ]) { FloatSource = shift.FloatSource };

        CashBankRow[] banks =
        [
            new(CashBankMethod.Transfer, c.TransferExpected, c.TransferConfirmed),
            new(CashBankMethod.Pos, c.PosExpected, c.PosConfirmed),
            new(CashBankMethod.Stripe, c.StripeExpected, c.StripeExpected),
            new(CashBankMethod.MercadoPago, c.MercadoPagoExpected, c.MercadoPagoExpected)
        ];

        var at = Local(c.CreatedAtUtc);

        return new CashCutRow(c.Id, c.CommandId, c.Code, CashCutRules.ToView(c.Type), frozen,
            [.. c.Denominations.OrderByDescending(d => d.IsBill).ThenByDescending(d => d.Value)
                .Select(d => new CashDenominationRow(d.Value, d.IsBill, d.Quantity))],
            banks,
            new CashAuditStamp(c.CountedByUserId.ToString(), c.CountedByName, at),
            c.ReceivedByUserId is { } receiver ? new CashAuditStamp(receiver.ToString(), c.ReceivedByName ?? "", at) : null,
            new CashAuditStamp(c.RecordedByUserId.ToString(), c.RecordedByName, at),
            c.RetainedFloat, c.Notes, c.IdentitySource)
        {
            IsFlagged = c.IsFlagged,
            DiscrepancyLimit = c.DiscrepancyLimit,
            ReviewedBy = c.ReviewedAtUtc is { } reviewedAt
                ? new CashAuditStamp(c.ReviewedByUserId?.ToString() ?? "", c.ReviewedByName ?? "", Local(reviewedAt))
                : null,
            ReviewNote = c.ReviewNote
        };
    }

    private CashOutflowRow ToRow(E.CashOutflow o) =>
        new(o.Id, Local(o.AtUtc), o.Concept, o.Amount,
            new CashAuditStamp(o.RegisteredByUserId.ToString(), o.RegisteredByName, Local(o.AtUtc)), false);

    private DateTimeOffset Local(DateTime utc) =>
        TimeZoneInfo.ConvertTime(new DateTimeOffset(DateTime.SpecifyKind(utc, DateTimeKind.Utc)), clock.LocalTimeZone);

    private static Guid ParseStaff(string id) =>
        Guid.TryParse(id, out var parsed) && parsed != Guid.Empty
            ? parsed
            : throw new InvalidOperationException("No hay un usuario de sesión válido para registrar en caja.");

    private static bool IsDuplicate(DbUpdateException ex) =>
        ex.InnerException is SqlException sql && Duplicate.Contains(sql.Number);
}
