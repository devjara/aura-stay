using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Invoices.Services;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using Microsoft.EntityFrameworkCore;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>Sigue las cancelaciones de las facturas timbradas, a petición de quien está en sesión.</summary>
public sealed class InvoiceCancelService(IDbContextFactory<AppDbContext> dbFactory, InvoicingAccess access, IInvoicingCountries countries, IStampingProvider provider, CancelSender sender, TimeProvider clock)
{
    /// <summary>Si el cliente tendría que aceptar. Lo dice el SAT, factura por factura.</summary>
    public async Task<CancelPath> PathAsync(Guid id, CancellationToken ct = default)
    {
        access.Property();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var stamp = await db.InvoiceStamps.Where(s => s.InvoiceId == id).Select(s => new { s.StampedFile, s.Invoice!.Country }).FirstOrDefaultAsync(ct);
        return stamp?.StampedFile is { } file && countries.Find(stamp.Country)?.Cancel is { } rules && await provider.StatusAsync(rules.StatusQuery(file), ct) is { } status ? status.Path : CancelPath.Unknown;
    }

    /// <summary>La última solicitud de cada factura, para refrescar la pantalla sin recargarla.</summary>
    public async Task<IReadOnlyDictionary<Guid, CancelView>> StatesAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        access.Property();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return (await CancelRows.ViewsAsync(db, countries, c => ids.Contains(c.InvoiceId), ct)).ToDictionary(g => g.Key, g => g.Last());
    }

    /// <summary>Manda la solicitud pendiente de una factura, o de la que esta sustituye, sin esperar su turno.</summary>
    public async Task SendAsync(Guid id, CancellationToken ct = default)
    {
        await access.EditorAsync();
        List<Guid> moving;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            var mine = db.InvoiceCancellations.Where(c => c.InvoiceId == id || c.ReplacementInvoiceId == id);
            await CancelSender.ReleaseAsync(db, mine, clock.GetUtcNow().UtcDateTime, ct);
            moving = await mine.Where(c => c.State == CancelState.Sending || c.State == CancelState.Asking).Select(c => c.Id).ToListAsync(ct);
        }
        foreach (var one in moving)
            await sender.SendAsync(one, now: true, ct);
    }

    /// <summary>Vuelve a pedir una cancelación que no se logró.</summary>
    public async Task AgainAsync(Guid id, CancellationToken ct = default)
    {
        var propertyId = await access.EditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        var invoice = await InvoiceService.FindAsync(db, id, ct) ?? throw Refused("ErrMissing");
        if (await CancelRows.LastAsync(db, id, ct) is not { State: CancelState.Refused or CancelState.Failed } last || invoice.Status != InvoiceStatus.Prepared)
            return;

        await InvoiceCorrections.CheckCreditsAsync(db, [id], ct);
        CancelRows.Ask(db, invoice, last.Reason, last.ReplacementInvoiceId, access.UserId, clock.GetUtcNow().UtcDateTime);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
    }

    /// <summary>Deja vigente una factura que no se pudo cancelar y descarta lo que iba a ocupar su lugar.</summary>
    public async Task KeepAsync(Guid id, CancellationToken ct = default)
    {
        var propertyId = await access.EditorAsync();
        var now = clock.GetUtcNow().UtcDateTime;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(propertyId), ct);
        if (await CancelRows.LastAsync(db, id, ct) is not { State: CancelState.Refused or CancelState.Failed } last)
            return;

        var others = db.Invoices.Where(i => i.Status == InvoiceStatus.Prepared && i.Type != InvoiceType.CreditNote && (i.OriginalInvoiceId == id || i.Id == last.ReplacementInvoiceId));
        if (await db.InvoiceStamps.AnyAsync(s => s.State != StampState.Rejected && others.Any(i => i.Id == s.InvoiceId), ct))
            throw Refused("ErrKeepReplaced");

        await others.ExecuteUpdateAsync(set => set.SetProperty(i => i.Status, InvoiceStatus.Discarded).SetProperty(i => i.DiscardedByUserId, access.UserId).SetProperty(i => i.DiscardedAtUtc, now), ct);
        await db.Invoices.Where(i => i.Id == id).ExecuteUpdateAsync(set => set.SetProperty(i => i.IsSuperseded, false), ct);
        (last.State, last.KeptAtUtc, last.KeptByUserId) = (CancelState.Kept, now, access.UserId);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
    }

    /// <summary>El acuse de la última solicitud que recibió el SAT.</summary>
    public async Task<string?> ReceiptAsync(Guid id, CancellationToken ct = default)
    {
        access.Property();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        return await db.InvoiceCancellations.Where(c => c.InvoiceId == id && c.Receipt != null).OrderByDescending(c => c.RequestedAtUtc).Select(c => c.Receipt).FirstOrDefaultAsync(ct);
    }
}
