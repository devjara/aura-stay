using System.Security.Cryptography;
using AuraStay.Invoicing.Contracts;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Security;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Settings.Services;

/// <summary>Los datos fiscales del negocio y su sello digital.</summary>
public sealed class BillingService(IDbContextFactory<AppDbContext> dbFactory, InvoicingAccess access, IInvoicingCountries countries, SealVault vault)
{
    /// <summary>Lo más que pesa un archivo del sello, en bytes.</summary>
    public const int MaxSealFile = 20 * 1024;

    public Task<bool> CanEditAsync() => access.AllowsAsync(ModuleAccess.Properties);

    /// <summary>Si quien está en sesión puede cargar o quitar el sello.</summary>
    public Task<bool> CanSealAsync() => access.CanSealAsync();

    public async Task<BillingProfile> GetAsync(CancellationToken ct = default)
    {
        var propertyId = access.Property();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var billing = await BillingRows.BillingAsync(db, countries, propertyId, ct);
        var taxes = await BillingRows.TaxesAsync(db, countries, propertyId, ct);
        return billing with
        {
            Seal = await SealAsync(db, propertyId, billing.Seal, ct),
            TaxProblem = taxes.ProblemsOn(TaxSettingsService.Today) is [var problem, ..] ? problem.Message : null,
            HasInvoices = await db.Invoices.IgnoreQueryFilters().AnyAsync(i => i.PropertyId == propertyId, ct)
        };
    }

    /// <summary>El borrador con otro país, para enseñar lo que se pide ahí antes de guardar.</summary>
    public BillingProfile In(BillingProfile draft, string country) => draft.In(country, countries);

    /// <summary>
    /// Guarda los datos y las reglas del negocio. Las tasas no: se cambian en Propiedad. De un país sin reglas solo guarda cuál es.
    /// </summary>
    public async Task SaveAsync(BillingProfile draft, CancellationToken ct = default)
    {
        var propertyId = await access.BillingEditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        var current = await BillingRows.BillingAsync(db, countries, propertyId, ct);
        var clean = draft.In(draft.Country, countries) with
        {
            TaxId = BillingRows.Compact(draft.TaxId),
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
        if (clean.Name.Length > BillingRows.MaxName)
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
    /// Comprueba el sello y lo guarda cifrado, en lugar del que hubiera. Los archivos se borran de la memoria al terminar.
    /// </summary>
    public async Task<BillingSeal> SaveSealAsync(byte[] certificate, byte[] privateKey, string password, CancellationToken ct = default)
    {
        try
        {
            var propertyId = await access.SealEditorAsync();
            await using var db = await dbFactory.CreateDbContextAsync(ct);
            await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
            var billing = await BillingRows.ReadyBillingAsync(db, countries, propertyId, ct);
            if (billing.Rules!.Seal is not { } rules)
                throw Refused("ErrCountry");
            if (certificate.Length is 0 or > MaxSealFile || privateKey.Length is 0 or > MaxSealFile)
                throw Refused("ErrSealSize");

            var check = rules.Check(certificate, privateKey, password, billing.TaxId, DateTime.UtcNow);
            if (check.Facts is not { } facts)
                throw Refused(check.Problem!);

            var now = DateTime.UtcNow;
            var row = await db.PropertyBilling.FirstAsync(b => b.PropertyId == propertyId, ct);
            (row.SealTaxId, row.SealSerial, row.SealExpiresAtUtc) = (facts.TaxId, facts.Serial, facts.ExpiresAtUtc);
            (row.SealCheckedAtUtc, row.SealCheckedByUserId) = (now, access.UserId);

            var kept = await db.PropertySeals.FirstOrDefaultAsync(s => s.PropertyId == propertyId, ct);
            if (kept is null)
                db.PropertySeals.Add(kept = new E.PropertySeal { PropertyId = propertyId });
            (kept.TaxId, kept.Content) = (facts.TaxId, vault.Lock(propertyId, new BusinessSeal(certificate, privateKey, password)));
            (kept.StoredAtUtc, kept.StoredByUserId) = (now, access.UserId);
            Audit(db, propertyId, now, $"Cargó el sello digital {facts.Serial}");
            await db.SaveChangesAsync(ct);
            await turn.CommitAsync(ct);
            return (await SealAsync(db, propertyId, (await BillingRows.BillingAsync(db, countries, propertyId, ct)).Seal, ct))!;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(certificate);
            CryptographicOperations.ZeroMemory(privateKey);
        }
    }

    /// <summary>Borra el sello. No se puede mientras falte firmar una cancelación ya pedida.</summary>
    public async Task RemoveSealAsync(CancellationToken ct = default)
    {
        var propertyId = await access.SealEditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        if (await db.InvoiceCancellations.AnyAsync(c => c.SignedFile == null && (c.State == CancelState.Held || c.State == CancelState.Sending), ct))
            throw Refused("ErrSealInUse");

        var row = await db.PropertyBilling.FirstOrDefaultAsync(b => b.PropertyId == propertyId, ct);
        if (row?.SealSerial is not { } serial)
            return;

        await db.PropertySeals.Where(s => s.PropertyId == propertyId).ExecuteDeleteAsync(ct);
        (row.SealTaxId, row.SealSerial, row.SealExpiresAtUtc, row.SealCheckedAtUtc, row.SealCheckedByUserId) = (null, null, null, null, null);
        Audit(db, propertyId, DateTime.UtcNow, $"Quitó el sello digital {serial}");
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
    }

    /// <summary>El sello con quién lo cargó, y si de verdad se puede abrir aquí.</summary>
    private async Task<BillingSeal?> SealAsync(AppDbContext db, Guid propertyId, BillingSeal? seal, CancellationToken ct)
    {
        if (seal is null)
            return null;

        var kept = await db.PropertySeals.AsNoTracking().Where(s => s.PropertyId == propertyId && s.TaxId == seal.TaxId)
            .Select(s => new { s.Content, By = db.Users.IgnoreQueryFilters().Where(u => u.Id == s.StoredByUserId).Select(u => u.FullName).FirstOrDefault() }).FirstOrDefaultAsync(ct);
        return seal with { StoredBy = kept?.By, IsStored = kept is not null && vault.Open(propertyId, kept.Content) is not null };
    }

    private void Audit(AppDbContext db, Guid propertyId, DateTime now, string action) => db.AuditEntries.Add(new E.AuditEntry
    {
        Id = Guid.CreateVersion7(),
        PropertyId = propertyId,
        ActorUserId = access.UserId,
        ActorName = access.UserName,
        ActorRole = "",
        Module = ModuleAccess.Seal,
        Action = action,
        AtUtc = now
    });

    private static string Upper(string? value) => (InputSanitizer.Text(value) ?? "").ToUpperInvariant();
}
