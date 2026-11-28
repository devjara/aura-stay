using AuraStay.Web.Common.Domain;
using Money = AuraStay.Web.Features.Hospitality.Bookings.Models.Money;

namespace AuraStay.Web.Features.Hospitality.Payments.Models;

/// <summary>Ventana de tiempo del corte.</summary>
public enum PaymentPeriod
{
    Today,
    Last7Days,
    ThisMonth,
    All
}

public static class PaymentPeriodText
{
    public static string Label(this PaymentPeriod period) => period switch
    {
        PaymentPeriod.Today => "Hoy",
        PaymentPeriod.Last7Days => "Últimos 7 días",
        PaymentPeriod.ThisMonth => "Este mes",
        PaymentPeriod.All => "Todo",
        _ => period.ToString()
    };

    /// <summary>
    /// Nombre del periodo para el fichero del corte.
    /// </summary>
    /// <remarks>
    /// Sin acentos ni espacios a propósito: acaba en el nombre de un fichero
    /// que se adjunta por correo, y un "ultimos-7-dias" con tilde viaja mal
    /// por sistemas que todavía no hablan UTF-8.
    /// </remarks>
    public static string Slug(this PaymentPeriod period) => period switch
    {
        PaymentPeriod.Today => "hoy",
        PaymentPeriod.Last7Days => "ultimos-7-dias",
        PaymentPeriod.ThisMonth => "este-mes",
        PaymentPeriod.All => "historico",
        _ => period.ToString().ToLowerInvariant()
    };

    /// <summary>
    /// El primer día que entra en el periodo. <c>null</c> = sin límite.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Recibe el día de hoy en vez de leer el reloj para que el filtro sea una
    /// función pura: un corte que dependiera de <c>DateTime.Today</c> por
    /// dentro no se podría probar sin viajar en el tiempo.
    /// </para>
    /// <para>
    /// «Últimos 7 días» incluye hoy, así que arranca seis días atrás. Siete
    /// días completos contando el de hoy es lo que entiende quien pide una
    /// semana; empezar siete atrás daría ocho.
    /// </para>
    /// </remarks>
    public static DateOnly? From(this PaymentPeriod period, DateOnly today) => period switch
    {
        PaymentPeriod.Today => today,
        PaymentPeriod.Last7Days => today.AddDays(-6),
        PaymentPeriod.ThisMonth => new DateOnly(today.Year, today.Month, 1),
        _ => null
    };

    /// <summary>
    /// Último día incluido. Siempre hoy: el corte nunca mira al futuro.
    /// </summary>
    /// <remarks>
    /// <c>null</c> solo en «Todo», donde sí entran los cobros con fecha
    /// posterior a hoy —un anticipo puede registrarse con fecha pactada— y
    /// esconderlos los haría desaparecer de todas las vistas a la vez.
    /// </remarks>
    public static DateOnly? To(this PaymentPeriod period, DateOnly today) =>
        period == PaymentPeriod.All ? null : today;
}

/// <summary>
/// Los cinco criterios de la barra de filtros.
/// </summary>
/// <remarks>
/// Vive en el modelo y no en el servicio por lo mismo que el de unidades: la
/// página necesita preguntar si un movimiento recién registrado entra en el
/// filtro para avisar cuando no se va a ver.
/// </remarks>
public sealed record PaymentFilter
{
    public string? Search { get; init; }

    /// <summary>
    /// Arranca en el mes en curso.
    /// </summary>
    /// <remarks>
    /// Un libro de cobros que abriera en «Todo» daría un total histórico donde
    /// se espera el del periodo, y es el número que alguien copiaría al cuadre
    /// sin mirar el desplegable.
    /// </remarks>
    public PaymentPeriod Period { get; init; } = PaymentPeriod.ThisMonth;

    /// <summary><c>null</c> = todos los métodos.</summary>
    public PaymentProvider? Provider { get; init; }

    /// <summary><c>null</c> = todos los conceptos.</summary>
    public PaymentType? Concept { get; init; }

    /// <summary><c>null</c> = todos los estados.</summary>
    public PaymentStatus? Status { get; init; }

    /// <summary>Hay algo que limpiar.</summary>
    /// <remarks>
    /// El periodo por defecto no cuenta: si contara, el botón de limpiar
    /// saldría siempre y pulsarlo no cambiaría nada.
    /// </remarks>
    public bool HasAnyFilter =>
        !string.IsNullOrWhiteSpace(Search)
        || Period != PaymentPeriod.ThisMonth
        || Provider is not null
        || Concept is not null
        || Status is not null;

    public bool Matches(PaymentMovement movement, DateOnly today) =>
        MatchesExceptProvider(movement, today)
        && (Provider is null || movement.Provider == Provider);

    /// <summary>
    /// Todo menos el método.
    /// </summary>
    /// <remarks>
    /// <b>Es lo que usa la tira del corte por método.</b> Esa tira <i>es</i> el
    /// desglose por canal: si obedeciera al filtro de método, elegir «Stripe»
    /// dejaría sus otros cuatro bloques en cero y la tira perdería justo lo
    /// que sirve, que es comparar canales. Se comporta como una faceta: filtra
    /// por periodo, concepto, estado y búsqueda, y deja el método abierto.
    /// </remarks>
    public bool MatchesExceptProvider(PaymentMovement movement, DateOnly today)
    {
        var day = DateOnly.FromDateTime(movement.PaidAtLocal);

        if (Period.From(today) is { } from && day < from)
            return false;

        if (Period.To(today) is { } to && day > to)
            return false;

        if (Concept is not null && movement.Concept != Concept)
            return false;

        if (Status is not null && movement.Status != Status)
            return false;

        if (!string.IsNullOrWhiteSpace(Search)
            && !movement.SearchBlob.Contains(Search.Trim(), StringComparison.OrdinalIgnoreCase))
            return false;

        return true;
    }
}

/// <summary>
/// Lo cobrado por un canal en el periodo, para el corte de caja.
/// </summary>
/// <remarks>
/// El importe es <b>neto</b>: lo cobrado menos lo devuelto por ese mismo
/// canal. Un reembolso en efectivo sale del cajón de verdad, así que restarlo
/// es lo que hace que la tira cuadre con el dinero que hay dentro.
/// </remarks>
public readonly record struct MethodCut(PaymentProvider Provider, decimal Net, int Count)
{
    public string Label => Provider.Label();
    public string Icon => Provider.Icon();
    public string NetLabel => Money.Format(Net);

    public string CountLabel => Count == 1 ? "1 movimiento" : $"{Count:N0} movimientos";
}

/// <summary>
/// Los cuatro indicadores de la tira superior.
/// </summary>
/// <remarks>
/// <para>
/// <b>Al revés que en Unidades, aquí los KPIs sí siguen al filtro.</b> En el
/// inventario un indicador que cambiara al teclear sería un recuento de la
/// tabla; en un libro de cobros el periodo <i>es</i> la pregunta: «cuánto
/// entró este mes» no se responde con el histórico.
/// </para>
/// <para>
/// La excepción es <see cref="Outstanding"/>, que no puede seguirlo: el saldo
/// por cobrar sale de las reservas y no de los pagos, y filtrar movimientos
/// por «Stripe» no dice nada sobre lo que el hotel tiene pendiente. Se pasa
/// aparte y la tarjeta lo advierte.
/// </para>
/// </remarks>
public readonly record struct PaymentKpis(
    decimal GrossCollected,
    decimal Refunded,
    decimal GatewayNet,
    decimal DeskNet,
    int FailedCount,
    decimal PendingAmount,
    int PendingCount,
    decimal Outstanding)
{
    public static readonly PaymentKpis Empty = new(0m, 0m, 0m, 0m, 0, 0m, 0, 0m);

    /// <summary>
    /// Calcula la tira sobre los movimientos que el filtro deja ver.
    /// </summary>
    /// <param name="shown">Lo que está en la tabla.</param>
    /// <param name="outstanding">
    /// Saldo vivo de las reservas. Llega de fuera porque no se puede deducir
    /// de una lista de pagos.
    /// </param>
    public static PaymentKpis From(IReadOnlyList<PaymentMovement> shown, decimal outstanding)
    {
        var settled = shown.Where(m => m.IsSettled).ToList();

        var charges = settled.Where(m => !m.IsRefund).ToList();
        var refunds = settled.Where(m => m.IsRefund).ToList();

        // Neto por lado: un reembolso devuelto por Stripe resta del lado
        // pasarela, no del de recepción, aunque lo dispare un recepcionista.
        decimal NetOf(Func<PaymentProvider, bool> side) =>
            charges.Where(m => side(m.Provider)).Sum(m => m.Amount)
            - refunds.Where(m => side(m.Provider)).Sum(m => m.Amount);

        var pending = shown.Where(m => m.Status == PaymentStatus.Pending).ToList();

        return new PaymentKpis(
            GrossCollected: charges.Sum(m => m.Amount),
            Refunded: refunds.Sum(m => m.Amount),
            GatewayNet: NetOf(p => p.IsGateway()),
            DeskNet: NetOf(p => !p.IsGateway()),
            FailedCount: shown.Count(m => m.Status == PaymentStatus.Failed),
            PendingAmount: pending.Sum(m => m.Amount),
            PendingCount: pending.Count,
            Outstanding: outstanding);
    }

    /// <summary>Lo que de verdad entró: cobros menos devoluciones.</summary>
    public decimal NetCollected => GrossCollected - Refunded;

    /// <summary>Base de la mezcla. Puede ser cero, y puede ser negativa.</summary>
    private decimal MixBase => GatewayNet + DeskNet;

    /// <summary>
    /// Hay mezcla que repartir.
    /// </summary>
    /// <remarks>
    /// Se exige base positiva y no solo distinta de cero: un periodo donde se
    /// devolvió más de lo que entró da una base negativa, y un porcentaje
    /// sobre ella saldría invertido —el lado que más devolvió parecería el que
    /// más cobró—.
    /// </remarks>
    public bool HasMix => MixBase > 0m && GatewayNet >= 0m && DeskNet >= 0m;

    public int GatewayPct => HasMix ? (int)Math.Round(GatewayNet / MixBase * 100m) : 0;

    /// <summary>El resto, para que los dos sumen cien exactos.</summary>
    public int DeskPct => HasMix ? 100 - GatewayPct : 0;

    public string MixLabel => HasMix
        ? $"{GatewayPct}% Pasarela · {DeskPct}% Recepción"
        : "—";

    public bool HasTrouble => Refunded > 0m || FailedCount > 0;
}
