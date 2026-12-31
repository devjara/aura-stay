using AuraStay.Invoicing;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Settings.Services;

/// <summary>Las empresas que piden datos suyos en la factura y qué datos son.</summary>
public sealed class InvoiceAddendas(IDbContextFactory<AppDbContext> dbFactory, InvoicingAccess access, IInvoicingCountries countries)
{
    public const int MaxFields = 10;
    public const int MaxLabel = 60;
    public const int MaxValue = 100;

    public async Task<IReadOnlyList<Addenda>> ListAsync(CancellationToken ct = default)
    {
        access.Property();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await ListAsync(db, ct);
    }

    /// <summary>Guarda la empresa y sus datos. Las facturas ya preparadas no cambian.</summary>
    public async Task SaveAsync(Addenda draft, CancellationToken ct = default)
    {
        var propertyId = await access.BillingEditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        var rules = (await BillingRows.BillingAsync(db, countries, propertyId, ct)).Rules;
        if (rules is not { Invoices.HasAddenda: true })
            throw Refused("ErrCountry");

        var clean = Clean(draft);
        if (Problem(clean, rules.TaxIds) is { } problem)
            throw new InvalidOperationException(problem);
        if (await db.InvoiceAddendas.AnyAsync(a => a.TaxId == clean.TaxId && a.Id != clean.Id, ct))
            throw Refused("ErrAddendaTaken");

        var row = await db.InvoiceAddendas.FirstOrDefaultAsync(a => a.Id == clean.Id, ct);
        if (row is null)
            db.InvoiceAddendas.Add(row = new E.InvoiceAddenda { Id = clean.Id, PropertyId = propertyId });

        (row.TaxId, row.Name, row.Fields) = (clean.TaxId, clean.Name, [.. clean.Fields.Select(f => new E.InvoiceExtra { Label = f.Label, Value = f.Value })]);
        (row.UpdatedByUserId, row.UpdatedAtUtc) = (access.UserId, DateTime.UtcNow);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
    }

    /// <summary>Deja de pedirle datos a esa empresa. Las facturas ya preparadas los conservan.</summary>
    public async Task RemoveAsync(Guid id, CancellationToken ct = default)
    {
        await access.BillingEditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await db.InvoiceAddendas.Where(a => a.Id == id).ExecuteDeleteAsync(ct);
    }

    public static Addenda Clean(Addenda draft) => draft with
    {
        TaxId = BillingRows.Compact(draft.TaxId),
        Name = InputSanitizer.Text(draft.Name) ?? "",
        Fields = [.. draft.Fields.Select(f => new InvoiceExtra(InputSanitizer.Text(f.Label) ?? "", f.Value is null ? null : InputSanitizer.Text(f.Value) ?? ""))]
    };

    /// <summary>Lo primero que le falta a la empresa para guardarse, o nada.</summary>
    public static string? Problem(Addenda draft, ITaxIdRules taxIds)
    {
        if (taxIds.Check(draft.TaxId) == TaxIdCheck.Invalid || taxIds.IsGeneric(draft.TaxId))
            return InvoicingTexts.Get("ErrAddendaTaxId", taxIds.Name);
        if (string.IsNullOrWhiteSpace(draft.Name))
            return InvoicingTexts.Get("ErrAddendaName");
        if (draft.Fields.Count is 0 or > MaxFields)
            return InvoicingTexts.Get("ErrAddendaFields", MaxFields);
        if (draft.Fields.Any(f => string.IsNullOrWhiteSpace(f.Label) || f.Value is { } value && string.IsNullOrWhiteSpace(value)))
            return InvoicingTexts.Get("ErrAddendaBlank");
        if (draft.Fields.DistinctBy(f => f.Label.Trim(), StringComparer.CurrentCultureIgnoreCase).Count() != draft.Fields.Count)
            return InvoicingTexts.Get("ErrAddendaRepeated");
        return draft.Name.Length > BillingRows.MaxName || draft.Fields.Any(f => f.Label.Length > MaxLabel || f.Value?.Length > MaxValue)
            ? InvoicingTexts.Get("ErrTooLong") : null;
    }

    /// <summary>Lo que pide el cliente de una factura. Quien vive en otro país no tiene.</summary>
    public static Addenda? For(IReadOnlyList<Addenda> addendas, BillingProfile billing, InvoiceCustomer customer) =>
        billing.Rules is { Invoices.HasAddenda: true } && customer.Residence == billing.Country && BillingRows.Compact(customer.TaxId) is { Length: > 0 } taxId
            ? addendas.FirstOrDefault(a => a.TaxId == taxId) : null;

    /// <summary>Los datos ya llenos: los fijos de la empresa y los que se escribieron. Vacío si falta alguno.</summary>
    public static IReadOnlyList<InvoiceExtra> Fill(Addenda addenda, IReadOnlyList<InvoiceExtra> typed) =>
        [.. addenda.Fields.Select(f => f.Value is not null ? f : f with { Value = InputSanitizer.Text(typed.FirstOrDefault(t => t.Label == f.Label)?.Value) ?? "" })];

    internal static async Task<IReadOnlyList<Addenda>> ListAsync(AppDbContext db, CancellationToken ct) =>
        [.. (await db.InvoiceAddendas.AsNoTracking().OrderBy(a => a.Name).ToListAsync(ct)).Select(a => new Addenda(a.Id, a.TaxId, a.Name, BillingRows.Read(a.Fields)))];

    /// <summary>Los datos con los que se guarda la factura, o el error con el primero que falta.</summary>
    internal static async Task<List<E.InvoiceExtra>> RequireAsync(AppDbContext db, BillingProfile billing, InvoiceCustomer customer, CancellationToken ct)
    {
        if (For(await ListAsync(db, ct), billing, customer) is not { } addenda)
            return [];

        var filled = Fill(addenda, customer.Extras);
        if (filled.FirstOrDefault(f => f.Value is not { Length: > 0 }) is { } missing)
            throw Refused("ErrExtraMissing", addenda.Name, missing.Label);
        return filled.Any(f => f.Value!.Length > MaxValue)
            ? throw Refused("ErrTooLong") : [.. filled.Select(f => new E.InvoiceExtra { Label = f.Label, Value = f.Value })];
    }
}
