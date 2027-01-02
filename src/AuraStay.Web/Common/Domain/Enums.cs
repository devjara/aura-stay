namespace AuraStay.Web.Common.Domain;


/// <summary>Estado de una reserva.</summary>
public enum BookingStatus
{
    Pending,
    Confirmed,
    CheckedIn,
    CheckedOut,
    Cancelled
}

/// <summary>Canal por el que entró la reserva.</summary>
public enum BookingSource
{
    WebDirect,
    BookingIcal,
    AirbnbIcal,
    Manual,
    Expedia
}

/// <summary>
/// Motivo de un bloqueo manual.
/// </summary>
public enum BlockKind
{
    Maintenance,
    DeepCleaning,
    OwnerUse,
    Internal,
    PrivateEvent,
    SeasonalClosure,

    /// <summary>
    /// Fechas traídas del calendario de una OTA.
    /// </summary>
    ExternalIcal
}

/// <summary>Con quién se cobró.</summary>
public enum PaymentProvider
{
    Stripe,
    MercadoPago,
    Transfer,
    Cash,
    PosTerminal
}

/// <summary>Qué parte del folio cubre el movimiento.</summary>
public enum PaymentType
{
    Deposit,
    Full,
    Balance,
    Refund,

    /// <summary>
    /// Propina de una cuenta del restaurante. No es pago de la estancia: no
    /// suma a <c>Booking.PaidAmount</c>.
    /// </summary>
    Tip
}

public enum PaymentStatus
{
    Pending,
    Succeeded,
    Failed,
    Refunded
}

/// <summary>Cómo se multiplica el precio de un servicio premium.</summary>
public enum AddonPricingType
{
    PerStay,
    PerNight,
    PerGuest
}

public enum DiscountType
{
    Percentage,
    Fixed
}

public enum UnitStatus
{
    Active,
    Maintenance,
    Inactive
}

/// <summary>
/// Rol en el panel. Único enum que se persiste en PascalCase: estas cadenas
/// viajan en el JWT, no en SQL de negocio.
/// </summary>
public enum UserRole
{
    SuperAdmin,
    Admin,
    Staff
}

public enum IcalPlatform
{
    Booking,
    Airbnb,
    Expedia,
    Other
}

public enum SyncStatus
{
    Ok,
    Error
}

public enum PrivateEventType
{
    Wedding,
    Honeymoon,
    PrivateDinner,
    Corporate,
    Quinceanera,
    Birthday,
    Gathering,
    Other
}

public enum InquiryStatus
{
    New,
    InReview,
    Confirmed,
    Discarded
}

/// <summary>
/// Qué clase de persona es un invitado de un evento privado, para la ficha de
/// la lista de invitados.
/// </summary>
public enum EventGuestKind
{
    /// <summary>Un adulto: el caso normal y el valor por defecto.</summary>
    Adult,

    /// <summary>Un menor: menús infantiles, tronas y asientos.</summary>
    Minor
}

public enum TableStatus
{
    Pending,
    Confirmed,
    Seated,
    Cancelled,
    NoShow,

    /// <summary>Llegó sin reserva y espera lugar. No ocupa cupo.</summary>
    Waiting,

    /// <summary>Pagó todo y dejó libre la mesa. No ocupa cupo ni admite más platillos.</summary>
    Released
}

/// <summary>Qué es cada bulto que se recibe en el guardaequipaje.</summary>
public enum LuggagePieceKind
{
    Suitcase,
    Bag,
    Box,
    SportsGear
}

/// <summary>Por qué el huésped deja el equipaje.</summary>
public enum StorageMoment
{
    /// <summary>Llegó antes de que su unidad estuviera lista.</summary>
    PreCheckIn,

    /// <summary>Ya entregó la unidad pero su transporte sale más tarde.</summary>
    PostCheckOut,

    /// <summary>Ni entra ni sale: lo deja unas horas.</summary>
    Temporary
}

/// <summary>Cómo volvió un objeto olvidado a su dueño.</summary>
public enum LostItemDelivery
{
    InPerson,
    Courier
}

/// <summary>Qué es un tag físico del inventario.</summary>
public enum TagKind
{
    /// <summary>Etiqueta que se cuelga de una maleta. Es la única que cuenta para el pool del guardaequipaje.</summary>
    Luggage,

    /// <summary>Pulsera NFC de huésped, en resorts de todo incluido.</summary>
    Wristband
}

/// <summary>
/// El estado físico de un tag. Que esté «en uso» no va aquí: se deduce de los folios abiertos.
/// </summary>
public enum TagCondition
{
    Ok,
    Damaged,
    Lost,
    Retired
}

/// <summary>Qué tipo de aparato es un periférico del mostrador.</summary>
public enum DeviceKind
{
    NfcReader,
    Printer58,
    Printer80,
    QrScanner
}

/// <summary>Cómo se conecta un periférico.</summary>
public enum DeviceConnection
{
    Usb,
    Network,
    Browser
}

/// <summary>Dónde está instalada una placa QR/NFC fija.</summary>
public enum PlateLocation
{
    Accommodation,
    Restaurant,
    CommonArea
}

/// <summary>Qué abre una placa al escanearla.</summary>
public enum PlateAction
{
    DigitalMenu,
    Concierge,
    ResortAgenda
}

public enum NotifyChannel
{
    Email,
    WhatsApp,
    InApp
}

public enum NotifyStatus
{
    Pending,
    Sent,
    Failed
}

/// <summary>Dónde va un correo de la bandeja de salida, desde que se encola hasta que el proveedor confirma.</summary>
public enum EmailStatus
{
    Queued,
    Sent,
    Delivered,
    Bounced,
    Complained,
    Failed,
    Suppressed
}

/// <summary>Cómo va la verificación del dominio propio de una propiedad en el proveedor.</summary>
public enum EmailDomainStatus
{
    Pending,
    Verified,
    Failed
}

/// <summary>
/// Días de la semana de una regla de tarifa, como máscara de bits.
/// </summary>
[Flags]
public enum RuleDaysMask : byte
{
    None = 0,

    Monday = 1 << 0,
    Tuesday = 1 << 1,
    Wednesday = 1 << 2,
    Thursday = 1 << 3,
    Friday = 1 << 4,
    Saturday = 1 << 5,
    Sunday = 1 << 6,

    All = Monday | Tuesday | Wednesday | Thursday | Friday | Saturday | Sunday
}

public static class RuleDaysMaskExtensions
{
    /// <summary>
    /// Bit que corresponde a un día de .NET, con el desplazamiento corregido.
    /// </summary>
    public static RuleDaysMask Of(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => RuleDaysMask.Monday,
        DayOfWeek.Tuesday => RuleDaysMask.Tuesday,
        DayOfWeek.Wednesday => RuleDaysMask.Wednesday,
        DayOfWeek.Thursday => RuleDaysMask.Thursday,
        DayOfWeek.Friday => RuleDaysMask.Friday,
        DayOfWeek.Saturday => RuleDaysMask.Saturday,
        DayOfWeek.Sunday => RuleDaysMask.Sunday,
        _ => RuleDaysMask.None
    };

    /// <summary>La máscara cubre ese día de la semana.</summary>
    public static bool Includes(this RuleDaysMask mask, DayOfWeek day) =>
        (mask & Of(day)) != RuleDaysMask.None;
}


/// <summary>En qué se cuenta un insumo. Queda fija tras el primer movimiento.</summary>
public enum StockMeasure
{
    Piece,
    Bottle,
    Liter,
    Kilogram,
    Box,
    Package,
    Load
}

/// <summary>Dónde se guarda físicamente un insumo.</summary>
public enum StockPlace
{
    General,
    Kitchen,
    Cleaning,
    Reception
}

/// <summary>Entrada, salida o conteo físico.</summary>
public enum StockMovementType
{
    Entry,
    Exit,
    Count
}

/// <summary>Hacia dónde sale o de dónde viene un movimiento.</summary>
public enum StockArea
{
    Kitchen,
    Cleaning,
    Units,
    Maintenance,
    Reception,
    Purchase,
    Count
}

/// <summary>
/// Cómo se pagó una compra de insumos.
/// </summary>
public enum StockPayment
{
    Cash,
    Transfer,
    Card,
    Courtesy
}

/// <summary>Quién escribió un mensaje del chat de Atención al huésped.</summary>
public enum ChatAuthor
{
    Guest,
    Staff,
    System
}


/// <summary>En qué va un pedido de servicio a la unidad.</summary>
public enum ServiceOrderState
{
    Received,
    InProgress,
    Delivered,
    Cancelled,

    /// <summary>Se entregó y se cargó, y después se anuló con reembolso.</summary>
    Reversed
}

/// <summary>Por dónde llegó el pedido.</summary>
public enum ServiceOrderChannel
{
    /// <summary>Lo pidió el huésped desde el portal con su PIN.</summary>
    Portal,

    /// <summary>Lo levantó recepción por teléfono o en persona.</summary>
    Phone
}

/// <summary>Cómo se paga un pedido.</summary>
public enum ServiceOrderBilling
{
    Room,
    OnDelivery,
    Free
}


/// <summary>Si el turno de caja sigue recibiendo dinero.</summary>
public enum CashShiftStatus
{
    Open,
    Closed
}

/// <summary>De dónde salió el fondo con que se abrió la caja.</summary>
public enum CashFloatSource
{
    Personal,
    Hotel,
    Manual
}

/// <summary>Qué clase de corte es.</summary>
public enum CashCutType
{
    Partial,
    Final
}

/// <summary>Las imágenes de la marca del negocio: sus logos y su portada.</summary>
public enum LogoVariant
{
    /// <summary>Horizontal: el menú lateral abierto y la cabecera.</summary>
    Wide,

    /// <summary>
    /// Cuadrado: el menú contraído, el icono de la pestaña y el centro de los
    /// códigos QR.
    /// </summary>
    Square,

    /// <summary>La portada propia del login, hasta 4 MB.</summary>
    Cover
}

/// <summary>En qué va un platillo de la comanda de una mesa.</summary>
public enum TableLineState
{
    /// <summary>Anotado en la silla, todavía sin mandar a cocina.</summary>
    Pending,

    InKitchen,
    Served,
    Cancelled
}

/// <summary>Cómo se paga una cuenta de la mesa.</summary>
public enum TableCheckBilling
{
    /// <summary>Cargo al folio de un hospedado.</summary>
    Room,

    /// <summary>Con la terminal.</summary>
    Pos,

    Cash
}

/// <summary>Una alergia o dieta marcada en una reserva de mesa.</summary>
public enum DietFlag
{
    Nuts,
    Shellfish,
    Gluten,
    Lactose,
    Vegetarian,
    Vegan
}

/// <summary>Cómo repartió el encargado las propinas.</summary>
public enum TipPayoutMethod
{
    Equal,
    ByChecks,
    Manual
}

/// <summary>Cuánta gente se espera en una fecha fuerte.</summary>
public enum DemandLevel
{
    Medium,
    High
}

/// <summary>La red de una publicación o de una cuenta que se sigue.</summary>
public enum SocialNetwork
{
    Instagram,
    Facebook,
    TikTok
}

/// <summary>Cada publicación del plan de una fecha fuerte.</summary>
public enum PostStep
{
    Announce,
    Show,
    Price,
    LastCall,
    Arrive
}

/// <summary>De dónde sale una idea de precio.</summary>
public enum PriceIdeaKind
{
    Gap,
    Market,
    Fair
}

/// <summary>Cómo cobra el negocio el impuesto de hospedaje, si lo hay.</summary>
public enum LodgingTaxMode
{
    None,

    /// <summary>Ya va dentro del precio: solo se separa en la factura.</summary>
    Included,

    /// <summary>Se suma al precio del hospedaje.</summary>
    Added
}

/// <summary>Qué vende el negocio. De eso depende qué impuestos se le piden.</summary>
public enum BusinessSales { Both, Lodging, Restaurant }

/// <summary>Quién le cobra la noche al huésped que llega por una plataforma.</summary>
public enum PlatformCollection
{
    Hotel,

    /// <summary>La plataforma, que luego le deposita al hotel. Factura el hotel.</summary>
    Platform,

    /// <summary>La plataforma revende la noche y la factura ella.</summary>
    Resale
}

/// <summary>En qué va una factura. Si ya se mandó a timbrar, lo dice <see cref="StampState"/>.</summary>
public enum InvoiceStatus
{
    /// <summary>Guardada y vigente, timbrada o no.</summary>
    Prepared,

    /// <summary>La cuenta vuelve a poder facturarse.</summary>
    Discarded,

    /// <summary>Con un motivo oficial, como se haría una vez emitida.</summary>
    Cancelled
}

/// <summary>En qué va el timbre de una factura preparada.</summary>
public enum StampState
{
    /// <summary>Firmada y en camino.</summary>
    Sending,

    /// <summary>El proveedor no contestó con claridad. Se vuelve a mandar sola.</summary>
    Waiting,

    /// <summary>Ya tiene folio fiscal.</summary>
    Stamped,

    /// <summary>El proveedor dio un motivo. Se puede corregir y volver a mandar.</summary>
    Rejected
}

/// <summary>En qué va la solicitud para cancelar una factura timbrada. La factura sigue vigente hasta <see cref="Cancelled"/>.</summary>
public enum CancelState
{
    /// <summary>Espera a que se timbre la que la sustituye.</summary>
    Held,

    /// <summary>En camino, o recibida y sin respuesta.</summary>
    Sending,

    /// <summary>El cliente tiene que aceptar.</summary>
    Asking,

    /// <summary>El cliente no aceptó, o no contestó a tiempo.</summary>
    Refused,

    /// <summary>El proveedor o el SAT no recibieron la solicitud.</summary>
    Failed,

    /// <summary>No se logró y se decidió dejarla vigente.</summary>
    Kept,

    /// <summary>El SAT confirmó.</summary>
    Cancelled
}

public enum InvoiceType
{
    /// <summary>De una sola cuenta.</summary>
    Invoice,

    /// <summary>Junta las ventas que nadie pidió facturar.</summary>
    Global,

    /// <summary>Resta de otra factura lo que se devolvió.</summary>
    CreditNote
}

/// <summary>Cómo factura el negocio sus eventos privados.</summary>
public enum EventInvoicing
{
    /// <summary>Una sola factura, cuando ya pasó y está pagado.</summary>
    AtEnd,

    /// <summary>Una por cada pago recibido.</summary>
    PerPayment,

    /// <summary>No se facturan desde AuraStay.</summary>
    Never
}

/// <summary>Por dónde se le mandó a un cliente el enlace para sus datos fiscales.</summary>
public enum InvoiceLinkChannel { WhatsApp, Email, Copied }

/// <summary>Desde dónde mandó el cliente sus datos fiscales.</summary>
public enum InvoiceDataOrigin { Portal, Link }

/// <summary>Cada cuánto se junta la factura global.</summary>
public enum InvoicePeriod { Day, Week, Month }
