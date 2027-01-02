using AuraStay.Invoicing;
using AuraStay.Invoicing.Models;
using AuraStay.Web.Features.Invoicing.Stamping.Models;

namespace AuraStay.Web.Features.Invoicing.Invoices.Models;

/// <summary>Cómo se dice por qué se cancela una factura.</summary>
public static class InvoiceStates
{
    public static string ReasonOf(InvoiceView invoice) => invoice.Cancellations is [.., var last] ? ReasonOf(last) : ReasonOf(invoice.CancelReason);

    /// <summary>Con una que ocupa su lugar y sin ser sustitución, era de otro cliente.</summary>
    public static string ReasonOf(CancelView asked) => asked is { Reason: CancelReason.Duplicate, ReplacementId: not null } ? InvoicingTexts.Get("UiReasonOther") : ReasonOf(asked.Reason);

    private static string ReasonOf(CancelReason? reason) => InvoicingTexts.Get(reason switch
    {
        CancelReason.Replaced => "UiReasonReplaced", CancelReason.Duplicate => "UiReasonDuplicate", CancelReason.NotDone => "UiReasonNotDone", _ => "UiReasonSplit"
    });
}
