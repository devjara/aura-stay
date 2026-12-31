namespace AuraStay.Invoicing.Models;

/// <summary>Con qué se pagó.</summary>
public enum PaymentMeans { Cash, Transfer, Card }

/// <summary>Lo que el cobro no guarda de una tarjeta y algunos países piden.</summary>
public enum CardKind { Credit, Debit }

/// <summary>Un cobro de la cuenta, ya sin lo que se devolvió.</summary>
public sealed record InvoicePayment(PaymentMeans Means, decimal Amount);

/// <summary>Cómo se ha pagado una cuenta.</summary>
public sealed record InvoiceSettlement(IReadOnlyList<InvoicePayment> Payments)
{
    public static readonly InvoiceSettlement Empty = new([]);

    /// <summary>Lo que falta por pagar.</summary>
    public decimal Owed { get; init; }

    /// <summary>Lo que se contestó sobre la tarjeta.</summary>
    public CardKind? Card { get; init; }
}

/// <summary>Las claves oficiales de la forma y el método de pago.</summary>
public sealed record PaymentTerms(string Form, string Method);
