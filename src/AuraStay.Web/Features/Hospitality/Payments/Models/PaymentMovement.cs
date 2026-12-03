using AuraStay.Web.Common.Domain;
using Money = AuraStay.Web.Features.Hospitality.Bookings.Models.Money;

namespace AuraStay.Web.Features.Hospitality.Payments.Models;

/// <summary>
/// Una línea del libro de movimientos: un cobro o un reembolso.
/// </summary>
/// <remarks>
/// <para>
/// Es la proyección de <c>core.Payments</c> con lo que la fila necesita ya
/// resuelto —código de reserva, huésped, unidad y quién lo registró—, para que
/// la tabla no tenga que navegar relaciones mientras pinta.
/// </para>
/// <para>
/// <b>El importe se guarda siempre positivo</b>, también en los reembolsos. El
/// signo no es un dato: es una consecuencia de
/// <see cref="PaymentType.Refund"/>, y duplicarlo en la columna daría dos
/// fuentes para lo mismo que podrían discrepar. Quien quiera el número con
/// signo usa <see cref="SignedAmount"/>.
/// </para>
/// </remarks>
public sealed record PaymentMovement
{
    public required Guid Id { get; init; }
    public required Guid BookingId { get; init; }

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

    /// <summary>El cobro que este movimiento revierte, si es un reembolso.</summary>
    public Guid? RefundsPaymentId { get; init; }

    public string? RefundReason { get; init; }

    /// <summary>
    /// El folio del pedido de servicio que se cobró con este movimiento.
    /// </summary>
    /// <remarks>
    /// Sale del vínculo de <c>ops.ServiceOrders.PaymentId</c>, no de leer
    /// <see cref="Reference"/>: la referencia es texto libre que teclea
    /// recepción, y adivinar la relación a partir de ella falla justo en los
    /// cobros en efectivo, que son los que no traen referencia.
    /// </remarks>
    public string? ServiceOrderCode { get; init; }

    /// <summary>Este cobro liquidó un servicio a la unidad, no la estancia.</summary>
    public bool IsServiceOrder => ServiceOrderCode is not null;

    /// <summary>El instante tal y como está guardado. Es el dato que no miente.</summary>
    public required DateTime PaidAtUtc { get; init; }

    /// <summary>
    /// El mismo instante en hora local, que es la que usa el corte.
    /// </summary>
    /// <remarks>
    /// Lo calcula el servicio al proyectar, en vez de ser una propiedad
    /// derivada, para que el filtro de periodo sea una función del dato y no
    /// de la zona horaria de la máquina donde corre la prueba.
    /// </remarks>
    public required DateTime PaidAtLocal { get; init; }

    // ───────────────────────── Derivados ─────────────────────────

    public bool IsRefund => Concept == PaymentType.Refund;

    /// <summary>Entró por pasarela, sin que nadie lo tecleara.</summary>
    public bool IsAutomatic => RecordedByName is null;

    /// <summary>El importe con su signo: negativo si devuelve dinero.</summary>
    public decimal SignedAmount => IsRefund ? -Amount : Amount;

    /// <summary>
    /// Cuenta como dinero movido de verdad.
    /// </summary>
    /// <remarks>
    /// Un intento fallido y uno pendiente no son dinero: el primero no llegó y
    /// el segundo aún no. Sumarlos al corte cuadraría la pantalla con una caja
    /// que no tiene ese efectivo.
    /// </remarks>
    public bool IsSettled => Status == PaymentStatus.Succeeded;

    /// <summary>
    /// Solo se reembolsa un cobro liquidado que no sea ya un reembolso.
    /// </summary>
    /// <remarks>
    /// Un pago <c>Refunded</c> queda fuera porque ya se devolvió entero; los
    /// parciales siguen en <c>Succeeded</c>, y cuánto les queda por devolver
    /// lo sabe el servicio, que es quien ve las filas enlazadas.
    /// </remarks>
    public bool CanRefund => IsSettled && !IsRefund;

    public string AmountLabel => (IsRefund ? "-" : "") + Money.FormatExact(Amount);

    public string ReferenceLabel =>
        string.IsNullOrWhiteSpace(Reference) ? "Sin referencia" : Reference;

    public string RecordedByLabel => RecordedByName ?? "Automático (webhook)";

    /// <summary>Lo que se mira al teclear en el buscador.</summary>
    public string SearchBlob =>
        $"{BookingCode} {GuestName} {UnitName} {Reference} {ProviderEventId}";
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

    /// <summary>Nunca negativo: un cobro de más es un error, no un saldo.</summary>
    public decimal Balance => Math.Max(0m, Total - Paid);

    public string TotalLabel => Money.FormatExact(Total);
    public string PaidLabel => Money.FormatExact(Paid);
    public string BalanceLabel => Money.FormatExact(Balance);

    /// <summary>Lo que se lee en el desplegable sin tener que abrir la reserva.</summary>
    public string OptionLabel => $"{Code} · {GuestName} · saldo {BalanceLabel}";
}

/// <summary>Etiquetas, iconos y colores de los enums de pago.</summary>
/// <remarks>
/// Viven aquí y no en <c>Common.Domain</c> por lo mismo que las de unidades:
/// el dominio dice qué estados existen, y cómo se llaman y de qué color salen
/// es una decisión de esta pantalla.
/// </remarks>
public static class PaymentText
{
    // ───────────────────────── Proveedor ─────────────────────────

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
    /// <remarks>
    /// Es la partición que mide el KPI de mezcla, y la decide el proveedor y
    /// no <c>RecordedByName</c>: un reembolso de Stripe lo dispara una persona
    /// desde esta pantalla, pero el dinero sigue viajando por la pasarela y en
    /// el corte pertenece a ese lado.
    /// </remarks>
    public static bool IsGateway(this PaymentProvider provider) =>
        provider is PaymentProvider.Stripe or PaymentProvider.MercadoPago;

    /// <summary>
    /// Los tres canales que recepción puede teclear.
    /// </summary>
    /// <remarks>
    /// Un cobro de pasarela no se registra a mano: lo escribe el webhook con
    /// su <c>ProviderEventId</c>, que es lo que da idempotencia. Tecleado
    /// desde aquí entraría sin ese id y la pasarela lo volvería a insertar al
    /// llegar su evento, cobrando dos veces en el corte.
    /// </remarks>
    public static readonly PaymentProvider[] DeskProviders =
    [
        PaymentProvider.Cash,
        PaymentProvider.Transfer,
        PaymentProvider.PosTerminal
    ];

    // ───────────────────────── Concepto ─────────────────────────

    public static string Label(this PaymentType concept) => concept switch
    {
        PaymentType.Deposit => "Anticipo",
        PaymentType.Balance => "Saldo",
        PaymentType.Full => "Pago total",
        PaymentType.Refund => "Reembolso",
        _ => concept.ToString()
    };

    /// <summary>Los que se pueden elegir al cobrar. «Reembolso» no se teclea.</summary>
    public static readonly PaymentType[] DeskConcepts =
    [
        PaymentType.Deposit,
        PaymentType.Balance,
        PaymentType.Full
    ];

    // ───────────────────────── Estado ─────────────────────────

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
