using System.Security.Cryptography;
using AuraStay.Invoicing;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Invoicing.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Services;

/// <summary>
/// Los datos fiscales del negocio y sus facturas. No habla con ningún proveedor: todo queda en AuraStay.
/// </summary>
public sealed class InvoiceService(IDbContextFactory<AppDbContext> dbFactory, InvoicingAccess access)
{
    /// <summary>Lo más que pesa un archivo del sello, en bytes.</summary>
    public const int MaxSealFile = 20 * 1024;

    public Task<bool> CanEditBillingAsync() => access.AllowsAsync(ModuleAccess.Properties);

    public async Task<BillingProfile> BillingAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await InvoiceRows.BillingAsync(db, access.Property(), ct);
    }

    /// <summary>
    /// Guarda los datos y las reglas del negocio. Las tasas no: se cambian en Propiedad. De un país sin reglas solo guarda cuál es.
    /// </summary>
    public async Task SaveBillingAsync(BillingProfile draft, CancellationToken ct = default)
    {
        var propertyId = await BillingEditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        var current = await InvoiceRows.BillingAsync(db, propertyId, ct);
        var clean = draft with
        {
            TaxId = Compact(draft.TaxId),
            Name = Upper(draft.Name),
            PostalCode = draft.PostalCode.Trim(),
            Rates = current.Rates
        };

        if (!HotelCountries.Has(clean.Country) || !Enum.IsDefined(clean.Events) || !Enum.IsDefined(clean.GlobalPeriod))
            throw Refused("ErrCountry");
        if (clean.Country != current.Country && await db.Invoices.AnyAsync(i => i.Status == InvoiceStatus.Prepared && i.Country != clean.Country, ct))
            throw Refused("ErrCountryInUse");
        if (clean.Problems.FirstOrDefault() is { } problem)
            throw new InvalidOperationException(problem.Message);
        if (clean.Name.Length > InvoiceRows.MaxName)
            throw Refused("ErrTooLong");

        var row = await db.PropertyBilling.FirstOrDefaultAsync(b => b.PropertyId == propertyId, ct);
        if (row is null)
            db.PropertyBilling.Add(row = new E.PropertyBilling { PropertyId = propertyId });

        row.Country = clean.Country;
        if (clean.Rules is not null)
        {
            (row.TaxId, row.LegalName, row.Regime, row.PostalCode) = (clean.TaxId, clean.Name, clean.Regime, clean.PostalCode);
            (row.Events, row.GlobalPeriod) = (clean.Events, clean.GlobalPeriod);
        }
        (row.UpdatedByUserId, row.UpdatedAtUtc) = (access.UserId, DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
    }

    /// <summary>
    /// Comprueba el sello y guarda solo de quién es, su número y cuándo vence. Los archivos se borran de la memoria al terminar.
    /// </summary>
    public async Task<BillingSeal> CheckSealAsync(byte[] certificate, byte[] privateKey, string password, CancellationToken ct = default)
    {
        try
        {
            var propertyId = await BillingEditorAsync();
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            var billing = await InvoiceRows.ReadyBillingAsync(db, propertyId, ct);
            if (!billing.Rules!.HasSeal)
                throw Refused("ErrCountry");
            if (certificate.Length is 0 or > MaxSealFile || privateKey.Length is 0 or > MaxSealFile)
                throw Refused("ErrSealSize");

            var check = billing.Rules!.CheckSeal(certificate, privateKey, password, billing.TaxId, DateTime.UtcNow);
            if (check.Facts is not { } facts)
                throw Refused(check.Problem!);

            var row = await db.PropertyBilling.FirstAsync(b => b.PropertyId == propertyId, ct);
            (row.SealTaxId, row.SealSerial, row.SealExpiresAtUtc) = (facts.TaxId, facts.Serial, facts.ExpiresAtUtc);
            (row.SealCheckedAtUtc, row.SealCheckedByUserId) = (DateTime.UtcNow, access.UserId);
            await db.SaveChangesAsync(ct);
            return (await InvoiceRows.BillingAsync(db, propertyId, ct)).Seal!;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(certificate);
            CryptographicOperations.ZeroMemory(privateKey);
        }
    }

    /// <summary>Las cuentas por facturar y las facturas de los últimos días.</summary>
    public async Task<InvoiceBoard> BoardAsync(CancellationToken ct = default)
    {
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var billing = await InvoiceRows.BillingAsync(db, access.Property(), ct);
        var accounts = await InvoiceAccounts.ListAsync(db, billing, Since, null, ct);
        var rows = await db.Invoices.AsNoTracking().Include(i => i.Lines)
            .Where(i => i.CreatedAtUtc >= Since).OrderByDescending(i => i.CreatedAtUtc).ToListAsync(ct);

        return new InvoiceBoard(billing, accounts, [.. rows.Select(InvoiceRows.View)], await access.AllowsAsync(ModuleAccess.Payments));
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

        var billing = await InvoiceRows.ReadyBillingAsync(db, propertyId, ct);
        var found = (await InvoiceAccounts.ListAsync(db, billing, Since, account, ct)).SingleOrDefault() ?? throw Refused("ErrAccount");
        CheckCurrency(billing, found);
        if (found.Total != draft.Total)
            throw Refused("ErrChanged");

        var customer = InvoiceRows.Clean(draft.Customer);
        List<E.Invoice> rows = [];
        foreach (var document in InvoiceRows.PlanAll(billing, customer, found.Charges))
        {
            var row = InvoiceRows.New(rows.Count == 0 ? draft.Command : Guid.CreateVersion7(), propertyId, InvoiceType.Invoice, billing, document,
                customer.Kind, found.Currency, found.Name, found.Label, access.UserId);
            InvoiceRows.Assign(row, account, found.InquiryId);
            row.Part = rows.Count + 1;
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

        var billing = await InvoiceRows.ReadyBillingAsync(db, propertyId, ct);
        if (!billing.Rules!.HasGlobalInvoice)
            throw Refused("ErrReason");
        var wanted = draft.Accounts.ToHashSet();
        var sales = (await InvoiceAccounts.ListAsync(db, billing, Since, null, ct))
            .Where(a => wanted.Contains(a.Ref) && a.ClosedOn >= from && a.ClosedOn <= to).OrderBy(a => a.ClosedOn).ThenBy(a => a.Label, StringComparer.Ordinal).ToList();

        if (sales.Count == 0)
            throw Refused("ErrGlobalEmpty");
        sales.ForEach(a => CheckCurrency(billing, a));
        if (sales.Count != wanted.Count || sales.Sum(a => a.Total) != draft.Total)
            throw Refused("ErrGlobalChanged");

        var customer = new InvoiceCustomer { Residence = billing.Country };
        var documents = sales.Select(a => (Account: a, Document: InvoiceRows.Plan(billing, customer, a.Charges))).ToList();
        var whole = documents[0].Document with { Lines = [.. documents.SelectMany(d => d.Document.Lines)] };
        var row = InvoiceRows.New(draft.Command, propertyId, InvoiceType.Global, billing, whole, PartyKind.Person, sales[0].Currency,
            InvoicingTexts.Get("UiGlobalInvoice"), InvoiceRows.PeriodLabel(from, to), access.UserId);
        (row.Period, row.PeriodFrom, row.PeriodTo) = (draft.Period, from, to);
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
        await db.Invoices.Where(i => ids.Contains(i.Id) && i.Status == InvoiceStatus.Prepared)
            .ExecuteUpdateAsync(set => set
                .SetProperty(i => i.Status, InvoiceStatus.Discarded)
                .SetProperty(i => i.DiscardedByUserId, access.UserId)
                .SetProperty(i => i.DiscardedAtUtc, DateTime.UtcNow), ct);
        await turn.CommitAsync(ct);
    }

    internal static Task<E.Invoice?> FindAsync(AppDbContext db, Guid id, CancellationToken ct) =>
        db.Invoices.AsNoTracking().Include(i => i.Lines).FirstOrDefaultAsync(i => i.Id == id, ct);

    private static DateTime Since => DateTime.UtcNow.AddDays(-InvoiceBoard.Days);

    private static void CheckCurrency(BillingProfile billing, InvoiceAccount account)
    {
        if (account.Currency != billing.Rules!.Currency)
            throw Refused("ErrCurrency", account.Currency, billing.Rules.Currency);
    }

    private async Task<Guid> BillingEditorAsync()
    {
        var propertyId = access.Property();
        return await CanEditBillingAsync() ? propertyId : throw Refused("ErrBillingDenied");
    }

    private static string Compact(string? value) => new([.. (value ?? "").ToUpperInvariant().Where(c => char.IsLetterOrDigit(c) || c == '&')]);

    private static string Upper(string? value) => (InputSanitizer.Text(value) ?? "").ToUpperInvariant();
}
