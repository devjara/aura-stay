using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// Lo que la pantalla de Reservaciones necesita de su almacén.
/// </summary>
/// <remarks>
/// <para>
/// Existe para que la vista no sepa si detrás hay una lista en memoria o SQL
/// Server. Lo implementan <see cref="BookingMockService"/>, que sigue
/// sirviendo de generador de la semilla y de origen de Disponibilidad y
/// Reglas de tarifa, y <see cref="BookingService"/>, que es el que consume
/// <c>Reservaciones</c> desde que hay base de datos.
/// </para>
/// <para>
/// <b>Todo es asíncrono, incluidos los catálogos.</b> En el mock las unidades
/// y los extras eran propiedades: ya estaban construidos en memoria. Leyéndolos
/// de la base son dos consultas, y una propiedad que abre una conexión por
/// dentro es exactamente la forma de bloquear el hilo del circuito. Por eso
/// cambian de forma aunque al mock le sobre.
/// </para>
/// <para>
/// <b><see cref="CalculateKpisAsync"/> recibe el conjunto ya filtrado y
/// además consulta.</b> Tres de los cuatro indicadores se calculan sobre lo
/// que la pantalla tiene delante; «Check-ins hoy» mira siempre el día de hoy
/// aunque se esté filtrando otro rango, porque recepción necesita ese número
/// igual. Ese es el que necesita la base.
/// </para>
/// </remarks>
public interface IBookingStore
{
    /// <summary>Hoy, aislado para poder fijarlo en tests.</summary>
    DateOnly Today { get; }

    /// <summary>Unidades vendibles, para el filtro y el alta.</summary>
    Task<IReadOnlyList<Unit>> GetUnitsAsync(CancellationToken ct = default);

    /// <summary>Catálogo de servicios extra, con cantidad 1 como plantilla.</summary>
    Task<IReadOnlyList<BookingAddon>> GetAddonsAsync(CancellationToken ct = default);

    /// <summary>
    /// Horario estándar de la casa: lo que el modal propone cuando nadie pacta
    /// otra cosa, y lo que resuelve la hora de las reservas que no la guardan.
    /// </summary>
    Task<StayTimes> GetStayTimesAsync(CancellationToken ct = default);

    /// <summary>
    /// Anticipo sugerido de la propiedad, en tanto por uno (<c>0.30</c>).
    /// </summary>
    /// <remarks>
    /// Está en el contrato por lo mismo que el horario: es un ajuste de la
    /// propiedad que el modal de alta necesita y que no debe adivinar. Lo
    /// adivinaba —llevaba un <c>0.3m</c> escrito a mano— y coincidía con el
    /// <c>30.00</c> de la base por casualidad, no porque nada lo atara.
    /// </remarks>
    Task<decimal> GetDepositRateAsync(CancellationToken ct = default);

    /// <summary>
    /// Si la propiedad ofrece concierge por WhatsApp.
    /// </summary>
    /// <remarks>
    /// Era un <c>const true</c> en Reservaciones y en Disponibilidad, a la
    /// espera del módulo CMS. La columna existe desde la migración inicial y
    /// ahora hay una pantalla que la escribe, así que ya no espera a nada.
    /// </remarks>
    Task<bool> GetWhatsAppEnabledAsync(CancellationToken ct = default);

    /// <summary>
    /// Los cupones que se pueden aplicar <b>hoy</b>: activos, en vigencia, con
    /// usos disponibles y de porcentaje.
    /// </summary>
    /// <remarks>
    /// Filtrar aquí y no en la vista es lo que impide que el modal acepte un
    /// cupón que el alta va a rechazar. La vigencia y el contador de usos solo
    /// los ve el store.
    /// </remarks>
    Task<IReadOnlyList<Coupon>> GetCouponsAsync(CancellationToken ct = default);

    Task<IReadOnlyList<Booking>> QueryAsync(BookingFilter filter, CancellationToken ct = default);

    Task<BookingKpis> CalculateKpisAsync(IReadOnlyList<Booking> scope, CancellationToken ct = default);

    Task<Booking?> FindByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Aplica una transición si la máquina de estados la permite.
    /// </summary>
    /// <returns>
    /// La reserva actualizada; la reserva <b>sin cambios</b> si la transición
    /// no estaba permitida; <c>null</c> si no existe.
    /// </returns>
    Task<Booking?> TransitionAsync(Guid id, BookingStatus target, CancellationToken ct = default);

    Task<Booking?> RegisterPaymentAsync(
        Guid id,
        decimal amount,
        PaymentMethod method,
        string? reference,
        CancellationToken ct = default);

    /// <summary>
    /// Da de alta la reserva del borrador y le asigna id y código.
    /// </summary>
    /// <exception cref="QuoteOutdatedException">
    /// Si desde que se cotizó cambiaron las tarifas, el descuento por estancia
    /// larga o el impuesto. Hereda de <see cref="InvalidOperationException"/>;
    /// atrápese antes para poder volver a cotizar.
    /// </exception>
    /// <exception cref="InvalidOperationException">
    /// Si la sesión no tiene propiedad, si la unidad del borrador no existe o
    /// si las fechas chocan con otra reserva o un bloqueo.
    /// </exception>
    Task<Booking> CreateAsync(Booking draft, CancellationToken ct = default);
}
