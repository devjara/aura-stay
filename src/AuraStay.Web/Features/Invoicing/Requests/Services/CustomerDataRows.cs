using System.Security.Cryptography;
using AuraStay.Invoicing;
using AuraStay.Invoicing.Contracts;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Common.Ui.Forms;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Invoices.Services;
using AuraStay.Web.Features.Invoicing.Requests.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;

namespace AuraStay.Web.Features.Invoicing.Requests.Services;

/// <summary>Los datos de los clientes, de su tabla a las pantallas, y sus reglas.</summary>
public static class CustomerDataRows
{
    public const string PagePath = "/invoice-data";
    private const int TokenBytes = 32;
    private const int GraceDays = 3;

    private static readonly InvoiceField[] Fields =
        [InvoiceField.Residence, InvoiceField.TaxId, InvoiceField.Name, InvoiceField.Regime, InvoiceField.Use, InvoiceField.PostalCode];

    /// <summary>Un enlace nuevo, imposible de adivinar.</summary>
    public static string NewToken() => Convert.ToBase64String(RandomNumberGenerator.GetBytes(TokenBytes)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static bool IsToken(string? token) => token is { Length: 43 } && token.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    public static string PathFor(string token) => $"{PagePath}/{token}";

    /// <summary>El último día del enlace: el fin del mes en que se cerró la cuenta, o del mes en curso si ya pasó, y nunca menos de tres días.</summary>
    public static DateOnly LastDay(DateOnly closedOn, DateOnly today)
    {
        var month = closedOn > today ? closedOn : today;
        var end = new DateOnly(month.Year, month.Month, DateTime.DaysInMonth(month.Year, month.Month));
        return end < today.AddDays(GraceDays) ? today.AddDays(GraceDays) : end;
    }

    /// <summary>Lo que está mal en lo que escribió el cliente. Vacío si se puede guardar.</summary>
    public static IReadOnlyList<InvoiceProblem> Problems(ICountryInvoicing rules, InvoiceIssuer issuer, InvoiceCustomer customer) =>
        [.. rules.Invoices!.Plan(new InvoiceRequest(issuer, customer, [new InvoiceCharge(ChargeKind.Lodging, "", 1m)])).Problems.Where(p => Fields.Contains(p.Field))];

    /// <summary>Si el cliente dejó vacío su identificador, que en el panel sí se admite para «Público en general».</summary>
    public static bool LacksTaxId(InvoiceCustomer customer) => string.IsNullOrWhiteSpace(customer.TaxId);

    internal static string OwnerLock(InvoiceRef account) => $"invoice-data:{account.Id:N}";

    internal static IQueryable<E.InvoiceCustomerData> Of(IQueryable<E.InvoiceCustomerData> rows, InvoiceRef account) => account.Source switch
    {
        InvoiceSource.Stay => rows.Where(r => r.BookingId == account.Id),
        InvoiceSource.Table => rows.Where(r => r.TableCheckId == account.Id),
        InvoiceSource.EventPayment => rows.Where(r => r.PaymentId == account.Id),
        _ => rows.Where(r => r.InquiryId == account.Id && r.PaymentId == null)
    };

    internal static InvoiceRef RefOf(E.InvoiceCustomerData row) => InvoiceRows.RefOf(row.BookingId, row.TableCheckId, row.InquiryId, row.PaymentId);

    internal static DataRequest Read(E.InvoiceCustomerData row, DateTime nowUtc) => new(Received(row),
        row is { LinkToken: { } token, LinkChannel: { } channel, LinkSentAtUtc: { } sent, LinkExpiresAtUtc: { } expires } && expires > nowUtc
            ? new DataLink(token, channel, BillingRows.Local(sent), BillingRows.Local(expires)) : null);

    internal static ReceivedData? Received(E.InvoiceCustomerData row) => row is { ReceivedAtUtc: { } on, Origin: { } origin }
        ? new ReceivedData(new InvoiceCustomer { Kind = row.CustomerKind, Residence = row.Residence, TaxId = row.TaxId, Name = row.Name, Regime = row.Regime, PostalCode = row.PostalCode },
            row.Email, BillingRows.Local(on), origin) : null;

    /// <summary>Guarda lo que mandó el cliente, o explica qué falta.</summary>
    internal static void Write(E.InvoiceCustomerData row, BillingProfile billing, InvoiceCustomer typed, string email, InvoiceDataOrigin origin, DateTime nowUtc)
    {
        var rules = billing.Rules ?? throw InvoicingAccess.Refused("ErrCountry");
        var customer = InvoiceRows.Clean(typed) with { Use = null, Extras = [] };
        var local = customer.Residence == billing.Country;

        if (!Enum.IsDefined(customer.Kind) || !local && HotelCountries.Residences.All(c => c.Iso != customer.Residence))
            throw InvoicingAccess.Refused("ErrDataCountry");
        if (LacksTaxId(customer))
            throw InvoicingAccess.Refused("ErrDataTaxId", local ? rules.TaxIds.Name : InvoicingTexts.Get("UiDataPassport"));
        if (Problems(rules, billing.Issuer, customer) is [var problem, ..])
            throw new InvalidOperationException(problem.Message);
        if (FieldRules.Email(email) is { } wrong)
            throw new InvalidOperationException(wrong);

        var taxId = local ? BillingRows.Compact(customer.TaxId) : customer.TaxId!;
        var address = InputSanitizer.Email(email) ?? "";
        if (customer.Name!.Length > BillingRows.MaxName || taxId.Length > (local ? 20 : 40) || address.Length > 256)
            throw InvoicingAccess.Refused("ErrTooLong");

        (row.CustomerKind, row.Residence, row.TaxId, row.Name, row.Email) = (customer.Kind, customer.Residence, taxId, customer.Name, address);
        (row.Regime, row.PostalCode) = local ? (customer.Regime ?? "", customer.PostalCode ?? "") : ("", "");
        (row.Origin, row.ReceivedAtUtc) = (origin, nowUtc);
    }

    /// <summary>Si la cuenta ya tiene factura, suelta o dentro de una global.</summary>
    internal static async Task<bool> IsInvoicedAsync(AppDbContext db, Guid propertyId, InvoiceRef account, CancellationToken ct)
    {
        var invoices = db.Invoices.IgnoreQueryFilters().Where(i => i.PropertyId == propertyId && (i.Status == InvoiceStatus.Prepared || i.CancelReason == CancelReason.NotDone));
        var id = account.Id;
        return account.Source switch
        {
            InvoiceSource.Stay => await invoices.AnyAsync(i => i.BookingId == id || i.Lines.Any(l => l.BookingId == id), ct),
            InvoiceSource.Table => await invoices.AnyAsync(i => i.TableCheckId == id || i.Lines.Any(l => l.TableCheckId == id), ct),
            InvoiceSource.EventPayment => await invoices.AnyAsync(i => i.Type == InvoiceType.Invoice && i.PaymentId == id || i.Lines.Any(l => l.PaymentId == id), ct),
            _ => await invoices.AnyAsync(i => i.InquiryId == id || i.Lines.Any(l => l.InquiryId == id), ct)
        };
    }
}
