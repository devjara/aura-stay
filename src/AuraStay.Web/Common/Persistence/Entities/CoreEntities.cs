using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;


/// <summary>Hotel o resort. Raíz del aislamiento multi-propiedad.</summary>
public class Property
{
    public Guid Id { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";

    /// <summary>Piel pública: <c>aura-cabanas</c>, <c>auralps-beach</c>, …</summary>
    public string ThemeKey { get; set; } = "";

    /// <summary>La dirección de la web propia del negocio, si no la hace AuraStay.</summary>
    public string? WebsiteUrl { get; set; }

    /// <summary>Dónde se buscan los competidores, ej. <c>Zacatlán, Puebla</c>.</summary>
    public string? MarketArea { get; set; }

    public string DefaultCurrency { get; set; } = "MXN";
    public string DefaultLanguage { get; set; } = "es";

    /// <summary>Las letras con que empiezan los códigos de reserva, ej. <c>AUR</c>.</summary>
    public string BookingCodeLetters { get; set; } = "AUR";

    /// <summary>Si el código lleva el año y la numeración vuelve a empezar con él.</summary>
    public bool BookingCodeWithYear { get; set; } = true;

    /// <summary>Impuesto por defecto, ej. <c>16.00</c>. Fuente del <c>TaxAmount</c> de la reserva.</summary>
    public decimal TaxRatePercent { get; set; }

    /// <summary>Si el negocio cobra impuesto de hospedaje, y si va dentro o encima del precio.</summary>
    public LodgingTaxMode LodgingTaxMode { get; set; }

    /// <summary>Impuesto de hospedaje en por ciento, ej. <c>3.00</c>. Solo sobre el hospedaje.</summary>
    public decimal LodgingTaxPercent { get; set; }

    /// <summary>Los alimentos que ya van en la noche, por persona y sin IVA. <c>null</c> si la noche no los incluye.</summary>
    public decimal? MealsPerGuestNight { get; set; }

    public decimal DepositPercent { get; set; }

    /// <summary>Desde cuántas noches aplica el descuento por estancia larga.</summary>
    public int LongStayMinNights { get; set; } = 7;

    /// <summary>Descuento por estancia larga en por ciento, ej. <c>8.00</c>. 0 = apagado.</summary>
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
public class PropertyLogo
{
    public Guid PropertyId { get; set; }
    public LogoVariant Variant { get; set; }

    /// <summary><c>image/png</c>, <c>image/jpeg</c> o <c>image/webp</c>.</summary>
    public string ContentType { get; set; } = "";

    /// <summary>Los bytes de antes de Cloudinary, hasta que el arranque los sube. Lo nuevo no los escribe.</summary>
    public byte[]? Content { get; set; }

    /// <summary>El <c>public_id</c> de Cloudinary.</summary>
    public string? PublicId { get; set; }

    /// <summary>La versión de Cloudinary, que va en la URL.</summary>
    public long Version { get; set; }

    public int SizeBytes { get; set; }
    public DateTime UploadedAtUtc { get; set; }
    public Guid? UploadedByUserId { get; set; }
}

/// <summary>Un teléfono útil del portal: el área y su número o extensión.</summary>
public class PortalPhoneLine
{
    public string Area { get; set; } = "";
    public string Number { get; set; } = "";
}

/// <summary>
/// El resto de la marca del negocio: estilo, textos del login, del portal y de
/// los tickets, y cómo salen sus códigos QR. Una fila por propiedad.
/// </summary>
public class PropertyBrandSettings
{
    public Guid PropertyId { get; set; }

    /// <summary><c>resort</c>, <c>forest</c>, <c>boutique</c> o <c>custom</c> (la imagen propia, en <see cref="PropertyLogo"/>).</summary>
    public string LoginCover { get; set; } = "";

    public string LoginTitle { get; set; } = "";
    public string LoginSubtitle { get; set; } = "";

    public string PortalWelcome { get; set; } = "";

    /// <summary>La red de los huéspedes. Vacía = el portal no la enseña.</summary>
    public string WifiName { get; set; } = "";

    /// <summary>La clave de la red. El portal la enseña solo después del PIN.</summary>
    public string WifiPassword { get; set; } = "";

    /// <summary>Los botones que mandan un mensaje a recepción de un toque.</summary>
    public List<string> PortalQuickMessages { get; set; } = [];

    /// <summary>Los teléfonos que ve el huésped, en orden.</summary>
    public List<PortalPhoneLine> PortalPhones { get; set; } = [];

    /// <summary>Vacío = el nombre de la propiedad.</summary>
    public string TicketBusinessName { get; set; } = "";

    public string TicketContact { get; set; } = "";
    public string TicketFooter { get; set; } = "";
    /// <summary>58 u 80. Es del negocio; una impresora distinta se resolvería en Dispositivos.</summary>
    public byte TicketWidthMm { get; set; }

    /// <summary>El texto del marco, fuera del patrón. Vacío = sin texto.</summary>
    public string QrFrameText { get; set; } = "";

    /// <summary>La frase bajo el nombre del restaurante en la carta pública. Vacía = sin frase.</summary>
    public string MenuPhrase { get; set; } = "";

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

/// <summary>Una categoría de uno de los catálogos del negocio, con el nombre, el color y el orden que él elige.</summary>
public class Category
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public CategoryCatalog Catalog { get; set; }
    public string Name { get; set; } = "";
    public CategoryTone Tone { get; set; }
    public int SortOrder { get; set; }

    public ICollection<Subcategory> Subcategories { get; set; } = [];

    /// <summary>La puerta elegida a mano para el panel de inicio; solo la usan las de unidades. <c>null</c> = se deduce del precio de sus unidades.</summary>
    public Features.Dashboard.Models.DoorStyle? DoorStyle { get; set; }
}

/// <summary>Una división opcional dentro de una categoría. No hay más niveles.</summary>
public class Subcategory
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid CategoryId { get; set; }
    public string Name { get; set; } = "";
    public int SortOrder { get; set; }

    public Category? Category { get; set; }
}

/// <summary>Unidad alojable.</summary>
public class Unit
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid UnitCategoryId { get; set; }
    public Guid? SubcategoryId { get; set; }
    public string Name { get; set; } = "";
    public string Slug { get; set; } = "";
    public string? Description { get; set; }

    /// <summary>Tarifa base por noche. La sustituye una <see cref="RateRule"/> que aplique.</summary>
    public decimal BasePrice { get; set; }

    /// <summary>Lo menos que el dueño acepta por noche en una oferta. <c>null</c> = no se ofrecen rebajas.</summary>
    public decimal? MinPrice { get; set; }

    /// <summary>Lo más que el dueño cobra por noche en fechas fuertes. <c>null</c> = no se propone subir.</summary>
    public decimal? MaxPrice { get; set; }

    /// <summary>Tope de venta en adultos, no la ocupación de una reserva concreta.</summary>
    public int MaxAdults { get; set; }

    /// <summary>Plazas extra para menores (sofá cama, cuna).</summary>
    public int MaxChildren { get; set; }

    public int? AreaSqm { get; set; }
    public UnitStatus Status { get; set; } = UnitStatus.Active;

    /// <summary>
    /// Token de la ruta pública <c>/api/ical/{unitId}/{token}.ics</c>.
    /// </summary>
    public string? IcalExportToken { get; set; }

    /// <summary>Una unidad con historial no se borra: se marca.</summary>
    public bool IsDeleted { get; set; }

    public byte[]? RowVersion { get; set; }

    public Category? Category { get; set; }
    public Subcategory? Subcategory { get; set; }
    public ICollection<UnitImage> Images { get; set; } = [];
    public ICollection<UnitAmenity> Amenities { get; set; } = [];
}

/// <summary>Una feria o fecha fuerte de la zona, anotada a mano. Los festivos se calculan.</summary>
public class LocalEvent
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = "";
    public DateOnly StartDate { get; set; }

    /// <summary>El último día, <b>incluido</b>.</summary>
    public DateOnly ThroughDate { get; set; }

    public DemandLevel Demand { get; set; } = DemandLevel.Medium;
    public string? Place { get; set; }

    /// <summary>Lo que anuncian, ej. «Música, comida y artesanías».</summary>
    public string? Details { get; set; }

    /// <summary>Dónde se anunció.</summary>
    public string? SourceUrl { get; set; }
}

/// <summary>Una publicación del plan que ya se hizo. Los festivos se calculan, por eso la fecha fuerte va por nombre y día.</summary>
public class PostPlanMark
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary>Vacío si es un festivo.</summary>
    public Guid? LocalEventId { get; set; }

    public string SeasonName { get; set; } = "";
    public DateOnly SeasonStart { get; set; }
    public PostStep Step { get; set; }
    public Guid DoneByUserId { get; set; }
    public DateTime DoneAtUtc { get; set; }
}

/// <summary>Un alojamiento de la zona con el que el dueño se compara.</summary>
public class Competitor
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = "";

    /// <summary>Lo que cobra por una noche de fin de semana.</summary>
    public decimal WeekendPrice { get; set; }

    public DateTime PriceSeenAtUtc { get; set; }

    /// <summary>Cómo lo identifica el proveedor de precios. Vacío, el precio se escribe a mano.</summary>
    public string? SourceToken { get; set; }

    /// <summary>La última vez que se consultó, con o sin precio.</summary>
    public DateTime? CheckedAtUtc { get; set; }
}

/// <summary>El enlace a una publicación de la zona que alguien guardó. El video se queda en su red.</summary>
public class ZonePost
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public SocialNetwork Network { get; set; }

    /// <summary>La dirección ya limpia, sin lo que añaden las redes al compartir.</summary>
    public string Url { get; set; } = "";

    /// <summary>De qué trata, ej. «Fogata».</summary>
    public string? Topic { get; set; }

    public string? Note { get; set; }

    /// <summary>Si la publicó el propio alojamiento.</summary>
    public bool IsOwn { get; set; }

    public Guid? CompetitorId { get; set; }
    public DateOnly PostedOn { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

/// <summary>Una cuenta o un hashtag que conviene revisar.</summary>
public class FollowedSource
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public SocialNetwork Network { get; set; }

    /// <summary>Sin la arroba ni la almohadilla.</summary>
    public string Handle { get; set; } = "";

    public bool IsHashtag { get; set; }
}

/// <summary>Lo que el dueño decidió sobre una idea de precio.</summary>
public class PriceDecision
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid UnitId { get; set; }
    public PriceIdeaKind Kind { get; set; }

    /// <summary>Primera noche.</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>El día de salida: su noche no cuenta.</summary>
    public DateOnly EndDate { get; set; }

    /// <summary>Lo que costaban todas esas noches antes de decidir.</summary>
    public decimal PreviousAmount { get; set; }

    public decimal PricePerNight { get; set; }
    public bool IsApproved { get; set; }

    /// <summary>La regla de tarifa que se creó al aprobar. Sin llave foránea: la regla se puede borrar desde su pantalla.</summary>
    public Guid? RateRuleId { get; set; }

    public Guid DecidedByUserId { get; set; }
    public DateTime DecidedAtUtc { get; set; }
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
    public TimeOnly? CheckInTime { get; set; }

    /// <summary>Hora de salida pactada. <c>null</c> = la de la casa, <see cref="Property.CheckOutTime"/>.</summary>
    public TimeOnly? CheckOutTime { get; set; }

    public int Adults { get; set; }
    public int Children { get; set; }
    public BookingStatus Status { get; set; }
    public string Currency { get; set; } = "MXN";

    public decimal SubtotalAmount { get; set; }
    public decimal AddonsAmount { get; set; }
    public decimal DiscountAmount { get; set; }
    public decimal TaxAmount { get; set; }

    /// <summary>El impuesto de hospedaje que se sumó al precio. Con el incluido es <c>0</c>.</summary>
    public decimal LodgingTaxAmount { get; set; }

    /// <summary>La tasa de <see cref="TaxAmount"/> al reservar, en por ciento. <c>null</c> = reserva vieja de la que no se pudo saber.</summary>
    public decimal? TaxRatePercent { get; set; }

    /// <summary>La tasa de <see cref="LodgingTaxAmount"/> al reservar, en por ciento.</summary>
    public decimal? LodgingTaxPercent { get; set; }

    /// <summary>La parte del hospedaje que eran alimentos al reservar, sin IVA. No paga impuesto de hospedaje.</summary>
    public decimal MealsAmount { get; set; }

    /// <summary>
    /// Los pedidos de servicio entregados con cargo a la estancia.
    /// </summary>
    public decimal ServicesAmount { get; set; }

    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }

    public string? SpecialRequests { get; set; }

    /// <summary>El idioma de sus correos. <c>null</c> = el del alojamiento.</summary>
    public string? LanguageCode { get; set; }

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

    /// <summary>
    /// La estancia del folio. <c>null</c> en un cobro del restaurante a un
    /// comensal externo, que lleva <see cref="TableCheckId"/>.
    /// </summary>
    public Guid? BookingId { get; set; }

    /// <summary>La cuenta de mesa que paga, si el cobro es del restaurante.</summary>
    public Guid? TableCheckId { get; set; }

    /// <summary>El evento privado que paga, si el cobro es de un evento.</summary>
    public Guid? InquiryId { get; set; }

    public PaymentProvider Provider { get; set; }

    /// <summary>Id del evento del proveedor. Da idempotencia al webhook.</summary>
    public string? ProviderEventId { get; set; }

    public string? ProviderPaymentRef { get; set; }

    /// <summary>
    /// El cobro que este movimiento revierte. Solo tiene valor en las filas
    /// <see cref="PaymentType.Refund"/>; en un cobro es <c>null</c>.
    /// </summary>
    public Guid? RefundsPaymentId { get; set; }

    /// <summary>Motivo breve del reembolso. Solo en filas de reembolso.</summary>
    public string? RefundReason { get; set; }

    public PaymentType PaymentType { get; set; }
    public decimal Amount { get; set; }
    public string Currency { get; set; } = "MXN";
    public PaymentStatus Status { get; set; }

    /// <summary>Quien autorizó el reembolso con su PIN, distinto de quien lo pidió. Solo en reembolsos hechos desde Pagos.</summary>
    public Guid? ApprovedByUserId { get; set; }

    /// <summary><c>null</c> si fue webhook; el staff si se cobró en recepción.</summary>
    public Guid? RecordedByUserId { get; set; }

    public DateTime PaidAtUtc { get; set; }

    /// <summary>
    /// El turno de caja que estaba abierto cuando recepción registró el movimiento.
    /// </summary>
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
