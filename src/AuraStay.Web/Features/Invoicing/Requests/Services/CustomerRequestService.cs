using AuraStay.Invoicing;
using AuraStay.Invoicing.Contracts;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Email;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Invoices.Services;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Requests.Services;

/// <summary>Lo que hace recepción: pedirle a un cliente sus datos con un enlace, y anularlo.</summary>
public sealed class CustomerRequestService(IDbContextFactory<AppDbContext> dbFactory, InvoicingAccess access, IInvoicingCountries countries, EmailOutbox outbox)
{
    /// <summary>Deja abierto el enlace de una cuenta y, si va por correo, lo manda. Repetirlo con el mismo enlace alarga su plazo.</summary>
    public async Task SendAsync(InvoiceRef account, string token, InvoiceLinkChannel channel, CancellationToken ct = default)
    {
        var propertyId = await access.EditorAsync();
        if (!CustomerDataRows.IsToken(token))
            throw Refused("ErrDataLink");

        InvoiceAccount found;
        DateOnly lastDay;
        var url = channel == InvoiceLinkChannel.Email ? outbox.Link(CustomerDataRows.PathFor(token)) ?? throw Refused("ErrDataPublicUrl") : "";
        await using (var db = await dbFactory.CreateDbContextAsync(ct))
        {
            await using var turn = await DbLocks.BeginAsync(db, CustomerDataRows.OwnerLock(account), ct);
            var billing = await BillingRows.ReadyBillingAsync(db, countries, propertyId, ct);
            found = (await InvoiceAccounts.ListAsync(db, billing, DateTime.UtcNow.AddDays(-InvoiceBoard.Days), account, ct)).SingleOrDefault() ?? throw Refused("ErrAccount");
            if (channel == InvoiceLinkChannel.Email && found.Email.Length == 0)
                throw Refused("ErrDataNoEmail");

            var row = await CustomerDataRows.Of(db.InvoiceCustomerData, account).FirstOrDefaultAsync(ct);
            if (row is null)
            {
                row = new E.InvoiceCustomerData { Id = Guid.CreateVersion7(), PropertyId = propertyId };
                (row.BookingId, row.TableCheckId, row.InquiryId, row.PaymentId) = account.Source switch
                {
                    InvoiceSource.Stay => (account.Id, null, null, null),
                    InvoiceSource.Table => (null, account.Id, null, null),
                    InvoiceSource.Event => (null, null, account.Id, null),
                    _ => ((Guid?)null, (Guid?)null, found.InquiryId, (Guid?)account.Id)
                };
                db.InvoiceCustomerData.Add(row);
            }

            lastDay = CustomerDataRows.LastDay(found.ClosedOn, DateOnly.FromDateTime(DateTime.Now));
            (row.LinkToken, row.LinkChannel, row.LinkSentByUserId, row.LinkSentAtUtc) = (token, channel, access.UserId, DateTime.UtcNow);
            row.LinkExpiresAtUtc = lastDay.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Local).ToUniversalTime();
            (row.Place, row.StartsOn, row.EndsOn, row.TotalAmount, row.Currency) = (found.Place, found.StartsOn, found.ClosedOn, found.Total, found.Currency);
            await db.SaveChangesAsync(ct);
            await turn.CommitAsync(ct);
        }

        if (channel != InvoiceLinkChannel.Email)
            return;

        var brand = await outbox.BrandAsync(propertyId, ct);
        var name = found.Name == InvoicingTexts.Get("UiNoName") ? "" : found.Name;
        await outbox.EnqueueAsync(propertyId, EmailTemplates.InvoiceDataKind, found.Email, name,
            EmailTemplates.InvoiceData(brand, name, found.Place, url, lastDay), found.Id, ct: ct);
    }

    /// <summary>El enlace deja de servir. Si el cliente ya mandó sus datos, se quedan.</summary>
    public async Task CancelAsync(InvoiceRef account, CancellationToken ct = default)
    {
        await access.EditorAsync();
        await using var db = await dbFactory.CreateDbContextAsync(ct);
        await using var turn = await DbLocks.BeginAsync(db, CustomerDataRows.OwnerLock(account), ct);
        if (await CustomerDataRows.Of(db.InvoiceCustomerData, account).FirstOrDefaultAsync(ct) is not { } row)
            return;

        if (row.ReceivedAtUtc is null)
            db.InvoiceCustomerData.Remove(row);
        else
            (row.LinkToken, row.LinkChannel, row.LinkSentAtUtc, row.LinkExpiresAtUtc, row.LinkSentByUserId) = (null, null, null, null, null);
        await db.SaveChangesAsync(ct);
        await turn.CommitAsync(ct);
    }
}
