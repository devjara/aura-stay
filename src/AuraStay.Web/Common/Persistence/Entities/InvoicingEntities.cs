using AuraStay.Invoicing.Models;
using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;

/// <summary>Los datos fiscales del negocio. El sello cifrado va aparte, en <see cref="PropertySeal"/>.</summary>
public class PropertyBilling
{
    public Guid PropertyId { get; set; }

    /// <summary>ISO-2 del país donde factura.</summary>
    public string Country { get; set; } = "MX";

    public string TaxId { get; set; } = "";
    public string LegalName { get; set; } = "";
    public string Regime { get; set; } = "";
    public string PostalCode { get; set; } = "";
    public BusinessSales Sells { get; set; }

    /// <summary>El negocio presentó al SAT el aviso que pide la tasa de la frontera.</summary>
    public bool BorderNotice { get; set; }

    /// <summary>La ley y el artículo de donde sale su impuesto de hospedaje.</summary>
    public string? LodgingTaxLaw { get; set; }

    public EventInvoicing Events { get; set; }
    public InvoicePeriod GlobalPeriod { get; set; } = InvoicePeriod.Month;

    /// <summary>De quién es el sello cargado. <c>null</c> si no hay ninguno.</summary>
    public string? SealTaxId { get; set; }

    public string? SealSerial { get; set; }
    public DateTime? SealExpiresAtUtc { get; set; }
    public DateTime? SealCheckedAtUtc { get; set; }
    public Guid? SealCheckedByUserId { get; set; }

    /// <summary>Cómo quiere el negocio su propio PDF. <c>null</c> si no lo ha pedido.</summary>
    public string? PdfRequestNotes { get; set; }

    public DateTime? PdfRequestedAtUtc { get; set; }
    public Guid? PdfRequestedByUserId { get; set; }
    public Guid? UpdatedByUserId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Una plataforma por la que vende el negocio, y cómo le paga. Sin fila, no la usa.</summary>
public class PropertyPlatform
{
    public Guid PropertyId { get; set; }

    /// <summary>El canal de las reservas que llegan por ella.</summary>
    public BookingSource Source { get; set; }

    public PlatformCollection Collection { get; set; }

    /// <summary>La plataforma paga al estado el impuesto de hospedaje.</summary>
    public bool PaysLodgingTax { get; set; }
}

/// <summary>
/// Una factura tal como quedó: guarda sus datos e importes, y no cambia aunque cambien la cuenta o el negocio.
/// </summary>
public class Invoice
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    public InvoiceType Type { get; set; }

    /// <summary>La estancia que factura.</summary>
    public Guid? BookingId { get; set; }

    /// <summary>La cuenta de mesa que factura.</summary>
    public Guid? TableCheckId { get; set; }

    /// <summary>El evento privado que factura.</summary>
    public Guid? InquiryId { get; set; }

    /// <summary>El pago del evento que factura, o el reembolso de una nota de crédito.</summary>
    public Guid? PaymentId { get; set; }

    /// <summary>La factura que sustituye o de la que resta.</summary>
    public Guid? OriginalInvoiceId { get; set; }

    /// <summary>El periodo que junta una factura global.</summary>
    public InvoicePeriod? Period { get; set; }

    public DateOnly? PeriodFrom { get; set; }
    public DateOnly? PeriodTo { get; set; }

    public InvoiceStatus Status { get; set; }

    /// <summary>Quién aparece como cliente en la cuenta.</summary>
    public string AccountName { get; set; } = "";

    /// <summary>De dónde sale, ej. «Reserva AUR-2026-0042 · Cabaña Dunas».</summary>
    public string AccountLabel { get; set; } = "";

    public string Country { get; set; } = "";

    /// <summary>Qué documento es de los que salieron de la cuenta, desde 1.</summary>
    public int Part { get; set; } = 1;

    /// <summary>Ej. <c>CFDI 4.0</c>.</summary>
    public string DocumentName { get; set; } = "";

    public string IssuerTaxId { get; set; } = "";
    public string IssuerName { get; set; } = "";
    public string IssuerRegime { get; set; } = "";
    public string IssuerPostalCode { get; set; } = "";

    public PartyKind CustomerKind { get; set; }
    public string CustomerTaxId { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string CustomerRegime { get; set; } = "";
    public string CustomerUse { get; set; } = "";
    public string CustomerPostalCode { get; set; } = "";

    /// <summary>ISO-2 del país donde vive, solo si no es el del negocio.</summary>
    public string? ForeignCountry { get; set; }

    public string? ForeignTaxId { get; set; }

    public string Currency { get; set; } = "MXN";
    public decimal NetAmount { get; set; }
    public decimal VatAmount { get; set; }
    public decimal LodgingTaxAmount { get; set; }
    public decimal TotalAmount { get; set; }

    public Guid? CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid? DiscardedByUserId { get; set; }
    public DateTime? DiscardedAtUtc { get; set; }
    public CancelReason? CancelReason { get; set; }
    public Guid? CancelledByUserId { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    /// <summary>Otra factura ya ocupa su lugar, aunque todavía no se confirme su cancelación.</summary>
    public bool IsSuperseded { get; set; }

    /// <summary>La clave de la forma de pago. Vacía si el país no la pide.</summary>
    public string PaymentForm { get; set; } = "";

    /// <summary>La clave del método de pago, ej. <c>PUE</c>.</summary>
    public string PaymentMethod { get; set; } = "";

    /// <summary>Lo que se contestó sobre la tarjeta.</summary>
    public CardKind? PaymentCard { get; set; }

    /// <summary>Los datos que pidió la empresa, tal como quedaron.</summary>
    public List<InvoiceExtra> Extras { get; set; } = [];

    public ICollection<InvoiceLineRow> Lines { get; set; } = [];
}

/// <summary>Los datos fiscales que un cliente mandó para una cuenta, o el enlace con que se le pidieron.</summary>
public class InvoiceCustomerData
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid? BookingId { get; set; }
    public Guid? TableCheckId { get; set; }
    public Guid? InquiryId { get; set; }

    /// <summary>El pago del evento, si se factura pago por pago.</summary>
    public Guid? PaymentId { get; set; }

    /// <summary>La parte secreta del enlace. <c>null</c> si no hay o se anuló.</summary>
    public string? LinkToken { get; set; }

    public InvoiceLinkChannel? LinkChannel { get; set; }
    public DateTime? LinkSentAtUtc { get; set; }
    public DateTime? LinkExpiresAtUtc { get; set; }
    public Guid? LinkSentByUserId { get; set; }

    /// <summary>Lo que se enseña de la cuenta: la cabaña, el restaurante o el evento.</summary>
    public string Place { get; set; } = "";

    public DateOnly? StartsOn { get; set; }
    public DateOnly EndsOn { get; set; }

    /// <summary>El total de la cuenta al mandar el enlace.</summary>
    public decimal? TotalAmount { get; set; }

    public string Currency { get; set; } = "MXN";

    public PartyKind CustomerKind { get; set; }

    /// <summary>ISO-2 del país donde vive el cliente.</summary>
    public string Residence { get; set; } = "";

    public string TaxId { get; set; } = "";
    public string Name { get; set; } = "";
    public string Regime { get; set; } = "";
    public string PostalCode { get; set; } = "";

    /// <summary>A dónde quiere que le llegue la factura.</summary>
    public string Email { get; set; } = "";

    /// <summary>Cuándo mandó sus datos. <c>null</c> mientras se esperan.</summary>
    public DateTime? ReceivedAtUtc { get; set; }

    public InvoiceDataOrigin? Origin { get; set; }
}

/// <summary>Una empresa que pide datos suyos en la factura (adenda).</summary>
public class InvoiceAddenda
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string TaxId { get; set; } = "";
    public string Name { get; set; } = "";
    public List<InvoiceExtra> Fields { get; set; } = [];
    public Guid? UpdatedByUserId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>Un dato de la adenda. Sin valor, se pregunta en cada factura.</summary>
public class InvoiceExtra
{
    public string Label { get; set; } = "";
    public string? Value { get; set; }
}

/// <summary>Un renglón de la factura, ya separado en base e impuestos.</summary>
public class InvoiceLineRow
{
    public Guid InvoiceId { get; set; }
    public int Position { get; set; }
    public ChargeKind Kind { get; set; }
    public string Description { get; set; } = "";
    public decimal NetAmount { get; set; }
    public List<InvoiceLineTax> Taxes { get; set; } = [];

    /// <summary>De qué venta es el renglón. Solo en la factura global.</summary>
    public Guid? BookingId { get; set; }

    public Guid? TableCheckId { get; set; }
    public Guid? InquiryId { get; set; }
    public Guid? PaymentId { get; set; }
    public string? AccountName { get; set; }
    public string? AccountLabel { get; set; }

    public Invoice? Invoice { get; set; }
}

/// <summary>Un impuesto de un renglón, con la tasa que se aplicó ese día.</summary>
public class InvoiceLineTax
{
    public TaxKind Kind { get; set; }

    /// <summary>En por ciento, ej. <c>16</c>.</summary>
    public decimal Rate { get; set; }

    public decimal BaseAmount { get; set; }
    public decimal Amount { get; set; }
}
