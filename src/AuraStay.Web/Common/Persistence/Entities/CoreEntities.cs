using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;

// Entidades de persistencia del esquema `core`: propiedad, inventario,
// tarifas, reservas, bloqueos y pagos.

/// <summary>Hotel o resort. Raíz del aislamiento multi-propiedad.</summary>
public class Property
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";

    /// <summary>Piel pública: <c>aura-cabanas</c>, <c>auralps-beach</c>, …</summary>
    public string ThemeKey { get; set; } = "";

    public string DefaultCurrency { get; set; } = "MXN";
    public string DefaultLanguage { get; set; } = "es";

    /// <summary>Impuesto por defecto, ej. <c>16.00</c>. Fuente del <c>TaxAmount</c> de la reserva.</summary>
    public decimal TaxRatePercent { get; set; }

    public decimal DepositPercent { get; set; }

    /// <summary>Desde cuántas noches aplica el descuento por estancia larga.</summary>
    public int LongStayMinNights { get; set; } = 7;

    /// <summary>Descuento por estancia larga en por ciento, ej. <c>8.00</c>. 0 = apagado.</summary>
    /// <remarks>Lo administra quien opera la propiedad. No toca reservas ya guardadas.</remarks>
    public decimal LongStayPercent { get; set; } = 8m;

    public bool WhatsAppEnabled { get; set; }
    public string? WhatsAppNumber { get; set; }
    public TimeOnly CheckInTime { get; set; }
    public TimeOnly CheckOutTime { get; set; }
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// El color del negocio en <c>#RRGGBB</c>, que sustituye al primario de la
    /// plantilla en el panel. <c>null</c> = el de AuraStay.
    /// </summary>
    public string? BrandColor { get; set; }

    public ICollection<PropertyModule> Modules { get; set; } = [];
}

/// <summary>
/// El logo del negocio, en una de sus dos formas (<see cref="LogoVariant"/>).
/// </summary>
/// <remarks>
/// <para>
/// <b>Dentro de la base, como el PDF de la carta:</b> la versión instalada en
/// el negocio no tiene más configuración que la base, y un logo en disco o en
/// un almacenamiento externo sería una pieza más que respaldar.
/// </para>
/// <para>
/// Solo PNG, JPEG o WebP, comprobado por la firma del archivo. <b>SVG no</b>:
/// es texto que puede llevar código. Se sirve sin sesión en
/// <c>/branding/{propiedad}/logo/{forma}</c>: lo ven el huésped y la carta
/// del QR.
/// </para>
/// </remarks>
public class PropertyLogo
{
    public Guid PropertyId { get; set; }
    public LogoVariant Variant { get; set; }

    /// <summary><c>image/png</c>, <c>image/jpeg</c> o <c>image/webp</c>.</summary>
    public string ContentType { get; set; } = "";

    public byte[] Content { get; set; } = [];
    public int SizeBytes { get; set; }
    public DateTime UploadedAtUtc { get; set; }
    public Guid? UploadedByUserId { get; set; }
}

/// <summary>
/// El resto de la marca del negocio: estilo, textos del login, del portal y de
/// los tickets, y cómo salen sus códigos QR. Una fila por propiedad.
/// </summary>
/// <remarks>
/// <para>
/// <b>Sin fila, la marca de AuraStay.</b> Se crea al primer guardado. Los
/// valores por omisión están en <c>BrandDefaults</c>, no aquí, para que una
/// propiedad sin fila y una recién guardada sin cambios se vean igual.
/// </para>
/// <para>
/// El color y los logos no están aquí: el color sigue en
/// <see cref="Property.BrandColor"/> y las imágenes en
/// <see cref="PropertyLogo"/>. Guardar estos ajustes no los toca.
/// </para>
/// </remarks>
public class PropertyBrandSettings
{
    public Guid PropertyId { get; set; }

    /// <summary>Radio de las esquinas en px: 2, 8 o 14.</summary>
    public byte Radius { get; set; }

    /// <summary><c>modern</c>, <c>editorial</c> o <c>geometric</c>. Fuentes del sistema, nunca externas.</summary>
    public string Typography { get; set; } = "";

    /// <summary><c>resort</c>, <c>forest</c>, <c>boutique</c> o <c>custom</c> (la imagen propia, en <see cref="PropertyLogo"/>).</summary>
    public string LoginCover { get; set; } = "";

    public string LoginTitle { get; set; } = "";
    public string LoginSubtitle { get; set; } = "";
    public bool LoginShowSignature { get; set; }

    public string PortalWelcome { get; set; } = "";
    public bool PortalNeutralBubbles { get; set; }
    public bool PortalShowDirectory { get; set; }

    /// <summary>Vacío = el nombre de la propiedad.</summary>
    public string TicketBusinessName { get; set; } = "";

    public string TicketContact { get; set; } = "";
    public string TicketFooter { get; set; } = "";
    public bool TicketPrintLogo { get; set; }

    /// <summary>58 u 80. Es del negocio; una impresora distinta se resolvería en Dispositivos.</summary>
    public byte TicketWidthMm { get; set; }

    /// <summary>
    /// <c>true</c>: la versión a una tinta se saca sola del logo cuadrado.
    /// <c>false</c>: se usa el PNG propio (<see cref="LogoVariant.Monochrome"/>).
    /// </summary>
    public bool AutoMonochrome { get; set; }

    /// <summary>Los módulos del QR con el color del negocio, si contrasta lo suficiente.</summary>
    public bool QrUseBrandColor { get; set; }

    /// <summary>El logo cuadrado en el centro del QR.</summary>
    public bool QrShowLogo { get; set; }

    /// <summary>El texto del marco, fuera del patrón. Vacío = sin texto.</summary>
    public string QrFrameText { get; set; } = "";

    public DateTime UpdatedAtUtc { get; set; }
    public Guid? UpdatedByUserId { get; set; }
}

/// <summary>Feature flag por propiedad. Qué módulos se ven en Vyzor y en la API.</summary>
public class PropertyModule
{
    public Guid PropertyId { get; set; }

    /// <summary><c>hospitality</c>, <c>cms</c>, <c>events</c>, <c>restaurant</c>, <c>notifications</c>.</summary>
    public string ModuleKey { get; set; } = "";

    public bool IsEnabled { get; set; }

    public Property? Property { get; set; }
}

/// <summary>Catálogo de tipos de unidad: Suite, Cabaña, Villa, Loft.</summary>
public class UnitCategory
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsDeleted { get; set; }
}

/// <summary>Unidad alojable.</summary>
public class Unit
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid UnitCategoryId { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string? Description { get; set; }

    /// <summary>Tarifa base por noche. La sustituye una <see cref="RateRule"/> que aplique.</summary>
    public decimal BasePrice { get; set; }

    /// <summary>Tope de venta en adultos, no la ocupación de una reserva concreta.</summary>
    public int MaxAdults { get; set; }

    /// <summary>Plazas extra para menores (sofá cama, cuna).</summary>
    public int MaxChildren { get; set; }

    public int? AreaSqm { get; set; }
    public UnitStatus Status { get; set; } = UnitStatus.Active;

    /// <summary>
    /// Token de la ruta pública <c>/api/ical/{unitId}/{token}.ics</c>.
    /// </summary>
    /// <remarks>
    /// Va en la unidad y no en el feed porque el enlace que se exporta es uno
    /// por unidad: el mismo se pega en Booking, en Airbnb y en quien venga
    /// después. <see cref="IcalFeed.ExportToken"/> es anterior y asume uno
    /// por plataforma, que obligaría a dar de alta un feed de importación
    /// solo para poder exportar.
    ///
    /// Nulo mientras nadie haya pedido el enlace de esa unidad.
    /// </remarks>
    public string? IcalExportToken { get; set; }

    /// <summary>Una unidad con historial no se borra: se marca.</summary>
    public bool IsDeleted { get; set; }

    public byte[]? RowVersion { get; set; }

    public UnitCategory? Category { get; set; }
    public ICollection<UnitImage> Images { get; set; } = [];
    public ICollection<UnitAmenity> Amenities { get; set; } = [];
}

/// <summary>Foto de la galería de una unidad.</summary>
public class UnitImage
{
    public Guid Id { get; set; }
    public Guid UnitId { get; set; }
    public string ImageUrl { get; set; } = "";
    public string? AltText { get; set; }
    public bool IsCover { get; set; }
    public int SortOrder { get; set; }
}

public class Amenity
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = "";
    public string? IconKey { get; set; }
    public bool IsDeleted { get; set; }
}

/// <summary>Relación N:M entre unidades y amenidades.</summary>
public class UnitAmenity
{
    public Guid UnitId { get; set; }
    public Guid AmenityId { get; set; }

    public Unit? Unit { get; set; }
    public Amenity? Amenity { get; set; }
}

/// <summary>
/// Regla de tarifa: qué precio por noche se cobra en una unidad, en unas
/// fechas y unos días de la semana.
/// </summary>
/// <remarks>
/// <b>La vigencia es inclusiva por los dos extremos</b>, y por eso el segundo
/// se llama <see cref="ThroughDate"/> y no <c>EndDate</c>. En
/// <see cref="Booking"/> y <see cref="ManualBlock"/> el extremo final es
/// exclusivo porque marca una salida; una temporada no es una estancia.
/// </remarks>
public class RateRule
{
    public Guid Id { get; set; }

    /// <summary>Denormalizado para el filtro global. Ver sección 8.3 del esquema.</summary>
    public Guid PropertyId { get; set; }

    public Guid UnitId { get; set; }
    public string Name { get; set; } = "";

    /// <summary>Primera noche cubierta.</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>Última noche cubierta, <b>incluida</b>.</summary>
    public DateOnly ThroughDate { get; set; }

    public decimal PriceOverride { get; set; }
    public int MinNights { get; set; } = 1;

    /// <summary>Lunes en el bit 0. Ver <see cref="RuleDaysMask"/>.</summary>
    public RuleDaysMask DaysOfWeekMask { get; set; } = RuleDaysMask.All;

    public int Priority { get; set; } = 1;
    public bool IsActive { get; set; } = true;

    public Guid CreatedByUserId { get; set; }

    /// <summary>
    /// <b>Desempata traslapes a igual prioridad: gana la más reciente.</b> No
    /// se refresca al editar, porque eso daría ventaja a una regla solo por
    /// haberla retocado.
    /// </summary>
    public DateTime CreatedAtUtc { get; set; }

    public Unit? Unit { get; set; }
}

/// <summary>Servicio premium vendible: traslado, cena en playa, spa.</summary>
public class Addon
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public decimal Price { get; set; }
    public AddonPricingType PricingType { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
}

/// <summary>Cupón de descuento.</summary>
public class PromoCode
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Code { get; set; } = "";
    public DiscountType DiscountType { get; set; }
    public decimal DiscountValue { get; set; }
    public int MinNights { get; set; }
    public DateOnly ValidFrom { get; set; }

    /// <summary>Último día de vigencia, <b>incluido</b>.</summary>
    public DateOnly ValidTo { get; set; }

    public int? MaxUses { get; set; }

    /// <summary>Contador derivado: lo mantiene el servicio al redimir.</summary>
    public int CurrentUses { get; set; }

    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }

    /// <summary>Evita que dos checkouts simultáneos excedan <see cref="MaxUses"/>.</summary>
    public byte[]? RowVersion { get; set; }
}

/// <summary>Huésped. Separado de la reserva para no duplicar a los recurrentes.</summary>
public class Guest
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string FirstName { get; set; } = "";
    public string LastName { get; set; } = "";
    public string Email { get; set; } = "";

    /// <summary>Número nacional pelado, sin lada ni separadores.</summary>
    public string? PhoneNational { get; set; }

    /// <summary>
    /// ISO-2 del <b>país del teléfono</b>: fija la lada, cuántos dígitos son
    /// válidos y cómo se agrupa al mostrarlo.
    /// </summary>
    public string? PhoneCountryCode { get; set; }

    /// <summary>
    /// ISO-2 de la <b>nacionalidad</b>. Dato distinto del anterior: un
    /// mexicano puede traer número de EE. UU.
    /// </summary>
    public string? NationalityCode { get; set; }

    public string? Notes { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Reserva.</summary>
public class Booking
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid UnitId { get; set; }

    /// <summary><c>null</c> solo si vino por iCal sin datos de huésped.</summary>
    public Guid? GuestId { get; set; }

    public Guid? PromoCodeId { get; set; }

    /// <summary>Único por propiedad, no global.</summary>
    public string BookingCode { get; set; } = "";

    public BookingSource Source { get; set; }

    /// <summary>UID del evento iCal de la OTA.</summary>
    public string? ExternalUid { get; set; }

    /// <summary>
    /// Última pasada de sincronización que <b>vio</b> este evento en el feed.
    /// Si queda por detrás del <c>LastSyncedAtUtc</c> del feed, el evento
    /// desapareció: la OTA lo canceló.
    /// </summary>
    public DateTime? IcalLastSeenAtUtc { get; set; }

    public DateOnly CheckIn { get; set; }

    /// <summary>Día de salida, <b>exclusivo</b>: quien se va el 12 no durmió el 12.</summary>
    public DateOnly CheckOut { get; set; }

    /// <summary>
    /// Hora de llegada <b>pactada</b> con este huésped. <c>null</c> es el caso
    /// normal y quiere decir «sin acuerdo especial»: vale la hora de la casa,
    /// <see cref="Property.CheckInTime"/>.
    /// </summary>
    /// <remarks>
    /// No se guarda una copia de la hora estándar, y es deliberado: copiarla
    /// haría indistinguible un check-in temprano negociado de uno heredado, y
    /// el día que la propiedad cambiara su política las reservas sin pacto
    /// seguirían prometiendo la hora vieja.
    /// </remarks>
    public TimeOnly? CheckInTime { get; set; }

    /// <summary>Hora de salida pactada. <c>null</c> = la de la casa, <see cref="Property.CheckOutTime"/>.</summary>
    public TimeOnly? CheckOutTime { get; set; }

    public int Adults { get; set; }
    public int Children { get; set; }
    public BookingStatus Status { get; set; }
    public string Currency { get; set; } = "MXN";

    // Importes. Derivados y mantenidos por la aplicación en la misma
    // transacción que la fila que los mueve.
    public decimal SubtotalAmount { get; set; }
    public decimal AddonsAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }

    /// <summary>
    /// Los pedidos de servicio entregados con cargo a la estancia.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Columna propia y no sumada a <see cref="AddonsAmount"/>: un extra se
    /// contrató al reservar y un desayuno se pidió el martes a las once. Para
    /// los reportes no es lo mismo, y mezclarlos los haría indistinguibles sin
    /// recorrer dos tablas.
    /// </para>
    /// <para>
    /// <b>Entra en <see cref="TotalAmount"/>.</b> Si no entrara, recepción
    /// cobraría el saldo del folio y el pedido quedaría invisible: el saldo
    /// que enseña Pagos es <c>TotalAmount - PaidAmount</c>. La escribe la misma
    /// transacción que entrega el pedido, con el <c>RowVersion</c> de la
    /// reserva como testigo, y el alta y la edición de la reserva la
    /// <b>conservan</b> en vez de recalcularla: el navegador no sabe lo que se
    /// pidió desde el portal.
    /// </para>
    /// </remarks>
    public decimal ServicesAmount { get; set; }

    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }

    public string? SpecialRequests { get; set; }

    /// <summary><c>null</c> si entró por web o iCal.</summary>
    public Guid? CreatedByUserId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>Protege la carrera entre dos transiciones de estado simultáneas.</summary>
    public byte[]? RowVersion { get; set; }

    public Unit? Unit { get; set; }
    public Guest? Guest { get; set; }
    public ICollection<BookingGuest> Companions { get; set; } = [];
    public ICollection<BookingNightlyRate> NightlyRates { get; set; } = [];
    public ICollection<BookingAddon> Addons { get; set; } = [];
    public ICollection<Payment> Payments { get; set; } = [];
    public ICollection<BookingStatusHistory> StatusHistory { get; set; } = [];
}

/// <summary>
/// Persona alojada distinta del titular.
/// </summary>
/// <remarks>
/// El titular nunca está aquí: vive en <see cref="Guest"/> a través de
/// <see cref="Booking.GuestId"/>. La lista puede estar incompleta a propósito
/// —los nombres se capturan cuando se tienen— y la ocupación que manda para
/// tarifa y capacidad sigue siendo <c>Adults + Children</c>.
/// </remarks>
public class BookingGuest
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public string Name { get; set; } = "";
    public bool IsChild { get; set; }
    public int SortOrder { get; set; }
}

/// <summary>Snapshot de la tarifa cobrada una noche concreta.</summary>
public class BookingNightlyRate
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public DateOnly StayDate { get; set; }
    public decimal RateAmount { get; set; }

    /// <summary><c>Tarifa Base</c> o el nombre de la regla que ganó esa noche.</summary>
    public string AppliedRuleName { get; set; } = "";
}

/// <summary>Extra contratado, con snapshot de nombre y precio.</summary>
public class BookingAddon
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }
    public Guid AddonId { get; set; }
    public string AddonNameSnapshot { get; set; } = "";
    public decimal UnitPriceSnapshot { get; set; }
    public int Quantity { get; set; }
    public decimal LineTotal { get; set; }
}

/// <summary>
/// Bitácora de transiciones. Append-only: una fila no se actualiza ni se borra.
/// </summary>
/// <remarks>
/// <see cref="Booking.RowVersion"/> protege la carrera entre dos transiciones,
/// pero no deja rastro de ninguna. Sin esto nadie sabe quién hizo el check-in,
/// cuándo, ni por qué se canceló.
/// </remarks>
public class BookingStatusHistory
{
    public Guid Id { get; set; }
    public Guid BookingId { get; set; }

    /// <summary><c>null</c> en el alta.</summary>
    public BookingStatus? FromStatus { get; set; }

    public BookingStatus ToStatus { get; set; }

    /// <summary><c>null</c> si fue web, webhook o iCal.</summary>
    public Guid? ChangedByUserId { get; set; }

    public string? Reason { get; set; }
    public DateTime ChangedAtUtc { get; set; }
}

/// <summary>Retención temporal de inventario mientras el checkout está en curso.</summary>
public class BookingLock
{
    public Guid Id { get; set; }

    /// <summary>Denormalizado para el filtro global. Ver sección 8.3 del esquema.</summary>
    public Guid PropertyId { get; set; }

    public Guid UnitId { get; set; }
    public Guid? BookingId { get; set; }
    public string SessionId { get; set; } = "";
    public DateOnly CheckIn { get; set; }
    public DateOnly CheckOut { get; set; }

    /// <summary>10–15 min. Indexado: el barrido de expirados corre seguido.</summary>
    public DateTime ExpiresAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Bloqueo manual: la unidad no se vende en ese rango.</summary>
public class ManualBlock
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid UnitId { get; set; }
    public DateOnly StartDate { get; set; }

    /// <summary>
    /// Fin del bloqueo, <b>exclusivo</b>: con <c>EndDate = hoy</c> la unidad
    /// se puede vender esta misma noche, que es lo que pide recepción cuando
    /// la obra acaba antes de lo previsto.
    /// </summary>
    public DateOnly EndDate { get; set; }

    public BlockKind Reason { get; set; }
    public string? Notes { get; set; }

    /// <summary>
    /// Si el bloqueo sale también en el <c>.ics</c> que exportamos a las OTAs.
    /// Decisión por bloqueo: un <see cref="BlockKind.Internal"/> no se publica.
    /// </summary>
    public bool ExportToIcal { get; set; } = true;

    public Guid CreatedByUserId { get; set; }

    /// <summary>
    /// <b>Solo auditoría</b>: se liberó antes de lo previsto. Al liberar, lo
    /// que cambia de verdad es <see cref="EndDate"/>; ninguna consulta de
    /// disponibilidad lee esta columna.
    /// </summary>
    public DateTime? ReleasedAtUtc { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    /// <summary>
    /// El calendario de OTA que lo trajo. Solo en bloqueos
    /// <see cref="BlockKind.ExternalIcal"/>: cada sincronización reemplaza los
    /// suyos, y borrar el feed borra los que aún no pasaron.
    /// </summary>
    public Guid? IcalFeedId { get; set; }

    /// <summary>El <c>UID</c> del evento en el <c>.ics</c> remoto: lo que evita duplicarlo.</summary>
    public string? ExternalUid { get; set; }

    public Unit? Unit { get; set; }
}

/// <summary>Movimiento de dinero sobre el folio de una reserva.</summary>
public class Payment
{
    public Guid Id { get; set; }

    /// <summary>Acelera los cortes de caja por propiedad.</summary>
    public Guid PropertyId { get; set; }

    public Guid BookingId { get; set; }
    public PaymentProvider Provider { get; set; }

    /// <summary>Id del evento del proveedor. Da idempotencia al webhook.</summary>
    public string? ProviderEventId { get; set; }

    public string? ProviderPaymentRef { get; set; }

    /// <summary>
    /// El cobro que este movimiento revierte. Solo tiene valor en las filas
    /// <see cref="PaymentType.Refund"/>; en un cobro es <c>null</c>.
    /// </summary>
    /// <remarks>
    /// Sin esta columna un reembolso parcial no se puede controlar: habría que
    /// adivinar a qué cobro pertenece comparando referencias, y
    /// <see cref="ProviderPaymentRef"/> es anulable, así que la adivinanza
    /// falla justo en los cobros en efectivo, que son los que más se
    /// reembolsan en recepción.
    /// </remarks>
    public Guid? RefundsPaymentId { get; set; }

    /// <summary>Motivo breve del reembolso. Solo en filas de reembolso.</summary>
    public string? RefundReason { get; set; }

    public PaymentType PaymentType { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "MXN";
    public PaymentStatus Status { get; set; }

    /// <summary><c>null</c> si fue webhook; el staff si se cobró en recepción.</summary>
    public Guid? RecordedByUserId { get; set; }

    public DateTime PaidAtUtc { get; set; }

    /// <summary>
    /// El turno de caja que estaba abierto cuando recepción registró el movimiento.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Se sella al escribir y no se deduce por la fecha: <see cref="PaidAtUtc"/>
    /// la puede elegir quien cobra —un pago de ayer registrado hoy—, y por
    /// fecha caería en un turno ya cerrado y no lo contaría nadie.
    /// </para>
    /// <para>
    /// <c>null</c> en lo que llega por webhook, en lo sembrado y en lo que se
    /// cobró sin turno abierto. Las pasarelas se cuentan en el corte por la
    /// ventana del turno, porque nadie las teclea.
    /// </para>
    /// </remarks>
    public Guid? CashShiftId { get; set; }
}

/// <summary>Feed iCal de una unidad con una OTA, en los dos sentidos.</summary>
public class IcalFeed
{
    public Guid Id { get; set; }

    /// <summary>Denormalizado para el filtro global. Ver sección 8.3 del esquema.</summary>
    public Guid PropertyId { get; set; }

    public Guid UnitId { get; set; }
    public IcalPlatform Platform { get; set; }
    public string? ImportUrl { get; set; }

    /// <summary>Token de la ruta pública <c>/api/ical/{unitId}/{token}.ics</c>.</summary>
    public string ExportToken { get; set; } = "";

    public DateTime? LastSyncedAtUtc { get; set; }

    /// <summary>Cuántos eventos trajo la última sincronización que fue bien.</summary>
    public int LastEventCount { get; set; }

    public SyncStatus? LastSyncStatus { get; set; }
    public string? LastSyncError { get; set; }
    public bool IsActive { get; set; } = true;
}
