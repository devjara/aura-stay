namespace AuraStay.Web.Common.Domain;

// Enums canónicos del dominio, compartidos por todos los módulos.
//
// Viven aquí y no dentro de un slice porque los cruzan: la misma lista de
// estados la usan Reservaciones, Reportes, Notificaciones y las APIs públicas.
//
// Se persisten como CADENA, nunca como entero. El mapa está en
// Common/Persistence/EnumMaps.cs y es la única fuente de verdad; la sección 9
// de staydatabase.md documenta esas mismas cadenas. Por eso los valores
// numéricos de estos enums no significan nada: renumerarlos no reinterpreta
// datos guardados. Lo que no se puede cambiar sin migración de datos son las
// cadenas.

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
    Manual
}

/// <summary>
/// Motivo de un bloqueo manual.
/// </summary>
/// <remarks>
/// <see cref="Internal"/> es el que da sentido a <c>ExportToIcal = false</c>:
/// cortesías, staff e inventario son bloqueos solo contables, y publicarlos en
/// las OTAs regalaría disponibilidad que sí existe.
/// </remarks>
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
    /// <remarks>
    /// No lo pone una persona, lo escribe la sincronización iCal. Vive en la
    /// misma tabla que los bloqueos manuales a propósito: así la
    /// disponibilidad, el calendario y el reporte de ocupación ya lo
    /// respetan sin tocar ni una consulta. Lo que sí lo distingue es que
    /// nace con <c>ExportToIcal = false</c>: reexportarlo a la OTA de la que
    /// vino le devolvería su propia reserva como si fuera nuestra.
    /// </remarks>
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
    Refund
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
    Corporate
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
/// <remarks>
/// <para>
/// <b>Solo adulto o menor, y no se usa para ninguna decisión automática.</b>
/// Es lo que un coordinador anota de un invitado para organizar el evento:
/// cuántos menús infantiles, cuántas tronas, cuántos asientos de adulto. Nada
/// en el sistema cobra, restringe ni calcula a partir de esto.
/// </para>
/// <para>
/// <b>Aquí había siete clases y se retiraron.</b> Distinguían sexo y edad
/// —mujer, hombre, abuela, abuelo, niña, niño y sin especificar—. El hotel no
/// tiene por qué clasificar por su sexo a los invitados de un cliente: mucha
/// gente es susceptible a cómo se la etiqueta, y la lista de una boda es
/// justo donde más incomoda. Ninguna de esas seis distinciones decidía nada
/// que la operación necesite.
/// </para>
/// <para>
/// <b><see cref="Adult"/> es el valor por defecto</b>, y no por descarte: la
/// inmensa mayoría de cualquier lista lo es, así que es el que ahorra clics
/// al capturar noventa nombres. El que se marca a mano es el menor, que es el
/// que cambia algo.
/// </para>
/// <para>
/// Se usa en un solo sitio: la lista de invitados de Solicitudes privadas.
/// </para>
/// </remarks>
public enum EventGuestKind
{
    /// <summary>Un adulto: el caso normal y el valor por defecto.</summary>
    Adult,

    /// <summary>Un menor: menús infantiles, tronas y asientos.</summary>
    Minor
}

public enum MealPeriod
{
    Breakfast,
    Lunch,
    Dinner
}

public enum TableStatus
{
    Pending,
    Confirmed,
    Seated,
    Cancelled,
    NoShow
}

/// <summary>Qué es cada bulto que se recibe en el guardaequipaje.</summary>
/// <remarks>
/// Vive aquí y no en el slice porque se persiste: es la columna
/// <c>ops.LuggagePieces.Kind</c>. La misma precaución que
/// <see cref="TableStatus"/>.
/// </remarks>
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

/// <summary>De qué tipo es un objeto olvidado.</summary>
/// <remarks>
/// <see cref="Documents"/> incluye cartera, pasaporte y tarjetas: lo que se
/// trata como valor aunque nadie marque «alto valor».
/// </remarks>
public enum LostItemCategory
{
    Electronics,
    Documents,
    Clothing,
    Jewelry,
    Other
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

/// <summary>
/// Días de la semana de una regla de tarifa, como máscara de bits.
/// </summary>
/// <remarks>
/// <b>Lunes es el bit 0.</b> Nunca convertir desde <see cref="DayOfWeek"/> con
/// un desplazamiento directo: en .NET <c>Sunday = 0</c>, así que
/// <c>1 &lt;&lt; (int)dow</c> rota la máscara un día entero y cobra la tarifa
/// del día equivocado sin fallar nada. Para eso está <see cref="RuleDaysMask.Of"/>.
/// </remarks>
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

// ─────────────────────── ops: insumos y almacén ───────────────────────
//
// Los mismos miembros, en el mismo orden, que los enums de la pantalla
// (Features/Hospitality/Supplies/Models). Nombres distintos a propósito: un
// tipo de dominio no se llama como uno de vista. Una prueba compara los
// nombres de cada par, que es lo que permite convertir entre ellos.

/// <summary>Familia de un insumo del almacén.</summary>
public enum StockCategory
{
    Food,
    Cleaning,
    Linen,
    Maintenance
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
/// <remarks>
/// Clasifica el gasto, nada más: no es un cobro de <c>core.Payments</c> ni
/// un asiento de caja.
/// </remarks>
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

// ─────────────────────── Pedidos de Atención al huésped ───────────────────────
//
// Los enums de la pantalla (`CareState`, `CareChannel`, `CareBilling`,
// `CareCategory`) se quedan donde están: son el modelo de vista que ya usan el
// panel y el portal. Estos son los que se escriben en `ops.ServiceOrders`, y
// viven aquí porque una entidad no puede depender de una carpeta de Features.

/// <summary>En qué va un pedido de servicio a la unidad.</summary>
/// <remarks>
/// <c>Cancelled</c> y <c>Reversed</c> son terminales; <c>Delivered</c> solo
/// sale hacia <c>Reversed</c>. Deshacer una entrega es devolver dinero: lo
/// hace otra operación, con autorización crítica, que retira el cargo del
/// folio y reembolsa el cobro en la misma transacción.
/// </remarks>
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
/// <remarks>
/// <c>Room</c> suma al folio de la reserva al entregar; <c>OnDelivery</c>
/// escribe además el cobro en <c>core.Payments</c>, así que el saldo no se
/// mueve; <c>Free</c> no toca dinero.
/// </remarks>
public enum ServiceOrderBilling
{
    Room,
    OnDelivery,
    Free
}

/// <summary>De qué es la línea de un pedido, para repartir el trabajo.</summary>
public enum ServiceCategory
{
    Food,
    Spa,
    Assistance,
    Maintenance
}

// ─────────────────────────── Turnos y cortes de caja ───────────────────────────
//
// El modelo de la pantalla (`CashCutKind`) vive en Features; estos son los que
// se escriben en `ops.CashShifts` y `ops.CashCuts`.

/// <summary>Si el turno de caja sigue recibiendo dinero.</summary>
/// <remarks>
/// Solo un turno abierto por propiedad, y lo sostiene un índice filtrado: dos
/// cajas abiertas a la vez harían que un cobro no supiera a cuál pertenece.
/// </remarks>
public enum CashShiftStatus
{
    Open,
    Closed
}

/// <summary>Qué clase de corte es.</summary>
/// <remarks>
/// <c>Partial</c> (corte X) cuenta y deja el turno abierto; <c>Final</c>
/// (corte Z) cuenta y lo cierra.
/// </remarks>
public enum CashCutType
{
    Partial,
    Final
}

/// <summary>Las imágenes de la marca del negocio: sus logos y su portada.</summary>
/// <remarks>
/// Todas viven en <c>core.PropertyLogos</c>, una por forma. El nombre se quedó
/// de cuando solo había logos.
/// </remarks>
public enum LogoVariant
{
    /// <summary>Horizontal: el menú lateral abierto y la cabecera.</summary>
    Wide,

    /// <summary>
    /// Cuadrado: el menú contraído, el icono de la pestaña y el centro de los
    /// códigos QR.
    /// </summary>
    Square,

    /// <summary>
    /// El logo a una tinta para las impresoras térmicas, cuando el negocio no
    /// quiere el que se saca solo del cuadrado. Solo PNG.
    /// </summary>
    Monochrome,

    /// <summary>La portada propia del login, hasta 4 MB.</summary>
    Cover
}
