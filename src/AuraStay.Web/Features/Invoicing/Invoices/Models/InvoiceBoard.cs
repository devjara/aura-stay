using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;
using AuraStay.Web.Features.Invoicing.Requests.Models;
using AuraStay.Web.Features.Invoicing.Settings.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Models;

namespace AuraStay.Web.Features.Invoicing.Invoices.Models;

public enum InvoiceSource { Stay, Table, Event, EventPayment }

/// <summary>Qué cuenta es.</summary>
public readonly record struct InvoiceRef(InvoiceSource Source, Guid Id);

/// <summary>Un cobro de la cuenta, ya sin lo que se devolvió.</summary>
public sealed record InvoiceReceipt(PaymentProvider Provider, DateTime PaidAt, decimal Amount)
{
    public PaymentMeans Means => Provider switch
    {
        PaymentProvider.Cash => PaymentMeans.Cash,
        PaymentProvider.Transfer => PaymentMeans.Transfer,
        _ => PaymentMeans.Card
    };
}

/// <summary>Los datos de la última factura de un cliente, y de qué día es.</summary>
public sealed record PastCustomer(InvoiceCustomer Customer, DateTime On);

/// <summary>Una cuenta cerrada y pagada que todavía no tiene factura.</summary>
public sealed record InvoiceAccount(InvoiceSource Source, Guid Id, string Name, string Label, DateOnly ClosedOn, string Currency,
    IReadOnlyList<InvoiceCharge> Charges)
{
    /// <summary>De qué evento es, si la cuenta es uno de sus pagos.</summary>
    public Guid? InquiryId { get; init; }

    public IReadOnlyList<InvoiceReceipt> Receipts { get; init; } = [];

    /// <summary>El correo del cliente. Vacío si no lo dejó.</summary>
    public string Email { get; init; } = "";

    /// <summary>Con qué datos se le facturó la última vez.</summary>
    public PastCustomer? Past { get; init; }

    /// <summary>Los dígitos para escribirle por WhatsApp. Vacío si no dejó un número completo.</summary>
    public string WhatsApp { get; init; } = "";

    /// <summary>La cabaña, el restaurante o el evento, sin el código de la cuenta.</summary>
    public string Place { get; init; } = "";

    /// <summary>El día de llegada, si es una estancia.</summary>
    public DateOnly? StartsOn { get; init; }

    /// <summary>Los datos que mandó el cliente, o el enlace con que se le pidieron.</summary>
    public DataRequest? Request { get; init; }

    public InvoiceRef Ref => new(Source, Id);

    public decimal Total => Charges.Sum(c => c.Paid);
}

/// <summary>Una factura guardada, tal como quedó.</summary>
public sealed record InvoiceView(Guid Id, InvoiceStatus Status, string AccountName, string AccountLabel, string Currency,
    DateTime CreatedAt, DateTime? DiscardedAt, InvoiceDocument Document)
{
    public InvoiceType Type { get; init; }

    /// <summary>En qué va su timbre. <c>null</c> si no se ha mandado.</summary>
    public StampView? Stamp { get; init; }

    /// <summary>En qué va, mientras la factura siga vigente.</summary>
    public StampState? Stamping => Status == InvoiceStatus.Prepared ? Stamp?.State : null;

    /// <summary>Las veces que se ha pedido cancelarla, de la primera a la última.</summary>
    public IReadOnlyList<CancelView> Cancellations { get; init; } = [];

    /// <summary>La última solicitud de cancelación, mientras la factura siga vigente y nadie haya decidido dejarla así.</summary>
    public CancelView? Cancelling => Status == InvoiceStatus.Prepared && Cancellations is [.., { State: not CancelState.Kept } last] ? last : null;

    /// <summary>El cliente ya dijo que no una vez: la siguiente solicitud no se cancela sola.</summary>
    public bool WasRefused => Cancellations.SkipLast(1).Any(c => c.AnsweredAt is not null && c.HasReceipt);

    /// <summary>La factura de la que sale: a la que sustituye, de la que resta o de la que se separó.</summary>
    public Guid? OriginalId { get; init; }

    /// <summary>Otra ya ocupa su lugar.</summary>
    public bool IsSuperseded { get; init; }

    /// <summary>No se timbra hasta que el SAT confirme la cancelación de la anterior.</summary>
    public bool WaitsForCancel { get; init; }

    public Guid? CreatedById { get; init; }
    public Guid? CancelledById { get; init; }
    public Guid? DiscardedById { get; init; }

    /// <summary>Se puede descartar, corregir o mandar a timbrar.</summary>
    public bool IsOpen => Status == InvoiceStatus.Prepared && Stamp is null or { State: StampState.Rejected };

    /// <summary>El país con cuyas reglas se preparó.</summary>
    public string Country { get; init; } = "";

    /// <summary>El negocio como estaba al prepararla.</summary>
    public InvoiceIssuer? Issuer { get; init; }

    /// <summary>El periodo que junta. Solo en la factura global.</summary>
    public GlobalPeriod? Period { get; init; }

    /// <summary>La factura de la que resta o a la que sustituye.</summary>
    public InvoiceRelation? Related { get; init; }

    /// <summary>De qué cuenta es, si es una factura suelta.</summary>
    public InvoiceRef? Account { get; init; }

    /// <summary>Los datos que pidió la empresa.</summary>
    public IReadOnlyList<InvoiceExtra> Extras { get; init; } = [];

    /// <summary>Lo que se contestó sobre la tarjeta.</summary>
    public CardKind? Card { get; init; }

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
public sealed record GlobalDraft(Guid Command, InvoicePeriod Period, DateOnly From, IReadOnlyList<InvoiceRef> Accounts, decimal Total)
{
    public CardKind? Card { get; init; }
}

/// <summary>Lo que enseña la pestaña Facturas.</summary>
public sealed record InvoiceBoard(BillingProfile Billing, IReadOnlyList<InvoiceAccount> Accounts, IReadOnlyList<InvoiceView> Invoices, bool CanEdit)
{
    /// <summary>Cuántos días se pueden consultar, contando hoy.</summary>
    public const int Days = 120;

    /// <summary>Los días que se enseñan al entrar.</summary>
    public const int DefaultDays = 30;

    /// <summary>El primer día que se puede consultar.</summary>
    public static DateOnly Oldest(DateOnly today) => today.AddDays(1 - Days);

    /// <summary>Desde qué día se lee. Va un mes más atrás para que la semana y el mes del primer día salgan completos en la factura global.</summary>
    public static DateOnly LoadedFrom(DateOnly today) => Oldest(today).AddDays(-30);

    /// <summary>Solo lo de esas fechas: las cuentas por el día en que se cerraron y las facturas por el día en que se prepararon.</summary>
    public InvoiceBoard Between(DateOnly from, DateOnly to) => this with
    {
        Accounts = [.. Accounts.Where(a => a.ClosedOn >= from && a.ClosedOn <= to)],
        Guests = [.. Guests.Where(g => g.CheckOut >= from && DateOnly.FromDateTime(g.Received.On) <= to)],
        Invoices = [.. Invoices.Where(i => DateOnly.FromDateTime(i.CreatedAt) is var day && day >= from && day <= to)]
    };

    /// <summary>Las empresas que piden datos suyos.</summary>
    public IReadOnlyList<Addenda> Addendas { get; init; } = [];

    /// <summary>Quienes ya mandaron sus datos y todavía no se pueden facturar.</summary>
    public IReadOnlyList<WaitingGuest> Guests { get; init; } = [];

    /// <summary>El nombre de quienes han movido alguna factura.</summary>
    public IReadOnlyDictionary<Guid, string> People { get; init; } = new Dictionary<Guid, string>();

    /// <summary>Las notas de crédito vigentes de una factura. Mientras tenga una, no se puede cancelar.</summary>
    public IEnumerable<InvoiceView> CreditsOf(InvoiceView invoice) => Prepared.Where(i => i.Type == InvoiceType.CreditNote && i.OriginalId == invoice.Id);

    public IEnumerable<InvoiceView> Prepared => Invoices.Where(i => i.Status == InvoiceStatus.Prepared);

    /// <summary>Todos los documentos vigentes de su cuenta: hay países que la separan en varios.</summary>
    public IReadOnlyList<InvoiceView> Together(InvoiceView invoice) =>
        invoice is { Status: InvoiceStatus.Prepared, IsSuperseded: false, Account: { } account } && Prepared.Where(i => i.Account == account && !i.IsSuperseded).ToList() is { Count: > 0 } all ? all : [invoice];
}

/// <summary>Lo que se teclea para preparar una factura.</summary>
public sealed record InvoiceDraft(Guid Command, InvoiceSource Source, Guid AccountId, decimal Total, InvoiceCustomer Customer)
{
    public CardKind? Card { get; init; }
}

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
