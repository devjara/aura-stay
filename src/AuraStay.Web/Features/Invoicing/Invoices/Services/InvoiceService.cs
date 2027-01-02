using AuraStay.Invoicing;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Requests.Services;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using AuraStay.Web.Features.Invoicing.Stamping.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Invoices.Services.InvoiceRows;
using static AuraStay.Web.Features.Invoicing.Settings.Services.BillingRows;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Invoices.Services;

/// <summary>
/// Las facturas del negocio. No habla con ningún proveedor: de eso se encarga <see cref="InvoiceStampingService"/>.
/// </summary>
public sealed class InvoiceService(IDbContextFactory<AppDbContext> dbFactory, InvoicingAccess access, IInvoicingCountries countries)
{
    /// <summary>Las cuentas por facturar y las facturas de los últimos días.</summary>
    public async Task<InvoiceBoard> BoardAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var propertyId = access.Property();
        var billing = await BillingRows.BillingAsync(db, countries, propertyId, ct);
        var listed = await PastCustomers.AddAsync(db, billing, propertyId, await InvoiceAccounts.ListAsync(db, billing, Since, null, ct), ct);
        var (accounts, guests) = await CustomerRequests.AddAsync(db, listed, DateOnly.FromDateTime(Since), ct);
        var rows = await db.Invoices.AsNoTracking().Include(i => i.Lines)
            .Where(i => i.CreatedAtUtc >= Since).OrderByDescending(i => i.CreatedAtUtc).ToListAsync(ct);
        var originals = rows.Where(r => r.Type == InvoiceType.Invoice && r.OriginalInvoiceId is not null).Select(r => r.OriginalInvoiceId!.Value).ToList();
        var replaced = await db.Invoices.Where(i => originals.Contains(i.Id) && i.CancelReason == CancelReason.Replaced).Select(i => i.Id).ToListAsync(ct);
        var stamps = await StampRows.ViewsAsync(db, countries, s => s.Invoice!.CreatedAtUtc >= Since, ct);

        var cancellations = await CancelRows.ViewsAsync(db, countries, c => c.Invoice!.CreatedAtUtc >= Since, ct);
        replaced.AddRange(cancellations.Where(g => g.Any(c => c.Reason == CancelReason.Replaced)).Select(g => g.Key));
        var views = rows.Select(r => InvoiceRows.View(r, r.OriginalInvoiceId is { } id && replaced.Contains(id)) with { Stamp = stamps.GetValueOrDefault(r.Id), Cancellations = [.. cancellations[r.Id]] }).ToList();
        var byId = views.ToDictionary(v => v.Id);

        return new InvoiceBoard(billing, accounts, [.. views.Select(v => v with { WaitsForCancel = v.IsOpen && Waits(v, byId) })], await access.AllowsAsync(ModuleAccess.Payments))
        {
            People = await PeopleAsync(db, views, ct),
            Guests = guests,
            Addendas = await InvoiceAddendas.ListAsync(db, ct)
        };
    }

    /// <summary>Lo mismo que <see cref="CancelRows.WaitsAsync"/>, con lo que ya se leyó.</summary>
    private static bool Waits(InvoiceView view, Dictionary<Guid, InvoiceView> byId)
    {
        var previous = view.Type == InvoiceType.CreditNote ? null : view.OriginalId;
        while (previous is { } id && byId.TryGetValue(id, out var older))
        {
            if (older.Stamp?.FiscalId is not null)
                return older.Status == InvoiceStatus.Prepared && older.Cancellations is not [.., { Reason: CancelReason.Replaced }];
            previous = older.OriginalId;
        }
        return false;
    }

    private static async Task<IReadOnlyDictionary<Guid, string>> PeopleAsync(AppDbContext db, IReadOnlyList<InvoiceView> views, CancellationToken ct)
    {
        var ids = views.SelectMany(v => new[] { v.CreatedById, v.DiscardedById, v.CancelledById, v.Stamp?.SentById }.Concat(v.Cancellations.SelectMany(c => new[] { c.RequestedById, c.KeptById })))
            .OfType<Guid>().Distinct().ToList();
        return await db.Users.IgnoreQueryFilters().AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName, ct);
    }

    /// <summary>
    /// Guarda la factura de prueba de una cuenta, en los documentos que pida el país, y devuelve el primero. Repetir la operación devuelve el que ya estaba.
    /// </summary>
    public async Task<InvoiceView> PrepareAsync(InvoiceDraft draft, CancellationToken ct = default)
    {
        var propertyId = await access.EditorAsync();
        var account = new InvoiceRef(draft.Source, draft.AccountId);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);

        if (await FindAsync(db, draft.Command, ct) is { } repeated)
            return InvoiceRows.RefOf(repeated) == account ? InvoiceRows.View(repeated) : throw Refused("ErrTaken");

        var billing = await BillingRows.ReadyBillingAsync(db, countries, propertyId, ct);
        var found = (await InvoiceAccounts.ListAsync(db, billing, Since, account, ct)).SingleOrDefault() ?? throw Refused("ErrAccount");
        CheckCurrency(billing, found);
        if (found.Total != draft.Total)
            throw Refused("ErrChanged");

        var customer = InvoiceRows.Clean(draft.Customer);
        List<E.Invoice> rows = [];
        var extras = await InvoiceAddendas.RequireAsync(db, billing, customer, ct);
        foreach (var document in InvoiceRows.PlanAll(billing, customer, found.Charges, InvoicePayments.Settled(found.Receipts, draft.Card)))
        {
            var row = InvoiceRows.New(rows.Count == 0 ? draft.Command : Guid.CreateVersion7(), propertyId, InvoiceType.Invoice, billing, document,
                customer.Kind, found.Currency, found.Name, found.Label, access.UserId);
            InvoiceRows.Assign(row, account, found.InquiryId);
            (row.Part, row.Extras, row.PaymentCard) = (rows.Count + 1, Copy(extras), draft.Card);
            rows.Add(row);
        }

        db.Invoices.AddRange(rows);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
        return InvoiceRows.View(rows[0]);
    }

    /// <summary>Junta en una sola factura las ventas elegidas de un periodo, cada una en su renglón.</summary>
    public async Task<InvoiceView> PrepareGlobalAsync(GlobalDraft draft, CancellationToken ct = default)
    {
        var propertyId = await access.EditorAsync();
        var (from, to) = InvoicePeriods.Around(draft.Period, draft.From);
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);

        if (await FindAsync(db, draft.Command, ct) is { } repeated)
            return repeated.Type == InvoiceType.Global ? InvoiceRows.View(repeated) : throw Refused("ErrTaken");

        var billing = await BillingRows.ReadyBillingAsync(db, countries, propertyId, ct);
        if (billing.Rules!.Global is not { } global)
            throw Refused("ErrReason");
        var wanted = draft.Accounts.ToHashSet();
        var sales = (await InvoiceAccounts.ListAsync(db, billing, Since, null, ct))
            .Where(a => wanted.Contains(a.Ref) && a.ClosedOn >= from && a.ClosedOn <= to).OrderBy(a => a.ClosedOn).ThenBy(a => a.Label, StringComparer.Ordinal).ToList();

        if (sales.Count == 0)
            throw Refused("ErrGlobalEmpty");
        sales.ForEach(a => CheckCurrency(billing, a));
        if (sales.Count != wanted.Count || sales.Sum(a => a.Total) != draft.Total)
            throw Refused("ErrGlobalChanged");

        var settlement = InvoicePayments.Settled(sales.SelectMany(a => a.Receipts), draft.Card);
        var documents = sales.Select(a => (Account: a, Document: InvoiceRows.Plan(billing, global.Customer, a.Charges, settlement))).ToList();
        var whole = documents[0].Document with { Lines = [.. documents.SelectMany(d => d.Document.Lines)] };
        var row = InvoiceRows.New(draft.Command, propertyId, InvoiceType.Global, billing, whole, global.Customer.Kind, sales[0].Currency,
            InvoicingTexts.Get("UiGlobalInvoice"), InvoiceRows.PeriodLabel(from, to), access.UserId);
        (row.Period, row.PeriodFrom, row.PeriodTo, row.PaymentCard) = (draft.Period, from, to, draft.Card);
        row.Lines = [.. documents.SelectMany(d => InvoiceRows.SaleLines(d.Account, d.Document)).Select((line, i) => { line.Position = i; return line; })];
        db.Invoices.Add(row);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
        return InvoiceRows.View(row);
    }

    /// <summary>Descarta una factura de prueba, con todos los documentos de su cuenta, que vuelve a «Por facturar».</summary>
    public async Task DiscardAsync(Guid id, CancellationToken ct = default)
    {
        var propertyId = await access.EditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        var invoice = await FindAsync(db, id, ct) ?? throw Refused("ErrMissing");
        var ids = (await InvoiceRows.TogetherAsync(db, invoice, ct)).Select(i => i.Id).ToList();
        await InvoiceCorrections.CheckCreditsAsync(db, ids, ct);
        await StampRows.CheckUntouchedAsync(db, ids, ct);
        await db.Invoices.Where(i => ids.Contains(i.Id) && i.Status == InvoiceStatus.Prepared)
            .ExecuteUpdateAsync(set => set
                .SetProperty(i => i.Status, InvoiceStatus.Discarded)
                .SetProperty(i => i.DiscardedByUserId, access.UserId)
                .SetProperty(i => i.DiscardedAtUtc, DateTime.UtcNow), ct);
        await CancelRows.ReleaseAsync(db, ids, ct);
        await turn.CommitAsync(ct);
    }

    internal static Task<E.Invoice?> FindAsync(AppDbContext db, Guid id, CancellationToken ct) =>
        db.Invoices.AsNoTracking().Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == id, ct);

    private static DateTime Since => InvoiceBoard.LoadedFrom(DateOnly.FromDateTime(DateTime.UtcNow)).ToDateTime(TimeOnly.MinValue);

    private static void CheckCurrency(BillingProfile billing, InvoiceAccount account)
    {
        if (account.Currency != billing.Rules!.Currency)
            throw Refused("ErrCurrency", account.Currency, billing.Rules.Currency);
    }
}
