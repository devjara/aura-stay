using AuraStay.Invoicing.Models;

namespace AuraStay.Invoicing.Countries.Mexico;

/// <summary>La forma y el método de pago del CFDI, o lo que falta para saberlos.</summary>
internal sealed record MexicoPayments(PaymentTerms? Terms, InvoiceProblem? Problem)
{
    /// <summary>
    /// Pagada por completo lleva la forma con la que se cobró más. Con saldo, la forma queda por definir y se paga en parcialidades.
    /// </summary>
    public static MexicoPayments For(InvoiceSettlement settlement)
    {
        if (settlement.Owed > 0m)
            return new(new PaymentTerms(SatCatalog.ToBeDefined, SatCatalog.Installments), null);

        var main = settlement.Payments.Where(p => p.Amount > 0m).GroupBy(p => p.Means).MaxBy(g => g.Sum(p => p.Amount))?.Key;
        return (main, settlement.Card) switch
        {
            (null, _) => Missing("PaymentMissing"),
            (PaymentMeans.Cash, _) => Paid("01"),
            (PaymentMeans.Transfer, _) => Paid("03"),
            (_, CardKind.Credit) => Paid("04"),
            (_, CardKind.Debit) => Paid("28"),
            _ => Missing("CardKindMissing")
        };
    }

    private static MexicoPayments Paid(string form) => new(new PaymentTerms(form, SatCatalog.OnePayment), null);

    private static MexicoPayments Missing(string key) => new(null, new InvoiceProblem(InvoiceField.Payment, key));
}
