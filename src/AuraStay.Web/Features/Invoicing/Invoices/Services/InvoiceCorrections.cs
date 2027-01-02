using AuraStay.Invoicing;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using AuraStay.Web.Features.Invoicing.Stamping.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Settings.Services.BillingRows;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Invoices.Services;

/// <summary>
/// Cancela, sustituye y resta de una factura. Si ya está timbrada, deja pedida la cancelación y no la da por hecha.
/// </summary>
public sealed class InvoiceCorrections(IDbContextFactory<AppDbContext> dbFactory, InvoicingAccess access, IInvoicingCountries countries, TimeProvider clock)
{
    /// <summary>Los reembolsos hechos después de facturar que todavía no tienen nota de crédito.</summary>
    public async Task<IReadOnlyList<InvoiceRefund>> RefundsAsync(Guid id, CancellationToken ct = default)
    {
        access.Property();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var invoice = await InvoiceService.FindAsync(db, id, ct) ?? throw Refused("ErrMissing");
        return [.. (await PendingRefundsAsync(db, invoice, ct)).Select(r => new InvoiceRefund(r.Payment.Id, r.Payment.Amount, BillingRows.Local(r.Payment.PaidAtUtc), r.Label))];
    }

    /// <summary>Los cobros de la cuenta de una factura o, en la global, de una de sus ventas.</summary>
    public async Task<IReadOnlyList<InvoiceReceipt>> ReceiptsAsync(Guid id, InvoiceRef account, CancellationToken ct = default)
    {
        access.Property();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var invoice = await InvoiceService.FindAsync(db, id, ct) ?? throw Refused("ErrMissing");
        return await PaidAsync(db, invoice, [account], ct);
    }

    /// <summary>Cancela sin sustituir todos los documentos de la cuenta, o solo una nota de crédito timbrada. Si la venta no se hizo, la cuenta deja de ofrecerse.</summary>
    public async Task CancelAsync(Guid id, CancelReason reason, CancellationToken ct = default)
    {
        if (reason is not (CancelReason.Duplicate or CancelReason.NotDone))
            throw Refused("ErrReason");

        var propertyId = await access.EditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        var invoice = await InvoiceService.FindAsync(db, id, ct) ?? throw Refused("ErrMissing");
        if (invoice.Status == InvoiceStatus.Cancelled && invoice.CancelReason == reason || await CancelRows.LastAsync(db, id, ct) is { State: CancelState.Sending or CancelState.Asking } asked && asked.Reason == reason)
            return;

        var documents = await InvoiceRows.TogetherAsync(db, invoice, ct);
        foreach (var document in documents)
            await CancelRowAsync(db, document, reason, ct);
        await db.SaveChangesAsync(ct);
        await CancelRows.ReleaseAsync(db, [.. documents.Select(d => d.Id)], ct);
        await turn.CommitAsync(ct);
    }

    /// <summary>Emite otra con los datos corregidos y los mismos importes, y cancela la anterior. Si ya estaba timbrada y cambia el cliente, la nueva espera a que se cancele.</summary>
    public async Task<InvoiceView> ReplaceAsync(Guid command, Guid id, InvoiceCustomer customer, CardKind? card = null, CancellationToken ct = default)
    {
        var propertyId = await access.EditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        if (await RepeatedAsync(db, command, id, ct) is { } repeated)
            return repeated;

        var invoice = await InvoiceService.FindAsync(db, id, ct) ?? throw Refused("ErrMissing");
        if (invoice.Type != InvoiceType.Invoice)
            throw Refused("ErrReason");

        var billing = await BillingRows.ReadyBillingAsync(db, countries, propertyId, ct);
        var clean = InvoiceRows.Clean(customer);
        var receipts = await PaidAsync(db, invoice, [InvoiceRows.RefOf(invoice)], ct);
        var document = InvoiceRows.Plan(billing, clean, InvoiceRows.Settled(invoice.Lines), InvoicePayments.Settled(receipts, card));

        var row = InvoiceRows.New(command, propertyId, InvoiceType.Invoice, billing, document, clean.Kind, invoice.Currency.Trim(),
            invoice.AccountName, invoice.AccountLabel, access.UserId);
        InvoiceRows.Assign(row, InvoiceRows.RefOf(invoice), invoice.InquiryId);
        (row.OriginalInvoiceId, row.Part, row.PaymentCard) = (invoice.Id, invoice.Part, card);
        row.Extras = await InvoiceAddendas.RequireAsync(db, billing, clean, ct);
        var isReplaced = !await IsStampedAsync(db, id, ct) || CancelRows.IsSameCustomer(invoice, row);
        await CancelRowAsync(db, invoice, isReplaced ? CancelReason.Replaced : CancelReason.Duplicate, ct, row.Id);
        db.Invoices.Add(row);
        await db.SaveChangesAsync(ct);
        await CancelRows.HandOverAsync(db, id, row, Now, ct);
        await turn.CommitAsync(ct);
        return InvoiceRows.View(row, isReplaced);
    }

    /// <summary>La nota de crédito de un reembolso ya hecho en Pagos.</summary>
    public async Task<InvoiceView> CreditAsync(Guid command, Guid id, Guid refundId, CancellationToken ct = default)
    {
        var propertyId = await access.EditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        if (await RepeatedAsync(db, command, id, ct) is { } repeated)
            return repeated;

        var invoice = await InvoiceService.FindAsync(db, id, ct) ?? throw Refused("ErrMissing");
        if (invoice.Status != InvoiceStatus.Prepared || invoice.Type == InvoiceType.CreditNote)
            throw Refused("ErrNotLive");

        await CancelRows.CheckIdleAsync(db, id, ct);
        var billing = await BillingRows.ReadyBillingAsync(db, countries, propertyId, ct);
        var refund = (await PendingRefundsAsync(db, invoice, ct)).FirstOrDefault(r => r.Payment.Id == refundId) ?? throw Refused("ErrRefund");
        var credited = await db.Invoices.Where(i => i.OriginalInvoiceId == id && i.Type == InvoiceType.CreditNote && i.Status == InvoiceStatus.Prepared).SumAsync(i => i.TotalAmount, ct);
        var original = InvoiceRows.DocumentOf(invoice, refund.Lines);
        if (refund.Payment.Amount > original.Total || refund.Payment.Amount > invoice.TotalAmount - credited)
            throw Refused("ErrRefundTooBig");

        var document = billing.Rules!.Invoices!.CreditNote(original, refund.Payment.Amount, InvoicingTexts.Get("UiChargeRefund"));
        var row = InvoiceRows.New(command, propertyId, InvoiceType.CreditNote, billing, document, invoice.CustomerKind, invoice.Currency.Trim(),
            invoice.AccountName, refund.Label, access.UserId);
        (row.OriginalInvoiceId, row.PaymentId, row.Extras, row.PaymentCard) = (invoice.Id, refund.Payment.Id, BillingRows.Copy(invoice.Extras), invoice.PaymentCard);
        db.Invoices.Add(row);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
        return InvoiceRows.View(row);
    }

    /// <summary>Saca una venta de la global: cancela la global, factura la venta al cliente y rehace la global sin ella.</summary>
    public async Task<InvoiceView> SplitAsync(Guid command, Guid id, InvoiceRef sale, InvoiceCustomer customer, CardKind? card = null, CancellationToken ct = default)
    {
        var propertyId = await access.EditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        if (await RepeatedAsync(db, command, id, ct) is { } repeated)
            return repeated;

        var global = await InvoiceService.FindAsync(db, id, ct) ?? throw Refused("ErrMissing");
        var lines = global.Lines.Where(l => InvoiceRows.RefOf(l) == sale).ToList();
        if (global.Type != InvoiceType.Global || lines.Count == 0)
            throw Refused("ErrReason");

        var billing = await BillingRows.ReadyBillingAsync(db, countries, propertyId, ct);
        var clean = InvoiceRows.Clean(customer);
        var receipts = await PaidAsync(db, global, [sale], ct);
        var document = InvoiceRows.Plan(billing, clean, InvoiceRows.Settled(lines), InvoicePayments.Settled(receipts, card));
        await CancelRowAsync(db, global, CancelReason.SplitFromGlobal, ct, command);

        var own = InvoiceRows.New(command, propertyId, InvoiceType.Invoice, billing, document, clean.Kind, global.Currency.Trim(),
            lines[0].AccountName ?? "", lines[0].AccountLabel ?? "", access.UserId);
        InvoiceRows.Assign(own, sale, lines[0].InquiryId);
        (own.OriginalInvoiceId, own.PaymentCard, own.Extras) = (global.Id, card, await InvoiceAddendas.RequireAsync(db, billing, clean, ct));
        db.Invoices.Add(own);

        var rest = global.Lines.Where(l => InvoiceRows.RefOf(l) != sale).OrderBy(l => l.Position).ToList();
        if (rest.Count > 0)
        {
            var again = InvoiceRows.New(Guid.CreateVersion7(), propertyId, InvoiceType.Global, billing, await RestAsync(db, billing, global, rest, ct),
                global.CustomerKind, global.Currency.Trim(), global.AccountName, global.AccountLabel, access.UserId);
            (again.Period, again.PeriodFrom, again.PeriodTo, again.OriginalInvoiceId, again.PaymentCard) = (global.Period, global.PeriodFrom, global.PeriodTo, global.Id, global.PaymentCard);
            again.Lines = [.. rest.Select(InvoiceRows.Copy)];
            db.Invoices.Add(again);
        }

        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
        return InvoiceRows.View(own);
    }

    /// <summary>Con una nota de crédito viva, una factura no se puede cancelar.</summary>
    internal static async Task CheckCreditsAsync(AppDbContext db, IReadOnlyList<Guid> ids, CancellationToken ct)
    {
        if (await db.Invoices.AnyAsync(i => i.OriginalInvoiceId != null && ids.Contains(i.OriginalInvoiceId.Value) && i.Type == InvoiceType.CreditNote && i.Status == InvoiceStatus.Prepared, ct))
            throw Refused("ErrHasCredit");
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private static Task<bool> IsStampedAsync(AppDbContext db, Guid id, CancellationToken ct) => db.InvoiceStamps.AnyAsync(s => s.InvoiceId == id && s.State == StampState.Stamped, ct);

    /// <summary>Cancela la que nunca llegó al SAT. De una timbrada solo deja la solicitud, que se guarda con lo demás.</summary>
    private async Task CancelRowAsync(AppDbContext db, E.Invoice invoice, CancelReason reason, CancellationToken ct, Guid? replacement = null)
    {
        var isStamped = await IsStampedAsync(db, invoice.Id, ct);
        if (invoice.Status != InvoiceStatus.Prepared || (invoice.Type == InvoiceType.CreditNote && !isStamped))
            throw Refused("ErrNotLive");

        await CheckCreditsAsync(db, [invoice.Id], ct);
        if (isStamped)
        {
            await CancelRows.CheckIdleAsync(db, invoice.Id, ct);
            CancelRows.Ask(db, invoice, reason, replacement, access.UserId, Now);
            if (replacement is not null)
                await db.Invoices.Where(i => i.Id == invoice.Id).ExecuteUpdateAsync(set => set.SetProperty(i => i.IsSuperseded, true), ct);
            return;
        }

        await StampRows.CheckUntouchedAsync(db, [invoice.Id], ct);
        await db.Invoices.Where(i => i.Id == invoice.Id).ExecuteUpdateAsync(set => set
            .SetProperty(i => i.Status, InvoiceStatus.Cancelled)
            .SetProperty(i => i.CancelReason, reason)
            .SetProperty(i => i.CancelledByUserId, access.UserId)
            .SetProperty(i => i.CancelledAtUtc, DateTime.UtcNow), ct);
    }

    private static async Task<InvoiceView?> RepeatedAsync(AppDbContext db, Guid command, Guid originalId, CancellationToken ct) =>
        await InvoiceService.FindAsync(db, command, ct) is { } row
            ? row.OriginalInvoiceId == originalId
                ? InvoiceRows.View(row, await db.Invoices.AnyAsync(i => i.Id == originalId && i.CancelReason == CancelReason.Replaced, ct)
                    || await db.InvoiceCancellations.AnyAsync(c => c.InvoiceId == originalId && c.Reason == CancelReason.Replaced, ct))
                : throw Refused("ErrTaken")
            : null;

    /// <summary>Los cobros como estaban al facturar: lo devuelto después lleva su nota de crédito.</summary>
    private static async Task<IReadOnlyList<InvoiceReceipt>> PaidAsync(AppDbContext db, E.Invoice invoice, IReadOnlyCollection<InvoiceRef> accounts, CancellationToken ct) =>
        [.. (await InvoicePayments.ListAsync(db, accounts, await FirstInvoicedAsync(db, invoice, ct), ct)).SelectMany(g => g)];

    /// <summary>
    /// La global sin la venta que salió. Si con lo que queda no se sabe la forma de pago, conserva la que tenía.
    /// </summary>
    private static async Task<InvoiceDocument> RestAsync(AppDbContext db, BillingProfile billing, E.Invoice global, IReadOnlyList<E.InvoiceLineRow> rest, CancellationToken ct)
    {
        var receipts = await PaidAsync(db, global, [.. rest.Select(InvoiceRows.RefOf).Distinct()], ct);
        var document = InvoiceRows.DocumentOf(global, rest);
        var plan = billing.Rules!.Invoices!.Plan(new InvoiceRequest(billing.Issuer, billing.Rules.Global!.Customer, InvoiceRows.Settled(rest))
        {
            Settlement = InvoicePayments.Settled(receipts, global.PaymentCard)
        });
        return plan.Documents is [var again, ..] ? document with { Payment = again.Payment } : document;
    }

    /// <summary>Cuándo salió la primera factura de la cadena.</summary>
    private static async Task<DateTime> FirstInvoicedAsync(AppDbContext db, E.Invoice invoice, CancellationToken ct)
    {
        var (since, previous) = (invoice.CreatedAtUtc, invoice.OriginalInvoiceId);
        while (previous is { } id && await db.Invoices.AsNoTracking().Where(i => i.Id == id).Select(i => new { i.CreatedAtUtc, i.OriginalInvoiceId }).FirstOrDefaultAsync(ct) is { } older)
            (since, previous) = (older.CreatedAtUtc, older.OriginalInvoiceId);
        return since;
    }

    private sealed record Pending(E.Payment Payment, string Label, IReadOnlyList<E.InvoiceLineRow> Lines);

    /// <summary>Cuenta desde la primera factura de la cadena: sustituirla no hace perder un reembolso.</summary>
    private static async Task<IReadOnlyList<Pending>> PendingRefundsAsync(AppDbContext db, E.Invoice invoice, CancellationToken ct)
    {
        var since = await FirstInvoicedAsync(db, invoice, ct);
        var sales = invoice.Type == InvoiceType.Global
            ? invoice.Lines.GroupBy(InvoiceRows.RefOf).ToDictionary(g => g.Key, g => (Label: g.First().AccountLabel ?? "", Lines: (IReadOnlyList<E.InvoiceLineRow>)[.. g]))
            : new() { [InvoiceRows.RefOf(invoice)] = (invoice.AccountLabel, [.. invoice.Lines]) };
        List<Guid> Ids(InvoiceSource source) => [.. sales.Keys.Where(k => k.Source == source).Select(k => k.Id)];
        var (stays, tables, events, payments) = (Ids(InvoiceSource.Stay), Ids(InvoiceSource.Table), Ids(InvoiceSource.Event), Ids(InvoiceSource.EventPayment));

        var refunds = await db.Payments.AsNoTracking()
            .Where(p => p.PaymentType == PaymentType.Refund && p.Status == PaymentStatus.Succeeded && p.PaidAtUtc >= since
                && ((p.BookingId != null && stays.Contains(p.BookingId.Value)) || (p.TableCheckId != null && tables.Contains(p.TableCheckId.Value))
                    || (p.InquiryId != null && events.Contains(p.InquiryId.Value)) || (p.RefundsPaymentId != null && payments.Contains(p.RefundsPaymentId.Value)))
                && !db.Payments.Any(o => o.Id == p.RefundsPaymentId && o.PaymentType == PaymentType.Tip)
                && !db.Invoices.Any(i => i.PaymentId == p.Id && i.Type == InvoiceType.CreditNote && i.Status == InvoiceStatus.Prepared))
            .OrderBy(p => p.PaidAtUtc).ToListAsync(ct);

        return [.. refunds.Select(p =>
        {
            var key = p.BookingId is { } b ? new InvoiceRef(InvoiceSource.Stay, b)
                : p.TableCheckId is { } t ? new InvoiceRef(InvoiceSource.Table, t)
                : p.RefundsPaymentId is { } r && sales.ContainsKey(new InvoiceRef(InvoiceSource.EventPayment, r)) ? new InvoiceRef(InvoiceSource.EventPayment, r)
                : new InvoiceRef(InvoiceSource.Event, p.InquiryId ?? Guid.Empty);
            return new Pending(p, sales[key].Label, sales[key].Lines);
        })];
    }
}
