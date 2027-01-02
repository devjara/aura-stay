using AuraStay.Invoicing;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Persistence.Entities;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using AuraStay.Web.Features.Invoicing.Stamping.Models;
using Microsoft.EntityFrameworkCore;

namespace AuraStay.Web.Features.Invoicing.Stamping.Services;

/// <summary>Pide las cancelaciones y pregunta en qué van hasta que el SAT contesta.</summary>
public sealed class CancelSender(IDbContextFactory<AppDbContext> dbFactory, IStampingProvider provider, IInvoicingCountries countries, ISealSource seals, TimeProvider clock, ILogger<CancelSender> log)
{
    private const int MaxProblem = 1000;
    private const int Batch = 20;

    /// <summary>Cada cuánto se pregunta mientras el cliente no contesta.</summary>
    public static readonly TimeSpan Asking = TimeSpan.FromHours(1);

    /// <summary>Lo que tarda en confiarse de un rechazo que pudo ser de la solicitud anterior.</summary>
    public static readonly TimeSpan Settled = TimeSpan.FromDays(1);

    private static readonly TimeSpan[] Waits = [.. new[] { 1, 2, 5, 15, 30, 60 }.Select(m => TimeSpan.FromMinutes(m))];

    /// <summary>Sigue con las que tocan. Una que falla no detiene a las demás.</summary>
    public async Task RunAsync(CancellationToken ct = default)
    {
        if (!provider.IsEnabled)
            return;

        var now = clock.GetUtcNow().UtcDateTime;
        List<Guid> due;
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await ReleaseAsync(db, db.InvoiceCancellations.IgnoreQueryFilters(), now, ct);
            due = await db.InvoiceCancellations.IgnoreQueryFilters().Where(c => c.NextAttemptAtUtc <= now).OrderBy(c => c.NextAttemptAtUtc).Select(c => c.Id).Take(Batch).ToListAsync(ct);
        }

        foreach (var id in due)
        {
            try { await SendAsync(id, ct: ct); }
            catch (Exception ex) when (!ct.IsCancellationRequested) { log.LogError(ex, "No se pudo seguir con la cancelación {Cancellation}; se reintenta.", id); }
        }
    }

    /// <summary>Suelta las que esperaban a que se timbrara la que las sustituye.</summary>
    internal static Task ReleaseAsync(AppDbContext db, IQueryable<InvoiceCancellation> which, DateTime nowUtc, CancellationToken ct) =>
        which.Where(c => c.State == CancelState.Held && db.InvoiceStamps.IgnoreQueryFilters().Any(s => s.InvoiceId == c.ReplacementInvoiceId && s.FiscalId != null))
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.State, CancelState.Sending).SetProperty(c => c.NextAttemptAtUtc, nowUtc), ct);

    /// <summary>Manda una solicitud, o pregunta en qué va si ya se recibió. Con <paramref name="now"/>, sin esperar a que le toque. Si otro la tomó después, vale lo que diga el otro.</summary>
    public async Task SendAsync(Guid id, bool now = false, CancellationToken ct = default)
    {
        try { await FollowAsync(id, now, ct); }
        catch (DbUpdateConcurrencyException) { log.LogInformation("Otro envío siguió con la cancelación {Cancellation}.", id); }
    }

    private async Task FollowAsync(Guid id, bool now, CancellationToken ct)
    {
        var at = clock.GetUtcNow().UtcDateTime;
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        var taken = await db.InvoiceCancellations.IgnoreQueryFilters().Where(c => c.Id == id && (c.State == CancelState.Sending || c.State == CancelState.Asking) && (now || c.NextAttemptAtUtc <= at))
            .ExecuteUpdateAsync(set => set.SetProperty(c => c.Attempts, c => c.Attempts + 1).SetProperty(c => c.NextAttemptAtUtc, at + StampSender.Turn), ct);
        if (taken == 0)
            return;

        var row = await db.InvoiceCancellations.IgnoreQueryFilters().Include(c => c.Invoice).SingleAsync(c => c.Id == id, ct);
        var stamp = await db.InvoiceStamps.IgnoreQueryFilters().AsNoTracking().Where(s => s.InvoiceId == row.InvoiceId).Select(s => new { s.FiscalId, s.StampedFile }).SingleAsync(ct);

        if (row.ReceivedAtUtc is null && !await RequestAsync(db, row, stamp.FiscalId!, ct))
        {
            await db.SaveChangesAsync(CancellationToken.None);
            return;
        }

        var rules = countries.Find(row.Invoice!.Country)?.Cancel;
        var status = rules is null ? null : await provider.StatusAsync(rules.StatusQuery(stamp.StampedFile!), ct);
        if (status is { IsCancelled: true })
        {
            await ConfirmAsync(db, row);
            return;
        }

        var answered = status is { Progress: CancelProgress.Refused or CancelProgress.Expired };
        if (answered && await IsForThisAsync(db, row, ct))
            (row.State, row.IsExpired, row.AnsweredAtUtc, row.NextAttemptAtUtc) = (CancelState.Refused, status!.Progress == CancelProgress.Expired, Now, null);
        else if (status is { Progress: CancelProgress.InProcess })
            (row.State, row.NextAttemptAtUtc) = (CancelState.Asking, Now + Asking);
        else
            row.NextAttemptAtUtc = Now + (row.State == CancelState.Asking ? Asking : Wait(row.Attempts));
        await db.SaveChangesAsync(CancellationToken.None);
    }

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    private static TimeSpan Wait(int attempts) => Waits[Math.Clamp(attempts, 1, Waits.Length) - 1];

    /// <summary>Firma si hace falta y manda. Devuelve si el SAT la recibió.</summary>
    private async Task<bool> RequestAsync(AppDbContext db, InvoiceCancellation row, string fiscalId, CancellationToken ct)
    {
        if (row.SignedFile is null)
        {
            var (file, problem) = await SignAsync(db, row, fiscalId, ct);
            if (file is null)
            {
                Fail(row, problem);
                return false;
            }
            row.SignedFile = file;
            await db.SaveChangesAsync(ct);
        }

        var reply = await provider.CancelAsync(row.SignedFile, ct);
        row.Problem = Cut(reply.Message);
        if (reply.Outcome == CancelOutcome.Received)
        {
            (row.ReceivedAtUtc, row.Receipt, row.Problem) = (Now, reply.Receipt, null);
            await db.SaveChangesAsync(CancellationToken.None);
            return true;
        }

        if (reply.Outcome == CancelOutcome.Rejected)
            Fail(row, reply.Message);
        else
            row.NextAttemptAtUtc = Now + Wait(row.Attempts);
        return false;
    }

    private async Task<(string? File, string? Problem)> SignAsync(AppDbContext db, InvoiceCancellation row, string fiscalId, CancellationToken ct)
    {
        var invoice = row.Invoice!;
        if (countries.Find(invoice.Country)?.Cancel is not { } rules || await seals.FindAsync(row.PropertyId, invoice.IssuerTaxId, ct) is not { } seal)
            return (null, InvoicingTexts.Get("ErrCannotCancel"));

        var replacement = row.Reason != CancelReason.Replaced ? null
            : await db.InvoiceStamps.IgnoreQueryFilters().Where(s => s.InvoiceId == row.ReplacementInvoiceId).Select(s => s.FiscalId).FirstOrDefaultAsync(ct);
        var signed = rules.Request(new CancelOrder(invoice.IssuerTaxId, fiscalId, row.Reason, BillingRows.Local(Now - InvoiceStampingService.ClockMargin), replacement), seal.Certificate, seal.PrivateKey, seal.Password, Now);
        return (signed.Text, signed.Problem is { } problem ? InvoicingTexts.Get(problem) : null);
    }

    /// <summary>El SAT puede seguir enseñando el rechazo de una solicitud anterior.</summary>
    private async Task<bool> IsForThisAsync(AppDbContext db, InvoiceCancellation row, CancellationToken ct) =>
        row.State == CancelState.Asking || row.ReceivedAtUtc <= Now - Settled
            || !await db.InvoiceCancellations.IgnoreQueryFilters().AnyAsync(c => c.InvoiceId == row.InvoiceId && c.Id != row.Id && c.ReceivedAtUtc != null, ct);

    /// <summary>El SAT confirmó: hasta aquí la factura seguía vigente y su cuenta, ocupada.</summary>
    private async Task ConfirmAsync(AppDbContext db, InvoiceCancellation row)
    {
        await using var turn = await DbLocks.BeginAsync(db, DbLocks.Invoicing(row.PropertyId), CancellationToken.None);
        (row.State, row.AnsweredAtUtc, row.NextAttemptAtUtc, row.Problem) = (CancelState.Cancelled, Now, null, null);
        await db.SaveChangesAsync(CancellationToken.None);
        await db.Invoices.IgnoreQueryFilters().Where(i => i.Id == row.InvoiceId && i.Status == InvoiceStatus.Prepared).ExecuteUpdateAsync(set => set
            .SetProperty(i => i.Status, InvoiceStatus.Cancelled)
            .SetProperty(i => i.CancelReason, row.Reason)
            .SetProperty(i => i.CancelledByUserId, row.RequestedByUserId)
            .SetProperty(i => i.CancelledAtUtc, row.AnsweredAtUtc), CancellationToken.None);
        await turn.CommitAsync(CancellationToken.None);
    }

    private void Fail(InvoiceCancellation row, string? problem)
    {
        log.LogWarning("No se recibió la cancelación {Cancellation}.", row.Id);
        (row.State, row.Problem, row.AnsweredAtUtc, row.NextAttemptAtUtc) = (CancelState.Failed, Cut(problem), Now, null);
    }

    private static string? Cut(string? text) => text?.Length > MaxProblem ? text[..MaxProblem] : text;
}
