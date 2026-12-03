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
/// <remarks>
/// <para>
/// <b>Sustituye a <c>CashShiftMockService</c></b> con el mismo contrato de
/// <c>CashShiftViews.cs</c>, para que la pantalla cambie de fuente sin cambiar
/// de modelo. Lo único que la vista previa no tenía es abrir turno y
/// registrar una salida: allí el turno ya venía abierto y las salidas eran de
/// muestra.
/// </para>
/// <para>
/// <b>De dónde sale el esperado.</b> Efectivo, transferencia y terminal: los
/// movimientos de <c>core.Payments</c> sellados con el turno. Stripe y Mercado
/// Pago: los de la ventana del turno, porque nadie los teclea. Salidas: las de
/// <c>ops.CashOutflows</c> y las compras de Insumos pagadas en efectivo de
/// <c>ops.SupplyMovements</c>, leídas de su fila y nunca copiadas.
/// </para>
/// <para>
/// <b>Recibe la propiedad y el usuario de quien llama</b>, sin sesión propia,
/// igual que <c>GuestOrderStore</c>: así se prueba contra la base sin montar
/// un circuito. Los permisos los comprueba <see cref="CashShiftService"/>.
/// </para>
/// </remarks>
public sealed class CashShiftStore(AppDbContext db, TimeProvider clock, ILogger<CashShiftStore> log)
{
    /// <summary>Cuántas veces se reintenta un folio que otro acaba de tomar.</summary>
    private const int CodeAttempts = 4;

    /// <summary>Cuántos cortes enseña el historial.</summary>
    public const int HistorySize = 30;

    private static readonly int[] Duplicate = [2601, 2627];

    private const string RaceMessage =
        "Alguien más registró un corte o una salida en este turno hace un instante. Actualiza la vista y vuelve a contar.";

    // ─────────────────────────────── lectura ───────────────────────────────

    /// <summary>El turno abierto con sus importes a esta hora, el historial y el personal.</summary>
    public async Task<CashShiftSnapshot> GetSnapshotAsync(Guid propertyId, CancellationToken ct = default)
    {
        var open = await OpenShiftAsync(propertyId, tracked: false, ct);
        var active = open is null ? null : await LiveAsync(open, clock.GetUtcNow().UtcDateTime, ct);

        var cuts = await Cuts(propertyId)
            .AsNoTracking()
            .Include(c => c.Shift)
            .Include(c => c.Denominations)
            .Include(c => c.Outflows)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Take(HistorySize)
            .AsSplitQuery()
            .ToListAsync(ct);

        return new CashShiftSnapshot(active, [.. cuts.Select(ToRow)], await StaffAsync(propertyId, ct));
    }

    /// <summary>
    /// El fondo que se propone al abrir: lo que dejó el último Z para el turno siguiente.
    /// </summary>
    public async Task<decimal> SuggestedOpeningFloatAsync(Guid propertyId, CancellationToken ct = default) =>
        await Cuts(propertyId)
            .Where(c => c.Type == CashCutType.Final)
            .OrderByDescending(c => c.CreatedAtUtc)
            .Select(c => (decimal?)c.RetainedFloat)
            .FirstOrDefaultAsync(ct) ?? 0m;

    /// <summary>
    /// Un borrador de arqueo con las confirmaciones de banco ya puestas en lo esperado.
    /// </summary>
    /// <remarks>
    /// El fondo que se queda arranca en el de apertura, que es lo normal: el
    /// turno siguiente empieza con lo mismo que empezó este.
    /// </remarks>
    public async Task<CashCutDraft> CreateDraftAsync(Guid propertyId, CashCutKind kind, Guid countedBy,
        CancellationToken ct = default)
    {
        var open = await OpenShiftAsync(propertyId, tracked: false, ct)
            ?? throw new InvalidOperationException("No hay un turno abierto para arquear.");

        var live = await LiveAsync(open, clock.GetUtcNow().UtcDateTime, ct);

        return new CashCutDraft
        {
            ShiftId = open.Id,
            Kind = kind,
            CountedById = countedBy.ToString(),
            TransferConfirmed = Bank(live, CashBankMethod.Transfer).Expected,
            PosConfirmed = Bank(live, CashBankMethod.Pos).Expected,
            RetainedFloat = open.OpeningFloat
        };
    }

    // ─────────────────────────────── escritura ───────────────────────────────

    /// <summary>
    /// Abre la caja con un fondo.
    /// </summary>
    /// <param name="command">El comando del botón: un doble clic devuelve el mismo turno.</param>
    /// <param name="openedBy">El usuario de la sesión. Nunca uno elegido en pantalla.</param>
    public async Task<CashShiftRow> OpenAsync(Guid propertyId, Guid command, decimal openingFloat,
        CashStaffCard openedBy, CancellationToken ct = default)
    {
        var amount = CashCutRules.OpeningFloat(openingFloat);
        var userId = ParseStaff(openedBy.Id);

        if (await Shifts(propertyId).AsNoTracking().FirstOrDefaultAsync(s => s.CommandId == command, ct) is { } repeated)
            return await LiveAsync(repeated, clock.GetUtcNow().UtcDateTime, ct);

        if (await OpenShiftAsync(propertyId, tracked: false, ct) is not null)
            throw new InvalidOperationException("Ya hay un turno abierto. Ciérralo con un corte Z antes de abrir otro.");

        for (var attempt = 1; ; attempt++)
        {
            var now = clock.GetUtcNow();
            var day = DateOnly.FromDateTime(clock.GetLocalNow().DateTime);
            var codes = await Shifts(propertyId).AsNoTracking().Select(s => s.Code).ToListAsync(ct);

            var shift = new E.CashShift
            {
                Id = Guid.CreateVersion7(),
                PropertyId = propertyId,
                Code = CashCutRules.NextShiftCode(day, codes),
                CommandId = command,
                Status = CashShiftStatus.Open,
                OpeningFloat = amount,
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
                return await LiveAsync(shift, now.UtcDateTime, ct);
            }
            catch (DbUpdateException ex) when (IsDuplicate(ex))
            {
                db.ChangeTracker.Clear();

                if (await Shifts(propertyId).AsNoTracking().FirstOrDefaultAsync(s => s.CommandId == command, ct) is { } winner)
                    return await LiveAsync(winner, clock.GetUtcNow().UtcDateTime, ct);

                // Lo que chocó fue el índice de «una sola caja abierta»: otra
                // recepción abrió en el mismo instante.
                if (await OpenShiftAsync(propertyId, tracked: false, ct) is not null)
                    throw new InvalidOperationException("Otra recepción acaba de abrir el turno. Actualiza la vista.");

                if (attempt >= CodeAttempts) throw new InvalidOperationException("No se pudo abrir el turno. Inténtalo de nuevo.");
            }
        }
    }

    /// <summary>
    /// Registra efectivo que sale de la caja: un retiro a gerencia, un pago menor.
    /// </summary>
    /// <remarks>
    /// No deja sacar más de lo que debería haber. Las compras de Insumos no
    /// pasan por aquí: ya se cuentan desde su movimiento.
    /// </remarks>
    public async Task<CashOutflowRow> RegisterOutflowAsync(Guid propertyId, Guid shiftId, Guid command, string concept,
        decimal amount, CashStaffCard registeredBy, CancellationToken ct = default)
    {
        var userId = ParseStaff(registeredBy.Id);

        if (await Outflows(propertyId).AsNoTracking().FirstOrDefaultAsync(o => o.CommandId == command, ct) is { } repeated)
            return ToRow(repeated);

        var shift = await OpenShiftAsync(propertyId, tracked: true, ct);

        if (shift is null || shift.Id != shiftId)
            throw new InvalidOperationException("El turno ya no está abierto. Actualiza la vista.");

        var now = clock.GetUtcNow().UtcDateTime;
        var live = await LiveAsync(shift, now, ct);
        var (clean, value) = CashCutRules.Outflow(concept, amount, live.ExpectedCash);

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
            AtUtc = now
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

            if (await Outflows(propertyId).AsNoTracking().FirstOrDefaultAsync(o => o.CommandId == command, ct) is { } winner)
                return ToRow(winner);

            throw;
        }

        return ToRow(outflow);
    }

    /// <summary>
    /// Guarda un arqueo. El Z cierra el turno.
    /// </summary>
    /// <param name="recordedBy">El usuario de la sesión: el único cuya identidad está comprobada.</param>
    /// <remarks>
    /// <para>
    /// El esperado se recalcula aquí, con lo que hay en la base ahora; del
    /// borrador solo se toman el conteo, las confirmaciones de banco, las
    /// identidades declaradas y las observaciones.
    /// </para>
    /// <para>
    /// <b>El PIN de mostrador no se guarda ni se verifica</b>: no existe todavía
    /// un directorio de personal con PIN contra el que comprobarlo. Por eso
    /// <c>IdentitySource</c> dice «declarada» cuando contó otra persona.
    /// </para>
    /// </remarks>
    public async Task<CashCutRow> SaveCutAsync(Guid propertyId, CashCutDraft draft, CashStaffCard recordedBy,
        CancellationToken ct = default)
    {
        var recorderId = ParseStaff(recordedBy.Id);

        // El PIN no sale de esta llamada, pase lo que pase.
        draft.CounterPin = "";

        if (await CutByCommandAsync(propertyId, draft.CommandId, ct) is { } repeated) return repeated;

        for (var attempt = 1; ; attempt++)
        {
            var shift = await OpenShiftAsync(propertyId, tracked: true, ct);

            if (shift is null || shift.Id != draft.ShiftId)
                throw new InvalidOperationException("El turno ya no está abierto. Actualiza la vista.");

            var now = clock.GetUtcNow().UtcDateTime;
            var live = await LiveAsync(shift, now, ct);
            var staff = await StaffAsync(propertyId, ct);

            if (CashCutRules.Validate(live, draft, staff) is { } error)
                throw new InvalidOperationException(error);

            var counter = staff.Single(s => s.Id == draft.CountedById);
            var receiver = staff.FirstOrDefault(s => s.Id == draft.ReceiverId);
            var banks = CashCutRules.Reconcile(live, draft);
            var codes = await Cuts(propertyId).AsNoTracking().Select(c => c.Code).ToListAsync(ct);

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
                CreatedAtUtc = now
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

                return (await CutByCommandAsync(propertyId, draft.CommandId, ct))!;
            }
            catch (DbUpdateConcurrencyException ex)
            {
                db.ChangeTracker.Clear();
                log.LogWarning(ex, "Corte del turno {Code} cruzado con otro movimiento.", shift.Code);

                // Si el que se adelantó fue este mismo comando —un doble envío—,
                // el corte ya existe y es el bueno.
                return await CutByCommandAsync(propertyId, draft.CommandId, ct)
                    ?? throw new InvalidOperationException(RaceMessage);
            }
            catch (DbUpdateException ex) when (IsDuplicate(ex))
            {
                db.ChangeTracker.Clear();

                if (await CutByCommandAsync(propertyId, draft.CommandId, ct) is { } winner) return winner;

                if (attempt >= CodeAttempts) throw new InvalidOperationException("No se pudo registrar el corte. Inténtalo de nuevo.");

                log.LogWarning("Folio de corte repetido en la propiedad {PropertyId}; reintento {Attempt}.", propertyId, attempt);
            }
        }
    }

    // ──────────────────────────────── cálculo ────────────────────────────────

    /// <summary>El turno con lo que debería haber en caja a <paramref name="untilUtc"/>.</summary>
    private async Task<CashShiftRow> LiveAsync(E.CashShift shift, DateTime untilUtc, CancellationToken ct)
    {
        var propertyId = shift.PropertyId;

        // Lo de mostrador, por el sello. Se traen las filas y se suma aquí: son
        // las de un turno, y así el criterio de qué cuenta queda en un sitio.
        var desk = await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.CashShiftId == shift.Id)
            .Select(p => new Movement(p.Provider, p.PaymentType, p.Status, p.Amount))
            .ToListAsync(ct);

        // Las pasarelas, por la ventana: nadie las registra en recepción.
        var gateways = await db.Payments.IgnoreQueryFilters().AsNoTracking()
            .Where(p => p.PropertyId == propertyId && p.CashShiftId == null
                && (p.Provider == PaymentProvider.Stripe || p.Provider == PaymentProvider.MercadoPago)
                && p.PaidAtUtc >= shift.OpenedAtUtc && p.PaidAtUtc <= untilUtc)
            .Select(p => new Movement(p.Provider, p.PaymentType, p.Status, p.Amount))
            .ToListAsync(ct);

        var all = desk.Concat(gateways).ToList();

        CashBankRow BankOf(CashBankMethod method, PaymentProvider provider)
        {
            var net = Net(all, provider);
            return new CashBankRow(method, net, net);
        }

        var outflows = await OutflowsOfAsync(shift, untilUtc, ct);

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
            ]);
    }

    /// <summary>
    /// Las salidas del turno: retiros registrados aquí y compras de Insumos en efectivo.
    /// </summary>
    /// <remarks>
    /// Las compras se leen por la ventana del turno: su hora la pone el
    /// servidor al registrarlas, no quien las teclea, así que no hay compra de
    /// ayer que caiga hoy.
    /// </remarks>
    private async Task<IReadOnlyList<CashOutflowRow>> OutflowsOfAsync(E.CashShift shift, DateTime untilUtc,
        CancellationToken ct)
    {
        var manual = await Outflows(shift.PropertyId).AsNoTracking()
            .Where(o => o.CashShiftId == shift.Id && o.AtUtc <= untilUtc)
            .ToListAsync(ct);

        var purchases = await db.SupplyMovements.IgnoreQueryFilters().AsNoTracking()
            .Where(m => m.PropertyId == shift.PropertyId
                && m.Type == StockMovementType.Entry
                && m.Payment == StockPayment.Cash
                && m.PurchaseUnitCost != null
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

    // ──────────────────────────────── interno ────────────────────────────────

    private IQueryable<E.CashShift> Shifts(Guid propertyId) =>
        db.CashShifts.IgnoreQueryFilters().Where(s => s.PropertyId == propertyId);

    private IQueryable<E.CashOutflow> Outflows(Guid propertyId) =>
        db.CashOutflows.IgnoreQueryFilters().Where(o => o.PropertyId == propertyId);

    private IQueryable<E.CashCut> Cuts(Guid propertyId) =>
        db.CashCuts.IgnoreQueryFilters().Where(c => c.PropertyId == propertyId);

    private async Task<E.CashShift?> OpenShiftAsync(Guid propertyId, bool tracked, CancellationToken ct)
    {
        var query = Shifts(propertyId).Where(s => s.Status == CashShiftStatus.Open);
        return await (tracked ? query : query.AsNoTracking()).FirstOrDefaultAsync(ct);
    }

    private async Task<CashCutRow?> CutByCommandAsync(Guid propertyId, Guid command, CancellationToken ct)
    {
        var cut = await Cuts(propertyId).AsNoTracking()
            .Include(c => c.Shift).Include(c => c.Denominations).Include(c => c.Outflows)
            .AsSplitQuery()
            .FirstOrDefaultAsync(c => c.CommandId == command, ct);

        return cut is null ? null : ToRow(cut);
    }

    /// <summary>
    /// El personal activo de la propiedad: quienes pueden contar o recibir.
    /// </summary>
    /// <remarks>
    /// Sale de <c>auth.Users</c>. Ya no hay nombres de muestra: un arqueo solo
    /// puede nombrar a alguien que tiene cuenta en esta propiedad.
    /// </remarks>
    private async Task<IReadOnlyList<CashStaffCard>> StaffAsync(Guid propertyId, CancellationToken ct)
    {
        var users = await db.Users.IgnoreQueryFilters().AsNoTracking()
            .Where(u => u.PropertyId == propertyId && u.IsActive)
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, u.FullName })
            .ToListAsync(ct);

        // El id se convierte a texto aquí y no en la consulta: SQL Server lo
        // devuelve en mayúsculas y no casaría con el de la sesión.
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
            ]);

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
            c.RetainedFloat, c.Notes, c.IdentitySource);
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
