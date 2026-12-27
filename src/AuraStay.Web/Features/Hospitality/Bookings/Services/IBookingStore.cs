using AuraStay.Web.Features.Hospitality.Bookings.Models;

namespace AuraStay.Web.Features.Hospitality.Bookings.Services;

/// <summary>
/// Lo que la pantalla de Reservaciones necesita de su almacén.
/// </summary>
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
    Task<decimal> GetDepositRateAsync(CancellationToken ct = default);

    /// <summary>
    /// Si la propiedad ofrece concierge por WhatsApp.
    /// </summary>
    Task<bool> GetWhatsAppEnabledAsync(CancellationToken ct = default);

    /// <summary>
    /// Los cupones que se pueden aplicar <b>hoy</b>: activos, en vigencia, con
    /// usos disponibles y de porcentaje.
    /// </summary>
    Task<IReadOnlyList<Coupon>> GetCouponsAsync(CancellationToken ct = default);

    Task<IReadOnlyList<Booking>> QueryAsync(BookingFilter filter, CancellationToken ct = default);

    Task<BookingKpis> CalculateKpisAsync(IReadOnlyList<Booking> scope, CancellationToken ct = default);

    Task<Booking?> FindByIdAsync(Guid id, CancellationToken ct = default);

    /// <summary>
    /// Aplica una transición si la máquina de estados la permite.
    /// </summary>
    Task<Booking?> TransitionAsync(Guid id, BookingStatus target, string? reason = null, CancellationToken ct = default);

    /// <summary>Cambia el idioma de los correos al huésped. <c>null</c> es el del alojamiento.</summary>
    Task<Booking?> ChangeLanguageAsync(Guid id, string? language, CancellationToken ct = default);

    /// <summary>
    /// Cobra una reserva. Con el mismo <c>command</c>, repetirlo no cobra dos veces.
    /// </summary>
    Task<Booking?> RegisterPaymentAsync(
        Guid id,
        decimal amount,
        PaymentMethod method,
        string? reference,
        Guid? command = null,
        CancellationToken ct = default);

    /// <summary>
    /// Da de alta la reserva del borrador y le asigna código. Si el borrador trae id, repetirlo devuelve la misma reserva.
    /// </summary>
    Task<Booking> CreateAsync(Booking draft, CancellationToken ct = default);
}
