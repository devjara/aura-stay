using AuraStay.Web.Common.Input;

namespace AuraStay.Web.Features.Hospitality.Bookings.Models;

/// <summary>Servicio extra contratado sobre la reserva.</summary>
public sealed record BookingAddon(string Name, decimal UnitPrice, int Quantity)
{
    public decimal Total => UnitPrice * Quantity;
}

/// <summary>
/// Un pedido de servicio entregado y cargado al folio.
/// </summary>
/// <param name="Code">El folio del pedido: <c>SRV-0012</c>.</param>
/// <param name="Summary">Lo que se consumió: <c>2× Desayuno continental</c>.</param>
/// <param name="Paid">
/// Si se cobró al entregar. Entonces el importe está también en los cobros, y
/// el saldo no se mueve.
/// </param>
/// <remarks>
/// No se llena en las listas, solo al abrir una reserva: pedirlo en cada
/// consulta de tabla sería un recorrido más de líneas para una columna que la
/// tabla no enseña. Lo trae <c>BookingService.GetServiceChargesAsync</c>.
/// </remarks>
public sealed record BookingServiceCharge(
    string Code,
    string Summary,
    decimal Amount,
    DateOnly DeliveredOn,
    bool Paid);

/// <summary>Cobro aplicado al folio de la reserva.</summary>
public sealed record BookingPayment(
    Guid Id,
    DateOnly Date,
    decimal Amount,
    PaymentMethod Method,
    string? Reference);

/// <summary>Unidad alojable (suite / cabaña / villa).</summary>
/// <param name="MaxAdults">Capacidad en adultos. Es el tope de venta, no la ocupación.</param>
/// <param name="MaxChildren">Plazas extra para menores (sofá cama, cuna).</param>
public sealed record Unit(
    string Name,
    string Category,
    decimal BaseRate,
    int MaxAdults = 2,
    int MaxChildren = 0);

/// <summary>
/// Persona alojada distinta del titular. El titular (<c>GuestName</c>) nunca
/// aparece aquí: la lista es solo quién más entra a la unidad, que es lo que
/// recepción necesita en el check-in.
/// </summary>
public sealed record BookingGuest(string Name, bool IsChild)
{
    public string KindLabel => IsChild ? "Menor" : "Adulto";

    public string Initials
    {
        get
        {
            var parts = Name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length switch
            {
                0 => "?",
                1 => parts[0][..1].ToUpperInvariant(),
                _ => $"{parts[0][0]}{parts[^1][0]}".ToUpperInvariant()
            };
        }
    }
}

/// <summary>
/// Reserva. Inmutable a propósito: las transiciones de estado y los cobros
/// producen una instancia nueva con <c>with</c>, y el store reemplaza el
/// elemento en la lista. Así ningún componente puede mutar datos por accidente.
/// </summary>
public sealed record Booking
{
    public required Guid Id { get; init; }
    public required string Code { get; init; }
    public required BookingStatus Status { get; init; }
    public required BookingSource Source { get; init; }

    // Huésped
    public required string GuestName { get; init; }
    public required string GuestEmail { get; init; }
    public required string GuestPhone { get; init; }

    /// <summary>País del teléfono (ISO alfa-2). Fija la lada y cuántos dígitos tiene.</summary>
    public string GuestPhoneCountry { get; init; } = PhoneCountries.DefaultIso;
    public string? GuestNotes { get; init; }
    public required int Adults { get; init; }
    public int Children { get; init; }

    /// <summary>
    /// Acompañantes con nombre, sin contar al titular. Puede estar incompleta:
    /// recepción captura los nombres cuando los tiene, pero la ocupación que
    /// manda para tarifa y capacidad es <see cref="Adults"/> + <see cref="Children"/>.
    /// </summary>
    public IReadOnlyList<BookingGuest> Companions { get; init; } = [];

    // Unidad y estancia
    public required string UnitName { get; init; }
    public required string UnitCategory { get; init; }
    public required DateOnly CheckIn { get; init; }
    public required DateOnly CheckOut { get; init; }

    /// <summary>
    /// Hora de llegada <b>pactada</b>. <c>null</c> —el caso normal— significa
    /// «la de la casa»: <see cref="StayTimes"/> la resuelve.
    /// </summary>
    public TimeOnly? CheckInTime { get; init; }

    /// <summary>Hora de salida pactada. <c>null</c> = la de la casa.</summary>
    public TimeOnly? CheckOutTime { get; init; }

    /// <summary>
    /// Horario estándar de la propiedad, para poder enseñar una hora concreta
    /// aunque no se haya pactado ninguna.
    /// </summary>
    /// <remarks>
    /// Viaja con la reserva en vez de leerse donde se pinta: la fila sabe de
    /// qué propiedad es y la vista no, y una pantalla que tuviera que ir a
    /// buscarlo acabaría con una hora inventada por defecto en cada sitio que
    /// se olvidara.
    /// </remarks>
    public StayTimes HouseTimes { get; init; } = StayTimes.Fallback;

    /// <summary>Hora de llegada que vale: la pactada si la hay, si no la de la casa.</summary>
    public TimeOnly EffectiveCheckInTime => CheckInTime ?? HouseTimes.CheckIn;

    /// <summary>Hora de salida que vale.</summary>
    public TimeOnly EffectiveCheckOutTime => CheckOutTime ?? HouseTimes.CheckOut;

    /// <summary>Cierto si esta reserva negoció un horario distinto al de la casa.</summary>
    public bool HasAgreedTimes => CheckInTime is not null || CheckOutTime is not null;

    // Importes
    //
    // Ninguno es `required`, y es deliberado: los pone todos de una vez
    // BookingPricing.WithQuote, que es el único traslado de una cotización a
    // una reserva. Exigir uno solo en el inicializador invitaría justo a lo
    // contrario -repartir el dinero entre varias asignaciones sueltas-, que es
    // como se perdió el descuento por estancia larga.
    public decimal RatePerNight { get; init; }
    public IReadOnlyList<BookingAddon> Addons { get; init; } = [];
    public string? CouponCode { get; init; }
    public decimal CouponPercent { get; init; }

    /// <summary>
    /// Descuento que NO viene del cupón, en porcentaje sobre el alojamiento.
    /// </summary>
    /// <remarks>
    /// Hoy es el 8 % por estancia de 7 noches o más que aplica
    /// <c>BookingQuoteEngine</c>. Está aparte de <see cref="CouponPercent"/>
    /// porque la etiqueta de la vista nombra el cupón y este descuento no
    /// tiene cupón que nombrar; y existe porque sin él el modal cotizaba un
    /// total y la reserva guardaba otro: el borrador solo llevaba el
    /// porcentaje del cupón y el de estancia larga se perdía por el camino.
    /// </remarks>
    public decimal LongStayPercent { get; init; }
    public decimal TaxRate { get; init; } = 0.16m;

    /// <summary>
    /// Las tarifas noche a noche con las que se cotizó el alta.
    /// </summary>
    /// <remarks>
    /// Solo la usa el alta: <c>BookingService</c> escribe una fila de
    /// <c>core.BookingNightlyRates</c> por cada una y comprueba antes que las
    /// reglas sigan diciendo lo mismo. Las reservas leídas de la base no la
    /// cargan.
    /// </remarks>
    public IReadOnlyList<Services.QuotedNight> NightRates { get; init; } = [];

    public IReadOnlyList<BookingPayment> Payments { get; init; } = [];

    public DateOnly CreatedOn { get; init; }

    // ─────────────────── Calculados ───────────────────

    public int Nights => Math.Max(0, CheckOut.DayNumber - CheckIn.DayNumber);

    public int GuestCount => Adults + Children;

    /// <summary>"2 ad · 1 ni" para el subtexto de la tabla.</summary>
    public string OccupancyLabel => Children > 0
        ? $"{Adults} ad · {Children} ni"
        : $"{Adults} ad";

    /// <summary>País del teléfono, ya resuelto del catálogo.</summary>
    public PhoneCountry PhoneCountry => PhoneCountries.Find(GuestPhoneCountry);

    /// <summary>Teléfono agrupado y con lada: "+52 55 1234 5678".</summary>
    public string PhoneDisplay => InputSanitizer.FormatPhoneInternational(GuestPhone, PhoneCountry);

    /// <summary>El número sirve para llamar o escribir por WhatsApp.</summary>
    public bool HasReachablePhone =>
        InputSanitizer.PhoneForWhatsApp(GuestPhone, PhoneCountry).Length > 0;

    /// <summary>Titular más los acompañantes ya capturados.</summary>
    public int RegisteredGuests => 1 + Companions.Count;

    /// <summary>Cuántos nombres faltan para completar la lista de alojados.</summary>
    public int MissingGuestNames => Math.Max(0, GuestCount - RegisteredGuests);

    /// <summary>Hay nombre de todos los que se alojan.</summary>
    public bool HasFullRoster => MissingGuestNames == 0;

    /// <summary>Más de una persona: la vista muestra la lista de alojados.</summary>
    public bool IsGroup => GuestCount > 1;
    /// <summary>
    /// Lo que cuesta el alojamiento, sin extras, descuento ni impuesto.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <b>Se puede fijar, y si no se fija se deriva</b> de tarifa x noches.
    /// La derivación es la que había y sigue valiendo para el caso plano; lo
    /// que no puede es representar un subtotal que no sea múltiplo exacto de
    /// una tarifa de dos decimales. Siete noches de 12.750,00 con recargo de
    /// fin de semana dan 1.821,43 por noche, y multiplicar otra vez devuelve
    /// 12.750,01.
    /// </para>
    /// <para>
    /// Ese céntimo importa desde que esto se escribe en <c>core.Bookings</c>:
    /// el modal cotizaba una cifra y la reserva guardaba otra. Quien conoce el
    /// subtotal de verdad lo pone —el motor de tarifas al cotizar, la fila al
    /// leerla— y <see cref="RatePerNight"/> queda como lo que es, el promedio
    /// que se enseña.
    /// </para>
    /// </remarks>
    public decimal RoomSubtotal
    {
        get => _roomSubtotal ?? RatePerNight * Nights;
        init => _roomSubtotal = value;
    }

    private readonly decimal? _roomSubtotal;

    public decimal AddonsTotal => Addons.Sum(a => a.Total);

    /// <summary>Cupón y estancia larga se suman sobre el alojamiento, como en el motor de tarifas.</summary>
    public decimal DiscountAmount =>
        Math.Round(RoomSubtotal * ((CouponPercent + LongStayPercent) / 100m), 2);

    /// <summary>Hay descuento que no se puede atribuir al cupón.</summary>
    public bool HasNonCouponDiscount => LongStayPercent > 0m;

    public decimal TaxableBase => RoomSubtotal - DiscountAmount + AddonsTotal;

    public decimal Taxes => Math.Round(TaxableBase * TaxRate, 2);

    /// <summary>
    /// Los pedidos de servicio entregados con cargo a la estancia.
    /// </summary>
    /// <remarks>
    /// Es <c>Bookings.ServicesAmount</c>, y <b>entra en
    /// <see cref="Total"/></b>: lo que el huésped consumió durante la estancia
    /// se paga igual que la habitación. Al cotizar una reserva nueva es cero,
    /// porque todavía no ha pedido nada.
    ///
    /// No lleva impuesto encima: los precios del catálogo de servicios son los
    /// que se le enseñan al huésped en el portal, ya finales. El día que los
    /// servicios se coticen con impuesto aparte, esto se parte en base e
    /// impuesto como el alojamiento.
    /// </remarks>
    public decimal ServicesTotal { get; init; }

    public decimal Total => TaxableBase + Taxes + ServicesTotal;

    public decimal Paid => Payments.Sum(p => p.Amount);

    public decimal Balance => Total - Paid;

    public bool IsFullyPaid => Balance <= 0.004m;

    /// <summary>Reservas que siguen vivas (cuentan para KPIs y saldo por cobrar).</summary>
    public bool IsActive => Status is BookingStatus.Pending or BookingStatus.Confirmed or BookingStatus.CheckedIn;

    /// <summary>Porcentaje cobrado, acotado a 0-100 para la micro-barra de la tabla.</summary>
    public int PaidPercent => Total <= 0
        ? 0
        : (int)Math.Clamp(Math.Round(Paid / Total * 100m), 0, 100);

    /// <summary>True si la estancia solapa el rango [from, to].</summary>
    public bool OverlapsRange(DateOnly from, DateOnly to) => CheckIn <= to && from <= CheckOut;

    public bool MatchesSearch(string term) =>
        Code.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        GuestName.Contains(term, StringComparison.OrdinalIgnoreCase) ||
        GuestEmail.Contains(term, StringComparison.OrdinalIgnoreCase);
}
