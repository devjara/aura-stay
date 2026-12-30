using AuraStay.Web.Common.Domain;
using Money = AuraStay.Web.Features.Hospitality.Bookings.Models.Money;

namespace AuraStay.Web.Features.Hospitality.Payments.Models;

/// <summary>De dónde sale el dinero de un movimiento.</summary>
public enum PaymentSource
{
    Stay,
    RestaurantExternal,
    RestaurantGuest,
    Event
}

/// <summary>
/// Una línea del libro de movimientos: un cobro o un reembolso.
/// </summary>
public sealed record PaymentMovement
{
    public required Guid Id { get; init; }
    /// <summary>La reserva de hospedaje. <c>null</c> en los cobros de mesas y eventos.</summary>
    public Guid? BookingId { get; init; }

    public PaymentSource Source { get; init; }

    /// <summary>La mesa que se cobró, para abrir su cuenta.</summary>
    public Guid? TableId { get; init; }

    /// <summary>Qué parte de la mesa pagó: «Mesa completa», «Silla 2», «Grupo A».</summary>
    public string? CheckLabel { get; init; }

    public bool IsRestaurant => Source is PaymentSource.RestaurantExternal or PaymentSource.RestaurantGuest;

    /// <summary>La propina es del personal: pasa por la caja, pero no es ingreso.</summary>
    public bool IsTip => Concept == PaymentType.Tip;

    /// <summary>El código de la reserva, el folio de la cuenta de la mesa o el nombre del evento.</summary>
    public required string BookingCode { get; init; }
    public required string GuestName { get; init; }
    public required string UnitName { get; init; }

    public required PaymentProvider Provider { get; init; }
    public required PaymentType Concept { get; init; }
    public required PaymentStatus Status { get; init; }

    /// <summary>Importe en positivo, incluso si es un reembolso.</summary>
    public required decimal Amount { get; init; }

    public string Currency { get; init; } = "MXN";

    /// <summary>Referencia del proveedor o folio de recepción.</summary>
    public string? Reference { get; init; }

    /// <summary>Id del evento del webhook. Solo lo traen los cobros en línea.</summary>
    public string? ProviderEventId { get; init; }

    /// <summary>Nombre del recepcionista. <c>null</c> = lo registró un webhook.</summary>
    public string? RecordedByName { get; init; }

    /// <summary>Quien autorizó el reembolso con su PIN. <c>null</c> en cobros y en reembolsos anteriores a la autorización.</summary>
    public string? ApprovedByName { get; init; }

    /// <summary>El cobro que este movimiento revierte, si es un reembolso.</summary>
    public Guid? RefundsPaymentId { get; init; }

    public string? RefundReason { get; init; }

    /// <summary>
    /// El folio del pedido de servicio que se cobró con este movimiento.
    /// </summary>
    public string? ServiceOrderCode { get; init; }

    /// <summary>Este cobro liquidó un servicio a la unidad, no la estancia.</summary>
    public bool IsServiceOrder => ServiceOrderCode is not null;

    /// <summary>El instante tal y como está guardado. Es el dato que no miente.</summary>
    public required DateTime PaidAtUtc { get; init; }

    /// <summary>
    /// El mismo instante en hora local, que es la que usa el corte.
    /// </summary>
    public required DateTime PaidAtLocal { get; init; }

    public bool IsRefund => Concept == PaymentType.Refund;

    /// <summary>Entró por pasarela, sin que nadie lo tecleara.</summary>
    public bool IsAutomatic => RecordedByName is null;

    /// <summary>El importe con su signo: negativo si devuelve dinero.</summary>
    public decimal SignedAmount => IsRefund ? -Amount : Amount;

    /// <summary>
    /// Cuenta como dinero movido de verdad.
    /// </summary>
    public bool IsSettled => Status == PaymentStatus.Succeeded;

    /// <summary>
    /// El dinero se movió. Un cobro devuelto entero sí entró: lo resta su reembolso, igual que en el corte de caja.
    /// </summary>
    public bool MovedMoney => Status is PaymentStatus.Succeeded or PaymentStatus.Refunded;

    /// <summary>
    /// Solo se reembolsa un cobro liquidado que no sea ya un reembolso, de una reserva o de una mesa. Los de eventos se devuelven en Solicitudes, y la propina es del personal.
    /// </summary>
    public bool CanRefund => IsSettled && !IsRefund && !IsTip && Source != PaymentSource.Event;

    public string AmountLabel => (IsRefund ? "-" : "") + Money.FormatExact(Amount);

    public string ReferenceLabel =>
        string.IsNullOrWhiteSpace(Reference) ? "Sin referencia" : Reference;

    public string RecordedByLabel => RecordedByName ?? "Automático (webhook)";

    /// <summary>Lo que se mira al teclear en el buscador.</summary>
    public string SearchBlob =>
        $"{BookingCode} {GuestName} {UnitName} {Reference} {ProviderEventId}";
}

/// <summary>El cobro que se va a devolver y de quién es: una reserva, una mesa o un evento privado.</summary>
public sealed record RefundTarget(Guid PaymentId, decimal Amount, string Currency, PaymentProvider Provider, string OwnerKind, string Owner,
    string OwnerPhrase)
{
    public static RefundTarget Of(PaymentMovement m) =>
        new(m.Id, m.Amount, m.Currency, m.Provider, m.Source.OwnerLabel(), $"{m.BookingCode} · {m.GuestName}",
            m.IsRestaurant ? "la cuenta de la mesa" : "la reserva");
}

/// <summary>Una reserva con saldo, para el selector del alta de cobro.</summary>
public sealed record PayableBooking
{
    public required Guid Id { get; init; }
    public required string Code { get; init; }
    public required string GuestName { get; init; }
    public required string UnitName { get; init; }
    public required decimal Total { get; init; }
    public required decimal Paid { get; init; }

    /// <summary>El día en que se hizo la reserva: antes de él no pudo haber un cobro.</summary>
    public DateOnly? BookedOn { get; init; }

    /// <summary>Nunca negativo: un cobro de más es un error, no un saldo.</summary>
    public decimal Balance => Math.Max(0m, Total - Paid);

    public string TotalLabel => Money.FormatExact(Total);
    public string PaidLabel => Money.FormatExact(Paid);
    public string BalanceLabel => Money.FormatExact(Balance);

    /// <summary>Lo que se lee en el desplegable sin tener que abrir la reserva.</summary>
    public string OptionLabel => $"{Code} · {GuestName} · saldo {BalanceLabel}";
}

/// <summary>Etiquetas, iconos y colores de los enums de pago.</summary>
public static class PaymentText
{
    public static string Label(this PaymentSource source) => source switch
    {
        PaymentSource.Stay => "Hospedaje",
        PaymentSource.RestaurantExternal => "Restaurante · externos",
        PaymentSource.RestaurantGuest => "Restaurante · hospedados",
        PaymentSource.Event => "Eventos",
        _ => source.ToString()
    };

    /// <summary>De quién es un movimiento, en singular; <c>null</c> en los de hospedaje, que es lo habitual.</summary>
    public static string? Tag(this PaymentSource source) => source switch
    {
        PaymentSource.RestaurantExternal => "Restaurante · externo",
        PaymentSource.RestaurantGuest => "Restaurante · hospedado",
        PaymentSource.Event => "Evento",
        _ => null
    };

    /// <summary>Cómo se llama lo que se cobró en el recibo.</summary>
    public static string OwnerLabel(this PaymentSource source) => source switch
    {
        PaymentSource.Stay => "Reserva",
        PaymentSource.Event => "Evento",
        _ => "Cuenta"
    };

    public static string Label(this PaymentProvider provider) => provider switch
    {
        PaymentProvider.Stripe => "Stripe",
        PaymentProvider.MercadoPago => "Mercado Pago",
        PaymentProvider.Transfer => "Transferencia",
        PaymentProvider.PosTerminal => "Terminal POS",
        PaymentProvider.Cash => "Efectivo",
        _ => provider.ToString()
    };

    public static string Icon(this PaymentProvider provider) => provider switch
    {
        PaymentProvider.Stripe => "ti ti-brand-stripe",
        PaymentProvider.MercadoPago => "ti ti-wallet",
        PaymentProvider.Transfer => "ti ti-building-bank",
        PaymentProvider.PosTerminal => "ti ti-device-ipad-horizontal",
        PaymentProvider.Cash => "ti ti-cash",
        _ => "ti ti-credit-card"
    };

    public static string BadgeClass(this PaymentProvider provider) => provider switch
    {
        PaymentProvider.Stripe => "bg-primary-transparent",
        PaymentProvider.MercadoPago => "bg-info-transparent",
        PaymentProvider.Transfer => "bg-secondary-transparent",
        PaymentProvider.PosTerminal => "bg-purple-transparent",
        PaymentProvider.Cash => "bg-success-transparent",
        _ => "bg-light text-muted"
    };

    /// <summary>
    /// Entró por pasarela, sin nadie delante.
    /// </summary>
    public static bool IsGateway(this PaymentProvider provider) =>
        provider is PaymentProvider.Stripe or PaymentProvider.MercadoPago;

    /// <summary>
    /// Los tres canales que recepción puede teclear.
    /// </summary>
    public static readonly PaymentProvider[] DeskProviders =
    [
        PaymentProvider.Cash,
        PaymentProvider.Transfer,
        PaymentProvider.PosTerminal
    ];

    public static string Label(this PaymentType concept) => concept switch
    {
        PaymentType.Deposit => "Anticipo",
        PaymentType.Balance => "Saldo",
        PaymentType.Full => "Pago total",
        PaymentType.Refund => "Reembolso",
        PaymentType.Tip => "Propina",
        _ => concept.ToString()
    };

    /// <summary>Los que se pueden elegir al cobrar. «Reembolso» no se teclea.</summary>
    public static readonly PaymentType[] DeskConcepts =
    [
        PaymentType.Deposit,
        PaymentType.Balance,
        PaymentType.Full
    ];

    public static string Label(this PaymentStatus status) => status switch
    {
        PaymentStatus.Succeeded => "Exitoso",
        PaymentStatus.Pending => "Pendiente",
        PaymentStatus.Failed => "Fallido",
        PaymentStatus.Refunded => "Reembolsado",
        _ => status.ToString()
    };

    public static string BadgeClass(this PaymentStatus status) => status switch
    {
        PaymentStatus.Succeeded => "bg-success-transparent",
        PaymentStatus.Pending => "bg-warning-transparent",
        PaymentStatus.Failed => "bg-danger-transparent",
        PaymentStatus.Refunded => "bg-purple-transparent",
        _ => "bg-light text-muted"
    };

    public static string Icon(this PaymentStatus status) => status switch
    {
        PaymentStatus.Succeeded => "ti ti-circle-check",
        PaymentStatus.Pending => "ti ti-clock",
        PaymentStatus.Failed => "ti ti-alert-circle",
        PaymentStatus.Refunded => "ti ti-arrow-back-up",
        _ => "ti ti-point"
    };
}
