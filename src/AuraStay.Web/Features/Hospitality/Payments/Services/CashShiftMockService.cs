using AuraStay.Web.Features.Hospitality.Payments.Models;

namespace AuraStay.Web.Features.Hospitality.Payments.Services;

/// <summary>Arqueos de muestra aislados del libro real; no registra pagos ni egresos.</summary>
public sealed class CashShiftMockService
{
    private readonly List<CashCutRow> _history = [];
    private readonly List<CashStaffCard> _staff = [new("ana", "Ana López"), new("carlos", "Carlos Ruiz"), new("sofia", "Sofía Vega")];
    private CashShiftRow? _active;
    private CashStaffCard? _sessionStaff;
    public Task<CashShiftSnapshot> GetSnapshotAsync(CashStaffCard sessionStaff)
    {
        if (_sessionStaff is null)
        {
            _sessionStaff = sessionStaff;
            if (_staff.All(x => x.Id != sessionStaff.Id)) _staff.Add(sessionStaff);
            Seed();
        }
        return Task.FromResult(new CashShiftSnapshot(_active, _history.ToArray(), _staff.ToArray()));
    }
    public Task<CashCutDraft> CreateDraftAsync(CashCutKind kind)
    {
        if (_active is not { } shift || _sessionStaff is null) throw new InvalidOperationException("No hay un turno abierto para arquear.");
        return Task.FromResult(new CashCutDraft
        {
            ShiftId = shift.Id, Kind = kind, CountedById = _sessionStaff.Id,
            TransferConfirmed = shift.Banks.First(x => x.Method == CashBankMethod.Transfer).Expected,
            PosConfirmed = shift.Banks.First(x => x.Method == CashBankMethod.Pos).Expected
        });
    }
    public Task<CashCutRow> SaveAsync(CashCutDraft draft)
    {
        // El mismo comando devuelve la misma instantánea, incluso después de cerrar el turno.
        if (_history.FirstOrDefault(x => x.CommandId == draft.CommandId) is { } previous) return Task.FromResult(previous);
        if (_active is not { } shift || shift.Id != draft.ShiftId || _sessionStaff is null)
            throw new InvalidOperationException("El turno ya no está abierto. Actualiza la vista.");
        var banks = Reconcile(shift, draft);
        var error = Validate(shift, draft, _staff);
        if (error is not null) throw new InvalidOperationException(error);
        var now = DateTimeOffset.Now;
        var counter = _staff.Single(x => x.Id == draft.CountedById);
        var receiver = _staff.FirstOrDefault(x => x.Id == draft.ReceiverId);
        var row = new CashCutRow(Guid.NewGuid(), draft.CommandId, $"{(draft.Kind == CashCutKind.Final ? "Z" : "X")}-{_history.Count + 1:0000}", draft.Kind,
            shift with { Banks = shift.Banks.ToArray(), Outflows = shift.Outflows.ToArray() },
            draft.Denominations.Select(x => new CashDenominationRow(x.Value, x.IsBill, x.Quantity)).ToArray(), banks,
            new(counter.Id, counter.Name, now), receiver is null ? null : new(receiver.Id, receiver.Name, now),
            new(_sessionStaff.Id, _sessionStaff.Name, now), draft.RetainedFloat, draft.Notes.Trim(),
            counter.Id == _sessionStaff.Id ? "Sesión actual" : "Identidad declarada en mostrador; PIN sin verificación en V1");
        draft.CounterPin = "";
        _history.Insert(0, row);
        if (draft.Kind == CashCutKind.Final) _active = null;
        return Task.FromResult(row);
    }
    // Las reglas viven en `CashCutRules`, que es lo que usa el servidor. Estos
    // dos alias quedan para que la vista previa no cambie mientras la pantalla
    // no se conecte a `CashShiftService`.
    public static IReadOnlyList<CashBankRow> Reconcile(CashShiftRow shift, CashCutDraft draft) => CashCutRules.Reconcile(shift, draft);
    public static string? Validate(CashShiftRow shift, CashCutDraft draft, IReadOnlyList<CashStaffCard> staff) =>
        CashCutRules.Validate(shift, draft, staff);
    private void Seed()
    {
        var today = new DateTimeOffset(DateTime.Today, TimeZoneInfo.Local.GetUtcOffset(DateTime.Today));
        for (var i = 0; i < 3; i++)
        {
            var at = today.AddDays(-i - 1).AddHours(7);
            var opener = _staff[i % 3]; var counter = _staff[(i + 1) % 3]; var receiver = _staff[(i + 2) % 3];
            var outflows = Outflows(at);
            var shift = new CashShiftRow(Guid.NewGuid(), $"T-{at:yyyyMMdd}-01", new(opener.Id, opener.Name, at), 1000, 6425, 250, outflows,
                [new(CashBankMethod.Transfer, 3200, 3200), new(CashBankMethod.Pos, 4800, 4800), new(CashBankMethod.Stripe, 2100, 2100), new(CashBankMethod.MercadoPago, 950, 950)]);
            int[] counts = [2, 6, 4, 5, i == 1 ? 2 : 3, 4, 12, 9, 10, 8, 4];
            var denominations = new CashCutDraft().Denominations.Select((x, n) => new CashDenominationRow(x.Value, x.IsBill, counts[n])).ToArray();
            var banks = shift.Banks.Select(x => x.Method == CashBankMethod.Pos && i == 1 ? x with { Confirmed = 4820 } : x).ToArray();
            var closed = at.AddHours(i == 2 ? 4 : 8);
            _history.Add(new(Guid.NewGuid(), Guid.NewGuid(), $"{(i == 2 ? "X" : "Z")}-{3-i:0000}", i == 2 ? CashCutKind.Partial : CashCutKind.Final,
                shift, denominations, banks, new(counter.Id, counter.Name, closed), new(receiver.Id, receiver.Name, closed.AddMinutes(4)),
                new(counter.Id, counter.Name, closed), 1000,
                i == 1 ? "Faltante de $50 en efectivo y voucher adicional de $20. Gerencia recibe para revisión." : "Conteo verificado contra movimientos y comprobantes.", "Registro histórico de muestra"));
        }
        var start = today.AddHours(7);
        _active = new(Guid.NewGuid(), $"T-{today:yyyyMMdd}-01", new("ana", "Ana López", start), 1000, 3800, 200, Outflows(start),
            [new(CashBankMethod.Transfer, 1850, 1850), new(CashBankMethod.Pos, 2460, 2460), new(CashBankMethod.Stripe, 900, 900), new(CashBankMethod.MercadoPago, 650, 650)]);
    }
    private static CashOutflowRow[] Outflows(DateTimeOffset start) =>
    [
        new(Guid.NewGuid(), start.AddHours(1), "Compra de insumos · productos de limpieza", 250, new("carlos", "Carlos Ruiz", start.AddHours(1)), true),
        new(Guid.NewGuid(), start.AddHours(2), "Retiro manual a gerencia", 200, new("sofia", "Sofía Vega", start.AddHours(2)), false)
    ];
}
