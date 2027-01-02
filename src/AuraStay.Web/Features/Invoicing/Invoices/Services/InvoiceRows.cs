using AuraStay.Invoicing;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Invoices.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Settings.Services;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Settings.Services.BillingRows;
using static AuraStay.Web.Features.Invoicing.Settings.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Invoices.Services;

/// <summary>Pasa las facturas de sus tablas a la pantalla y al revés.</summary>
internal static class InvoiceRows
{
    private const int MaxForeignTaxId = 40;

    /// <summary>El único documento de unos cargos, para lo que ya salió en uno solo.</summary>
    public static InvoiceDocument Plan(BillingProfile billing, InvoiceCustomer customer, IReadOnlyList<InvoiceCharge> charges, InvoiceSettlement settlement) =>
        PlanAll(billing, customer, charges, settlement) is [var only] ? only : throw Refused("ErrReason");

    /// <summary>Los documentos de unos cargos, o el error con lo que falta.</summary>
    public static IReadOnlyList<InvoiceDocument> PlanAll(BillingProfile billing, InvoiceCustomer customer, IReadOnlyList<InvoiceCharge> charges, InvoiceSettlement settlement)
    {
        var plan = billing.Rules!.Invoices!.Plan(new InvoiceRequest(billing.Issuer, customer, charges) { Settlement = settlement });
        if (plan.Problems.FirstOrDefault() is { } problem)
            throw new InvalidOperationException(problem.Message);

        return plan.Documents.Select(d => d.Recipient).Any(to => to.Name.Length > MaxName || to.ForeignTaxId?.Length > MaxForeignTaxId || to.ForeignCountry is { Length: not 2 })
            ? throw Refused("ErrTooLong") : plan.Documents;
    }

    /// <summary>Los documentos vigentes de la misma cuenta. Una global, una nota de crédito o una que ya tiene quien la sustituya va sola.</summary>
    public static async Task<IReadOnlyList<E.Invoice>> TogetherAsync(AppDbContext db, E.Invoice invoice, CancellationToken ct) =>
        invoice.Type != InvoiceType.Invoice || invoice.Status != InvoiceStatus.Prepared || invoice.IsSuperseded ? [invoice]
            : await db.Invoices.AsNoTracking().Where(i => i.Type == InvoiceType.Invoice && i.Status == InvoiceStatus.Prepared && !i.IsSuperseded
                && i.BookingId == invoice.BookingId && i.TableCheckId == invoice.TableCheckId && i.InquiryId == invoice.InquiryId && i.PaymentId == invoice.PaymentId).ToListAsync(ct);

    public static InvoiceCustomer Clean(InvoiceCustomer customer) => customer with
    {
        TaxId = InputSanitizer.Text(customer.TaxId),
        Name = InputSanitizer.Text(customer.Name),
        PostalCode = InputSanitizer.Text(customer.PostalCode)
    };

    public static E.Invoice New(Guid id, Guid propertyId, InvoiceType type, BillingProfile billing, InvoiceDocument document, PartyKind kind,
        string currency, string name, string label, Guid? userId) => new()
    {
        Id = id,
        PropertyId = propertyId,
        Type = type,
        Status = InvoiceStatus.Prepared,
        AccountName = name,
        AccountLabel = label,
        Country = billing.Country,
        DocumentName = document.Name,
        IssuerTaxId = billing.TaxId,
        IssuerName = billing.Name,
        IssuerRegime = billing.Regime,
        IssuerPostalCode = billing.PostalCode,
        CustomerKind = kind,
        CustomerTaxId = document.Recipient.TaxId,
        CustomerName = document.Recipient.Name,
        CustomerRegime = document.Recipient.Regime,
        CustomerUse = document.Recipient.Use,
        CustomerPostalCode = document.Recipient.PostalCode,
        ForeignCountry = document.Recipient.ForeignCountry,
        ForeignTaxId = document.Recipient.ForeignTaxId,
        Currency = currency,
        NetAmount = document.Net,
        VatAmount = document.Vat,
        LodgingTaxAmount = document.LodgingTax,
        TotalAmount = document.Total,
        PaymentForm = document.Payment?.Form ?? "",
        PaymentMethod = document.Payment?.Method ?? "",
        CreatedByUserId = userId,
        CreatedAtUtc = DateTime.UtcNow,
        Lines = [.. document.Lines.Select((line, i) => Line(line, i))]
    };

    /// <summary>Pone de qué cuenta es la factura.</summary>
    public static void Assign(E.Invoice row, InvoiceRef account, Guid? inquiryId)
    {
        row.BookingId = account.Source == InvoiceSource.Stay ? account.Id : null;
        row.TableCheckId = account.Source == InvoiceSource.Table ? account.Id : null;
        row.InquiryId = account.Source switch { InvoiceSource.Event => account.Id, InvoiceSource.EventPayment => inquiryId, _ => null };
        row.PaymentId = account.Source == InvoiceSource.EventPayment ? account.Id : null;
    }

    public static InvoiceRef RefOf(E.InvoiceLineRow line) => RefOf(line.BookingId, line.TableCheckId, line.InquiryId, line.PaymentId);

    public static InvoiceRef RefOf(E.Invoice row) => RefOf(row.BookingId, row.TableCheckId, row.InquiryId, row.PaymentId);

    /// <summary>Los renglones de una cuenta dentro de la factura global.</summary>
    public static IEnumerable<E.InvoiceLineRow> SaleLines(InvoiceAccount account, InvoiceDocument document) => document.Lines.Select(line =>
    {
        var row = Line(line, 0);
        row.BookingId = account.Source == InvoiceSource.Stay ? account.Id : null;
        row.TableCheckId = account.Source == InvoiceSource.Table ? account.Id : null;
        row.InquiryId = account.Source == InvoiceSource.Event ? account.Id : account.InquiryId;
        row.PaymentId = account.Source == InvoiceSource.EventPayment ? account.Id : null;
        row.AccountName = account.Name;
        row.AccountLabel = account.Label;
        return row;
    });

    public static InvoiceLine Read(E.InvoiceLineRow row) => new(row.Kind, row.Description, row.NetAmount,
        [.. row.Taxes.Select(t => new InvoiceTax(t.Kind, t.BaseAmount, t.Rate, t.Amount)).OrderBy(t => t.Kind).ThenByDescending(t => t.Rate)]);

    /// <summary>Los mismos importes, para otra factura.</summary>
    public static IReadOnlyList<InvoiceCharge> Settled(IEnumerable<E.InvoiceLineRow> rows) =>
        [.. rows.OrderBy(r => r.Position).Select(Read).Select(l => new InvoiceCharge(l.Kind, l.Description, l.Total) { Settled = l })];

    public static InvoiceDocument DocumentOf(E.Invoice row, IEnumerable<E.InvoiceLineRow> lines) => new(row.DocumentName,
        new InvoiceRecipient(row.CustomerTaxId, row.CustomerName, row.CustomerRegime, row.CustomerUse, row.CustomerPostalCode)
        {
            ForeignCountry = row.ForeignCountry, ForeignTaxId = row.ForeignTaxId
        },
        [.. lines.OrderBy(l => l.Position).Select(Read)])
    {
        Payment = row.PaymentForm.Length > 0 ? new PaymentTerms(row.PaymentForm, row.PaymentMethod) : null
    };

    /// <summary>Con <paramref name="replaces"/>, la factura sustituye a otra que tenía un dato mal.</summary>
    public static InvoiceView View(E.Invoice row, bool replaces = false)
    {
        var sales = row.Type != InvoiceType.Global ? [] : row.Lines.OrderBy(l => l.Position).GroupBy(RefOf)
            .Select(g => (Ref: g.Key, First: g.First(), Lines: g.ToList(), Sum: InvoiceLine.Combine(g.First().Kind, g.First().AccountLabel ?? "", [.. g.Select(Read)]))).ToList();
        var document = DocumentOf(row, row.Lines);

        if (row.Type == InvoiceType.Global)
            document = document with
            {
                Lines = [.. sales.Select(s => s.Sum)]
            };

        return new InvoiceView(row.Id, row.Status, row.AccountName, row.AccountLabel, row.Currency.Trim(), Local(row.CreatedAtUtc),
            row.DiscardedAtUtc is { } discarded ? Local(discarded) : null, document)
        {
            Type = row.Type,
            Country = row.Country,
            Issuer = new InvoiceIssuer(row.IssuerTaxId, row.IssuerName, row.IssuerRegime, row.IssuerPostalCode, new InvoiceRates(0m, 0m)),
            Period = row is { Period: { } length, PeriodFrom: { } from } ? new GlobalPeriod(length switch { InvoicePeriod.Day => GlobalPeriodLength.Day, InvoicePeriod.Week => GlobalPeriodLength.Week, _ => GlobalPeriodLength.Month }, from) : null,
            Related = row.Type == InvoiceType.CreditNote ? new InvoiceRelation(RelationKind.Credit) : replaces ? new InvoiceRelation(RelationKind.Replacement) : null,
            Extras = BillingRows.Read(row.Extras),
            Account = row.Type == InvoiceType.Invoice ? RefOf(row) : null,
            Card = row.PaymentCard,
            CustomerKind = row.CustomerKind,
            CancelReason = row.CancelReason,
            OriginalId = row.OriginalInvoiceId,
            IsSuperseded = row.IsSuperseded,
            CreatedById = row.CreatedByUserId,
            CancelledById = row.CancelledByUserId,
            DiscardedById = row.DiscardedByUserId,
            CancelledAt = row.CancelledAtUtc is { } cancelled ? Local(cancelled) : null,
            Sales = [.. sales.Select(s => new InvoiceSale(s.Ref, s.First.AccountName ?? "", s.First.AccountLabel ?? "", s.Sum.Total, Settled(s.Lines)))]
        };
    }

    public static string PeriodLabel(DateOnly from, DateOnly to) => from == to
        ? InvoicingTexts.Get("UiGlobalLabelDay", Day(from)) : InvoicingTexts.Get("UiGlobalLabel", Day(from), Day(to));

    private static string Day(DateOnly day) => day.ToString("d MMM yyyy", Hospitality.Bookings.Models.Money.Culture);

    internal static InvoiceRef RefOf(Guid? booking, Guid? table, Guid? inquiry, Guid? payment) =>
        booking is { } b ? new(InvoiceSource.Stay, b)
        : table is { } t ? new(InvoiceSource.Table, t)
        : payment is { } p ? new(InvoiceSource.EventPayment, p)
        : new(InvoiceSource.Event, inquiry ?? Guid.Empty);

    /// <summary>El mismo renglón de una venta, para la global que se rehace.</summary>
    public static E.InvoiceLineRow Copy(E.InvoiceLineRow line, int position)
    {
        var copy = Line(Read(line), position);
        (copy.BookingId, copy.TableCheckId, copy.InquiryId, copy.PaymentId) = (line.BookingId, line.TableCheckId, line.InquiryId, line.PaymentId);
        (copy.AccountName, copy.AccountLabel) = (line.AccountName, line.AccountLabel);
        return copy;
    }

    private static E.InvoiceLineRow Line(InvoiceLine line, int position) => new()
    {
        Position = position, Kind = line.Kind, Description = line.Description, NetAmount = line.Net,
        Taxes = [.. line.Taxes.Select(t => new E.InvoiceLineTax { Kind = t.Kind, Rate = t.Rate, BaseAmount = t.Base, Amount = t.Amount })]
    };
}
