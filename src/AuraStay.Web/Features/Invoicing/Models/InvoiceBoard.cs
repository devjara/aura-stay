using AuraStay.Invoicing;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Features.Invoicing.Models;

public enum InvoiceSource { Stay, Table, Event, EventPayment }

/// <summary>Qué cuenta es.</summary>
public readonly record struct InvoiceRef(InvoiceSource Source, Guid Id);

/// <summary>El sello comprobado. AuraStay no tiene los archivos.</summary>
public sealed record BillingSeal(string TaxId, string Serial, DateTime ExpiresAt, DateTime CheckedAt);

/// <summary>Los datos fiscales del negocio, con las tasas que tiene hoy en Propiedad.</summary>
public sealed record BillingProfile(string Country, string TaxId, string Name, string Regime, string PostalCode, InvoiceRates Rates)
{
    /// <summary>El impuesto de hospedaje ya va dentro del precio, así que las reservas no lo guardan aparte.</summary>
    public bool LodgingTaxIncluded { get; init; }

    public EventInvoicing Events { get; init; }
    public InvoicePeriod GlobalPeriod { get; init; } = InvoicePeriod.Month;
    public BillingSeal? Seal { get; init; }

    /// <summary>El sello es de este RFC y no ha vencido.</summary>
    public bool IsSealed => Seal is { } seal && seal.TaxId == TaxId && seal.ExpiresAt > DateTime.Now;

    public ICountryInvoicing? Rules => InvoicingCountries.Find(Country);

    public InvoiceIssuer Issuer => new(TaxId, Name, Regime, PostalCode, Rates);

    public IReadOnlyList<InvoiceProblem> Problems => Rules?.CheckIssuer(Issuer) ?? [];

    public bool IsReady => Rules is not null && Problems.Count == 0;
}

/// <summary>Una cuenta cerrada y pagada que todavía no tiene factura.</summary>
public sealed record InvoiceAccount(InvoiceSource Source, Guid Id, string Name, string Label, DateOnly ClosedOn, string Currency,
    IReadOnlyList<InvoiceCharge> Charges)
{
    /// <summary>De qué evento es, si la cuenta es uno de sus pagos.</summary>
    public Guid? InquiryId { get; init; }

    public InvoiceRef Ref => new(Source, Id);

    public decimal Total => Charges.Sum(c => c.Paid);
}

/// <summary>Una factura guardada, tal como quedó.</summary>
public sealed record InvoiceView(Guid Id, InvoiceStatus Status, string AccountName, string AccountLabel, string Currency,
    DateTime CreatedAt, DateTime? DiscardedAt, InvoiceDocument Document)
{
    public InvoiceType Type { get; init; }

    /// <summary>El país con cuyas reglas se preparó.</summary>
    public string Country { get; init; } = "";

    /// <summary>De qué cuenta es, si es una factura suelta.</summary>
    public InvoiceRef? Account { get; init; }

    /// <summary>Los datos que pidió la empresa.</summary>
    public IReadOnlyList<InvoiceExtra> Extras { get; init; } = [];

    public PartyKind CustomerKind { get; init; }
    public CancelReason? CancelReason { get; init; }
    public DateTime? CancelledAt { get; init; }

    /// <summary>Las ventas que junta. Solo en la factura global.</summary>
    public IReadOnlyList<InvoiceSale> Sales { get; init; } = [];
}

/// <summary>Una venta dentro de la factura global.</summary>
public sealed record InvoiceSale(InvoiceRef Ref, string Name, string Label, decimal Total, IReadOnlyList<InvoiceCharge> Charges);

/// <summary>Un reembolso que todavía no tiene nota de crédito.</summary>
public sealed record InvoiceRefund(Guid Id, decimal Amount, DateTime On, string Label);

/// <summary>Lo que se elige para la factura global.</summary>
public sealed record GlobalDraft(Guid Command, InvoicePeriod Period, DateOnly From, IReadOnlyList<InvoiceRef> Accounts, decimal Total);

/// <summary>Los datos que una empresa pide en sus facturas.</summary>
public sealed record Addenda(Guid Id, string TaxId, string Name, IReadOnlyList<InvoiceExtra> Fields);

/// <summary>Lo que enseña la pestaña Facturas.</summary>
public sealed record InvoiceBoard(BillingProfile Billing, IReadOnlyList<InvoiceAccount> Accounts, IReadOnlyList<InvoiceView> Invoices, bool CanEdit)
{
    /// <summary>Cuántos días hacia atrás se enseñan.</summary>
    public const int Days = 90;

    /// <summary>Las empresas que piden datos suyos.</summary>
    public IReadOnlyList<Addenda> Addendas { get; init; } = [];

    public IEnumerable<InvoiceView> Prepared => Invoices.Where(i => i.Status == InvoiceStatus.Prepared);

    /// <summary>Todos los documentos vigentes de su cuenta: hay países que la separan en varios.</summary>
    public IReadOnlyList<InvoiceView> Together(InvoiceView invoice) =>
        invoice is { Status: InvoiceStatus.Prepared, Account: { } account } && Prepared.Where(i => i.Account == account).ToList() is { Count: > 0 } all ? all : [invoice];
}

/// <summary>Lo que se teclea para preparar una factura.</summary>
public sealed record InvoiceDraft(Guid Command, InvoiceSource Source, Guid AccountId, decimal Total, InvoiceCustomer Customer);

/// <summary>Los días, semanas o meses de la factura global.</summary>
public static class InvoicePeriods
{
    public static (DateOnly From, DateOnly To) Around(InvoicePeriod period, DateOnly day)
    {
        if (period == InvoicePeriod.Day)
            return (day, day);
        if (period == InvoicePeriod.Month)
            return (new DateOnly(day.Year, day.Month, 1), new DateOnly(day.Year, day.Month, DateTime.DaysInMonth(day.Year, day.Month)));

        var monday = day.AddDays(-(((int)day.DayOfWeek + 6) % 7));
        return (monday, monday.AddDays(6));
    }
}
