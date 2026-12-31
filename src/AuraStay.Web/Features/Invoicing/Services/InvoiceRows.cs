using AuraStay.Invoicing;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Common.Input;
using AuraStay.Web.Common.Persistence;
using AuraStay.Web.Features.Invoicing.Models;
using Microsoft.EntityFrameworkCore;
using E = AuraStay.Web.Common.Persistence.Entities;
using static AuraStay.Web.Features.Invoicing.Services.InvoicingAccess;

namespace AuraStay.Web.Features.Invoicing.Services;

/// <summary>Pasa las facturas de sus tablas a la pantalla y al revés.</summary>
internal static class InvoiceRows
{
    public const int MaxName = 254;
    private const int MaxForeignTaxId = 40;

    public static async Task<BillingProfile> BillingAsync(AppDbContext db, Guid propertyId, CancellationToken ct)
    {
        var property = await db.Properties.AsNoTracking().Where(p => p.Id == propertyId)
            .Select(p => new { p.TaxRatePercent, p.LodgingTaxMode, p.LodgingTaxPercent }).FirstOrDefaultAsync(ct) ?? throw Refused("ErrNoProperty");
        var row = await db.PropertyBilling.AsNoTracking().FirstOrDefaultAsync(b => b.PropertyId == propertyId, ct)
            ?? new E.PropertyBilling { Country = InvoicingCountries.All[0].Country };
        var rates = new InvoiceRates(property.TaxRatePercent, property.LodgingTaxMode == LodgingTaxMode.None ? 0m : property.LodgingTaxPercent);

        return new BillingProfile(row.Country, row.TaxId, row.LegalName, row.Regime, row.PostalCode, rates)
        {
            LodgingTaxIncluded = property.LodgingTaxMode == LodgingTaxMode.Included,
            Events = row.Events,
            GlobalPeriod = row.GlobalPeriod,
            Seal = row is { SealTaxId: { } owner, SealSerial: { } serial, SealExpiresAtUtc: { } expires, SealCheckedAtUtc: { } read }
                ? new BillingSeal(owner, serial, Local(expires), Local(read)) : null
        };
    }

    public static async Task<BillingProfile> ReadyBillingAsync(AppDbContext db, Guid propertyId, CancellationToken ct) =>
        await BillingAsync(db, propertyId, ct) is { IsReady: true } billing ? billing : throw Refused("ErrSetup");

    /// <summary>El único documento de unos cargos, para lo que ya salió en uno solo.</summary>
    public static InvoiceDocument Plan(BillingProfile billing, InvoiceCustomer customer, IReadOnlyList<InvoiceCharge> charges) =>
        PlanAll(billing, customer, charges) is [var only] ? only : throw Refused("ErrReason");

    /// <summary>Los documentos de unos cargos, o el error con lo que falta.</summary>
    public static IReadOnlyList<InvoiceDocument> PlanAll(BillingProfile billing, InvoiceCustomer customer, IReadOnlyList<InvoiceCharge> charges)
    {
        var plan = billing.Rules!.Plan(new InvoiceRequest(billing.Issuer, customer, charges));
        if (plan.Problems.FirstOrDefault() is { } problem)
            throw new InvalidOperationException(problem.Message);

        return plan.Documents.Select(d => d.Recipient).Any(to => to.Name.Length > MaxName || to.ForeignTaxId?.Length > MaxForeignTaxId || to.ForeignCountry is { Length: not 2 })
            ? throw Refused("ErrTooLong") : plan.Documents;
    }

    /// <summary>Los documentos vigentes de la misma cuenta. Una global o una nota de crédito va sola.</summary>
    public static async Task<IReadOnlyList<E.Invoice>> TogetherAsync(AppDbContext db, E.Invoice invoice, CancellationToken ct) =>
        invoice.Type != InvoiceType.Invoice || invoice.Status != InvoiceStatus.Prepared ? [invoice]
            : await db.Invoices.AsNoTracking().Where(i => i.Type == InvoiceType.Invoice && i.Status == InvoiceStatus.Prepared
                && i.BookingId == invoice.BookingId && i.TableCheckId == invoice.TableCheckId && i.InquiryId == invoice.InquiryId && i.PaymentId == invoice.PaymentId).ToListAsync(ct);

    /// <summary>El identificador fiscal sin espacios, guiones ni puntos.</summary>
    public static string Compact(string? value) => new([.. (value ?? "").ToUpperInvariant().Where(c => char.IsLetterOrDigit(c) || c == '&')]);

    public static IReadOnlyList<InvoiceExtra> Read(IEnumerable<E.InvoiceExtra>? extras) => [.. (extras ?? []).Select(x => new InvoiceExtra(x.Label, x.Value))];

    /// <summary>Los mismos datos para otra factura: cada una guarda los suyos.</summary>
    public static List<E.InvoiceExtra> Copy(IEnumerable<E.InvoiceExtra>? extras) => [.. (extras ?? []).Select(x => new E.InvoiceExtra { Label = x.Label, Value = x.Value })];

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

    public static InvoiceLine Read(E.InvoiceLineRow row) => new(row.Kind, row.Description, row.NetAmount, row.VatAmount, row.LodgingTaxAmount);

    /// <summary>Los mismos importes, para otra factura.</summary>
    public static IReadOnlyList<InvoiceCharge> Settled(IEnumerable<E.InvoiceLineRow> rows) =>
        [.. rows.OrderBy(r => r.Position).Select(Read).Select(l => new InvoiceCharge(l.Kind, l.Description, l.Total) { Settled = l })];

    public static InvoiceDocument DocumentOf(E.Invoice row, IEnumerable<E.InvoiceLineRow> lines) => new(row.DocumentName,
        new InvoiceRecipient(row.CustomerTaxId, row.CustomerName, row.CustomerRegime, row.CustomerUse, row.CustomerPostalCode)
        {
            ForeignCountry = row.ForeignCountry, ForeignTaxId = row.ForeignTaxId
        },
        [.. lines.OrderBy(l => l.Position).Select(Read)]);

    public static InvoiceView View(E.Invoice row)
    {
        var sales = row.Type != InvoiceType.Global ? [] : row.Lines.OrderBy(l => l.Position).GroupBy(RefOf)
            .Select(g => (Ref: g.Key, First: g.First(), Lines: g.ToList())).ToList();
        var document = DocumentOf(row, row.Lines);

        if (row.Type == InvoiceType.Global)
            document = document with
            {
                Lines = [.. sales.Select(s => new InvoiceLine(s.First.Kind, s.First.AccountLabel ?? "", s.Lines.Sum(l => l.NetAmount), s.Lines.Sum(l => l.VatAmount), s.Lines.Sum(l => l.LodgingTaxAmount)))]
            };

        return new InvoiceView(row.Id, row.Status, row.AccountName, row.AccountLabel, row.Currency.Trim(), Local(row.CreatedAtUtc),
            row.DiscardedAtUtc is { } discarded ? Local(discarded) : null, document)
        {
            Type = row.Type,
            Country = row.Country,
            Extras = Read(row.Extras),
            Account = row.Type == InvoiceType.Invoice ? RefOf(row) : null,
            CustomerKind = row.CustomerKind,
            CancelReason = row.CancelReason,
            CancelledAt = row.CancelledAtUtc is { } cancelled ? Local(cancelled) : null,
            Sales = [.. sales.Select(s => new InvoiceSale(s.Ref, s.First.AccountName ?? "", s.First.AccountLabel ?? "", s.Lines.Sum(l => l.NetAmount + l.VatAmount + l.LodgingTaxAmount), Settled(s.Lines)))]
        };
    }

    public static DateTime Local(DateTime utc) => DateTime.SpecifyKind(utc, DateTimeKind.Utc).ToLocalTime();

    public static string PeriodLabel(DateOnly from, DateOnly to) => from == to
        ? InvoicingTexts.Get("UiGlobalLabelDay", Day(from)) : InvoicingTexts.Get("UiGlobalLabel", Day(from), Day(to));

    private static string Day(DateOnly day) => day.ToString("d MMM yyyy", Hospitality.Bookings.Models.Money.Culture);

    private static InvoiceRef RefOf(Guid? booking, Guid? table, Guid? inquiry, Guid? payment) =>
        booking is { } b ? new(InvoiceSource.Stay, b)
        : table is { } t ? new(InvoiceSource.Table, t)
        : payment is { } p ? new(InvoiceSource.EventPayment, p)
        : new(InvoiceSource.Event, inquiry ?? Guid.Empty);

    private static E.InvoiceLineRow Line(InvoiceLine line, int position) => new()
    {
        Position = position, Kind = line.Kind, Description = line.Description, NetAmount = line.Net, VatAmount = line.Vat, LodgingTaxAmount = line.LodgingTax
    };
}
