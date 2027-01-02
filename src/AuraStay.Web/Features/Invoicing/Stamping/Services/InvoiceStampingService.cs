using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Invoices.Services;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>Firma y manda a timbrar las facturas preparadas, a petición de quien está en sesión.</summary>
public sealed class InvoiceStampingService(IDbContextFactory<AppDbContext> dbFactory, InvoicingAccess access, IInvoicingCountries countries, ISealSource seals, IStampingProvider provider, StampSender sender, TimeProvider clock)
{
    /// <summary>Lo que se atrasa la fecha del archivo: un reloj adelantado haría que se rechace por venir del futuro.</summary>
    internal static readonly TimeSpan ClockMargin = TimeSpan.FromMinutes(1);

    public bool IsTest => provider.IsTest;

    /// <summary>Si hay proveedor, reglas y sello para timbrar las facturas de ese negocio.</summary>
    public async Task<bool> CanStampAsync(string country, string taxId, CancellationToken ct = default) =>
        provider.IsEnabled && countries.Find(country) is { Stamp: not null, Seal: not null, File: not null } && await seals.FindAsync(access.Property(), taxId, ct) is not null;

    /// <summary>Los timbres que quedan, o nada si no se sabe.</summary>
    public async Task<StampBalance?> BalanceAsync(CancellationToken ct = default)
    {
        access.Property();
        return provider.IsEnabled ? await provider.BalanceAsync(ct) : null;
    }

    /// <summary>En qué van esas facturas, para refrescar la pantalla sin recargarla.</summary>
    public async Task<IReadOnlyDictionary<Guid, StampView>> StatesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        access.Property();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await StampRows.ViewsAsync(db, countries, s => ids.Contains(s.InvoiceId), ct);
    }

    /// <summary>Firma la factura y la deja lista para mandarse. Si ya se mandó, no cambia nada.</summary>
    public async Task BeginAsync(Guid id, CancellationToken ct = default)
    {
        var propertyId = await access.EditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        var invoice = await InvoiceService.FindAsync(db, id, ct) ?? throw Refused("ErrMissing");
        if (invoice.Status != InvoiceStatus.Prepared)
            throw Refused("ErrNotLive");

        var stamp = await db.InvoiceStamps.SingleOrDefaultAsync(s => s.InvoiceId == id, ct);
        if (stamp is { State: not StampState.Rejected })
            return;

        if (await CancelRows.WaitsAsync(db, invoice, ct))
            throw Refused("ErrWaitsCancel");
        if (invoice is { Type: InvoiceType.CreditNote, OriginalInvoiceId: { } credited })
            await CancelRows.CheckIdleAsync(db, credited, ct);

        var rules = countries.Find(invoice.Country);
        var seal = provider.IsEnabled && rules is { Stamp: not null, Seal: not null, File: not null } ? await seals.FindAsync(propertyId, invoice.IssuerTaxId, ct) : null;
        if (seal is null)
            throw Refused("ErrCannotStamp");

        if (stamp?.Reason is { } reason && rules!.Stamp!.IssueOf(reason, stamp.Detail)?.Place == StampPlace.Business)
            await RefreshBusinessAsync(db, invoice, rules.Stamp, propertyId, ct);

        var now = clock.GetUtcNow().UtcDateTime;
        var issued = BillingRows.Local(now - ClockMargin);
        issued = issued.AddTicks(-(issued.Ticks % TimeSpan.TicksPerSecond));
        var file = rules!.File!.ToSign(InvoiceFiles.RequestOf(InvoiceRows.View(invoice)) with { IssuedAt = issued, Related = await RelatedAsync(db, invoice, ct) });
        var signed = rules.Seal!.Sign(file, seal.Certificate, seal.PrivateKey, seal.Password, now);
        if (signed.Problem is { } problem)
            throw Refused(problem);

        if (stamp is null)
            db.InvoiceStamps.Add(stamp = new E.InvoiceStamp { InvoiceId = id, PropertyId = propertyId });
        (stamp.State, stamp.SendKey, stamp.SignedFile, stamp.IssuedAt, stamp.IsTest, stamp.Attempts) = (StampState.Sending, Guid.NewGuid(), signed.Text!, issued, provider.IsTest, 0);
        (stamp.RequestedAtUtc, stamp.RequestedByUserId, stamp.NextAttemptAtUtc, stamp.Reason, stamp.Detail) = (now, access.UserId, now, null, null);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
    }

    /// <summary>Si la rechazaron por los datos del negocio, toma los de hoy: al prepararla se guardó una copia de los de entonces.</summary>
    private async Task RefreshBusinessAsync(AppDbContext db, E.Invoice invoice, IStampRules rules, Guid propertyId, CancellationToken ct)
    {
        var billing = await BillingRows.ReadyBillingAsync(db, countries, propertyId, ct);
        if (billing.TaxId != invoice.IssuerTaxId)
            return;
        if (rules.SharesPlace(invoice.CustomerTaxId))
            invoice.CustomerPostalCode = billing.PostalCode;
        (invoice.IssuerName, invoice.IssuerRegime, invoice.IssuerPostalCode) = (billing.Name, billing.Regime, billing.PostalCode);
    }

    /// <summary>Manda una factura ya firmada sin esperar su turno.</summary>
    public async Task SendAsync(Guid id, CancellationToken ct = default)
    {
        await access.EditorAsync();
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            if (!await db.InvoiceStamps.AnyAsync(s => s.InvoiceId == id, ct))
                throw Refused("ErrMissing");
        }
        await sender.SendAsync(id, now: true, ct);
    }

    /// <summary>El archivo timbrado, o nada si todavía no lo está.</summary>
    public async Task<string?> FileAsync(Guid id, CancellationToken ct = default)
    {
        access.Property();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.InvoiceStamps.Where(s => s.InvoiceId == id).Select(s => s.StampedFile).FirstOrDefaultAsync(ct);
    }

    /// <summary>La otra factura que nombra esta. Solo cuenta si llegó a timbrarse.</summary>
    private static async Task<InvoiceRelation?> RelatedAsync(AppDbContext db, E.Invoice invoice, CancellationToken ct)
    {
        var isCredit = invoice.Type == InvoiceType.CreditNote;
        var named = isCredit ? invoice.OriginalInvoiceId
            : await db.InvoiceCancellations.Where(c => c.ReplacementInvoiceId == invoice.Id && c.Reason == CancelReason.Replaced).Select(c => (Guid?)c.InvoiceId).FirstOrDefaultAsync(ct);
        var fiscalId = named is null ? null : await db.InvoiceStamps.Where(s => s.InvoiceId == named).Select(s => s.FiscalId).FirstOrDefaultAsync(ct);
        return isCredit ? new InvoiceRelation(RelationKind.Credit, fiscalId) : fiscalId is null ? null : new InvoiceRelation(RelationKind.Replacement, fiscalId);
    }
}
