using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;


/// <summary>Una bodega o punto de resguardo del hotel.</summary>
public class StorageRack
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary><c>Bodega Principal</c>, <c>Bell Desk</c>, <c>Cuarto Frágil</c>.</summary>
    public string Area { get; set; } = "";

    /// <summary><c>Rack A</c>, <c>Mostrador</c>, <c>VIP</c>.</summary>
    public string Name { get; set; } = "";

    /// <summary>Bultos que caben, no folios.</summary>
    public int Capacity { get; set; }

    public bool IsActive { get; set; } = true;
    public bool IsDeleted { get; set; }
}

/// <summary>
/// Un tag físico grabado del pool del mostrador.
/// </summary>
public class LuggageTag
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary><c>TAG-07</c>. Único dentro de la propiedad.</summary>
    public string Code { get; set; } = "";

    /// <summary>
    /// Etiqueta de equipaje o pulsera. Solo las de equipaje forman el pool del guardaequipaje.
    /// </summary>
    public TagKind Kind { get; set; } = TagKind.Luggage;

    /// <summary>
    /// El UID grabado en el chip, <c>04:A2:9F:1C:8B:07:D7</c>. <c>null</c> mientras no se haya leído.
    /// </summary>
    public string? Uid { get; set; }

    /// <summary><c>Acrílico</c>, <c>PLA / 3D</c>, <c>Silicón</c>.</summary>
    public string Material { get; set; } = "";

    /// <summary>
    /// El estado físico: bien, dañado, extraviado o dado de baja.
    /// </summary>
    public TagCondition Condition { get; set; } = TagCondition.Ok;
}

/// <summary>
/// Una pulsera puesta a alguien de una estancia. Está puesta mientras no
/// tenga devolución; libre o puesta se deriva de aquí, no se guarda en el tag.
/// </summary>
public class WristbandAssignment
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    public Guid LuggageTagId { get; set; }
    public Guid BookingId { get; set; }

    /// <summary>A quién se le puso; <c>null</c> es el titular o alguien sin nombre capturado.</summary>
    public Guid? BookingGuestId { get; set; }

    public DateTime AssignedAtUtc { get; set; }
    public Guid? AssignedByUserId { get; set; }

    public DateTime? ReturnedAtUtc { get; set; }
    public Guid? ReturnedByUserId { get; set; }

    public LuggageTag? Tag { get; set; }
    public Booking? Booking { get; set; }
    public BookingGuest? Guest { get; set; }
}

/// <summary>
/// Una limpieza de una unidad, desde que queda pendiente hasta que está lista. Sin <see cref="ReadyAtUtc"/> sigue abierta.
/// </summary>
public class UnitCleaning
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid UnitId { get; set; }

    /// <summary>La estancia cuya salida la dejó pendiente; <c>null</c> si se pidió a mano.</summary>
    public Guid? BookingId { get; set; }

    public DateTime DirtyAtUtc { get; set; }

    public DateTime? StartedAtUtc { get; set; }
    public Guid? StartedByUserId { get; set; }

    public DateTime? ReadyAtUtc { get; set; }
    public Guid? ReadyByUserId { get; set; }

    public byte[]? RowVersion { get; set; }
}

/// <summary>Un folio de guardaequipaje: lo que un huésped dejó de una vez.</summary>
public class LuggageTicket
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary><c>EQ-0048</c>. Único dentro de la propiedad.</summary>
    public string Code { get; set; } = "";

    public string GuestName { get; set; } = "";
    public string? GuestPhone { get; set; }

    /// <summary>
    /// <c>null</c> si no es un huésped hospedado.
    /// </summary>
    public Guid? BookingId { get; set; }

    /// <summary>Pulsera NFC del huésped, en resorts de todo incluido.</summary>
    public string? WristbandId { get; set; }

    public Guid StorageRackId { get; set; }
    public StorageMoment Moment { get; set; }

    public DateTime ReceivedAtUtc { get; set; }

    /// <summary>Quién lo recibió. <c>null</c> en los folios anteriores a este dato.</summary>
    public Guid? ReceivedByUserId { get; set; }

    /// <summary><c>null</c> mientras el folio siga en bodega.</summary>
    public DateTime? DeliveredAtUtc { get; set; }

    /// <summary>Quién lo entregó. <c>null</c> si sigue en bodega o es anterior a este dato.</summary>
    public Guid? DeliveredByUserId { get; set; }

    /// <summary>
    /// Por qué se entregó incompleto, si se autorizó la excepción.
    /// </summary>
    public string? PartialReason { get; set; }

    public ICollection<LuggagePiece> Pieces { get; set; } = [];

    /// <summary>
    /// La estancia vinculada, si la hay.
    /// </summary>
    public Booking? Booking { get; set; }
}

/// <summary>
/// Un bulto con su tag.
/// </summary>
public class LuggagePiece
{
    public Guid Id { get; set; }
    public Guid LuggageTicketId { get; set; }

    /// <summary>
    /// El código grabado en la etiqueta, copiado.
    /// </summary>
    public string Tag { get; set; } = "";

    public LuggagePieceKind Kind { get; set; }
    public bool IsFragile { get; set; }

    /// <summary><c>Maleta rígida azul</c>.</summary>
    public string? Description { get; set; }

    /// <summary>Cuándo se leyó su tag en la entrega. <c>null</c> mientras siga guardada.</summary>
    public DateTime? VerifiedAtUtc { get; set; }

    public LuggageTicket? Ticket { get; set; }
}


/// <summary>Un objeto que alguien del personal encontró olvidado.</summary>
public class LostItem
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary><c>OP-0112</c>. Único dentro de la propiedad; va impreso en el QR de la bolsa.</summary>
    public string Code { get; set; } = "";

    public string Description { get; set; } = "";
    public Guid CategoryId { get; set; }

    /// <summary>Opcional: no todas las categorías se dividen.</summary>
    public Guid? SubcategoryId { get; set; }

    public Category? Category { get; set; }
    public Subcategory? Subcategory { get; set; }

    public bool IsHighValue { get; set; }

    /// <summary>La unidad donde apareció. <c>null</c> si fue en un área común.</summary>
    public Guid? UnitId { get; set; }

    /// <summary>
    /// El área común donde apareció. <c>null</c> si fue en una unidad.
    /// </summary>
    public string? Area { get; set; }

    /// <summary>Quién del personal lo encontró. Texto libre, como lo apunta recepción.</summary>
    public string FoundBy { get; set; } = "";

    public DateTime FoundAtUtc { get; set; }

    /// <summary>30, 60 o 90 días. El vencimiento se calcula, no se guarda.</summary>
    public int RetentionDays { get; set; }

    /// <summary><c>Estante B · Bolsa 12</c> o <c>Caja Fuerte</c>.</summary>
    public string StorageLocation { get; set; } = "";

    /// <summary>La estancia de quien probablemente lo olvidó. <c>null</c> si no se sabe.</summary>
    public Guid? BookingId { get; set; }

    public DateTime? NotifiedAtUtc { get; set; }
    public NotifyChannel? NotifyChannel { get; set; }
    public string? NotificationMessage { get; set; }

    public DateTime? ClaimedAtUtc { get; set; }
    public LostItemDelivery? DeliveryMethod { get; set; }
    public string? ReceivedBy { get; set; }

    /// <summary>Identificación de quien recogió, o número de guía si se envió.</summary>
    public string? ReceiverIdentification { get; set; }

    public string? ClaimNotes { get; set; }

    public DateTime? DisposedAtUtc { get; set; }

    /// <summary>Obligatorio al descartar: dónde acabó el objeto y quién lo autorizó.</summary>
    public string? DisposalReason { get; set; }

    public Unit? Unit { get; set; }
    public Booking? Booking { get; set; }
    public LostItemPhoto? Photo { get; set; }
}

/// <summary>
/// La foto de un objeto perdido.
/// </summary>
public class LostItemPhoto
{
    /// <summary>Es a la vez la PK y la FK: una foto por objeto.</summary>
    public Guid LostItemId { get; set; }

    /// <summary><c>image/jpeg</c>, <c>image/png</c>, <c>image/webp</c> o <c>image/svg+xml</c>.</summary>
    public string ContentType { get; set; } = "";

    /// <summary>Los bytes de antes de Cloudinary, hasta que el arranque los sube. Lo nuevo no los escribe.</summary>
    public byte[]? Data { get; set; }

    /// <summary>El <c>public_id</c> de Cloudinary, de tipo privado.</summary>
    public string? PublicId { get; set; }

    public LostItem? Item { get; set; }
}


/// <summary>Un lector o una impresora del mostrador.</summary>
public class Peripheral
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public string Name { get; set; } = "";

    /// <summary><c>ACR122U</c>, <c>POS-80 · ESC/POS</c>.</summary>
    public string Model { get; set; } = "";

    public DeviceKind Kind { get; set; }
    public DeviceConnection Connection { get; set; }

    /// <summary>Solo para <see cref="DeviceConnection.Network"/>. Una IPv4 de la red local.</summary>
    public string? IpAddress { get; set; }

    public int? Port { get; set; }

    /// <summary><c>Recepción</c>, <c>Bell Desk</c>, <c>Restaurante</c>, <c>Almacén</c>.</summary>
    public string Station { get; set; } = "";

    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Si la última prueba salió bien. <c>null</c> si nunca se probó.
    /// </summary>
    public bool? LastProbeOk { get; set; }

    public DateTime? LastHeartbeatAtUtc { get; set; }

    /// <summary>Usos registrados en <see cref="UsageDate"/>. Se reinicia al cambiar de día.</summary>
    public int UsageCount { get; set; }

    public DateOnly? UsageDate { get; set; }
}

/// <summary>Una placa QR/NFC fija: en una puerta, una mesa o el lobby.</summary>
public class FixedPlate
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary><c>PLC-SUIT-01</c>. Único dentro de la propiedad.</summary>
    public string Code { get; set; } = "";

    public PlateAction Action { get; set; }
    public PlateLocation LocationKind { get; set; }

    /// <summary><c>Suite Aura</c>, <c>Brasa &amp; Mar · Mesa 04</c>.</summary>
    public string Location { get; set; } = "";

    /// <summary>
    /// A dónde lleva: una ruta local (<c>/guest/suite-aura</c>) o una URL HTTPS.
    /// </summary>
    public string TargetPath { get; set; } = "";

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
}


/// <summary>Un insumo del almacén: café, jabón, toallas, leña.</summary>
public class SupplyItem
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    public string Name { get; set; } = "";

    /// <summary><c>INS-013</c>. Único dentro de la propiedad, también entre los inactivos.</summary>
    public string Sku { get; set; } = "";

    public Guid CategoryId { get; set; }

    /// <summary>Opcional: no todas las categorías se dividen.</summary>
    public Guid? SubcategoryId { get; set; }
    public StockMeasure Measure { get; set; }
    public StockPlace Place { get; set; }

    /// <summary>
    /// Existencia actual.
    /// </summary>
    public decimal Stock { get; set; }

    public decimal Minimum { get; set; }

    /// <summary>Costo de referencia: el de la última compra. <c>null</c> si nunca se supo.</summary>
    public decimal? UnitCost { get; set; }

    public string Supplier { get; set; } = "";

    /// <summary>Desactivar no borra: el historial sigue nombrando el insumo.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>
    /// Contador de concurrencia: sube con cada cambio.
    /// </summary>
    public long Version { get; set; } = 1;

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    public Category? Category { get; set; }
    public Subcategory? Subcategory { get; set; }
}

/// <summary>
/// Un cambio de existencia: entrada, salida o conteo.
/// </summary>
public class SupplyMovement
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid SupplyItemId { get; set; }

    public StockMovementType Type { get; set; }
    public DateTime AtUtc { get; set; }

    public decimal Before { get; set; }
    public decimal After { get; set; }

    public StockArea Area { get; set; }

    /// <summary>La unidad de alojamiento a la que salió, si se dijo.</summary>
    public Guid? UnitId { get; set; }

    public string Reference { get; set; } = "";
    public string Notes { get; set; } = "";

    /// <summary>Quién lo registró. <c>null</c> si no lo registró nadie del equipo.</summary>
    public Guid? StaffUserId { get; set; }

    /// <summary>El nombre de quien lo registró, tal como se llamaba entonces.</summary>
    public string StaffName { get; set; } = "";

    public string ItemName { get; set; } = "";
    public string ItemSku { get; set; } = "";
    public string ItemCategory { get; set; } = "";
    public CategoryTone ItemCategoryTone { get; set; }
    public StockMeasure ItemMeasure { get; set; }

    /// <summary>Costo unitario de la compra. Solo en entradas que son compra.</summary>
    public decimal? PurchaseUnitCost { get; set; }

    /// <summary>El costo de referencia que tenía el insumo antes de esta compra.</summary>
    public decimal? PreviousUnitCost { get; set; }

    /// <summary>Cómo se pagó. Su presencia es lo que hace de una entrada una compra.</summary>
    public StockPayment? Payment { get; set; }

    public SupplyItem? Item { get; set; }
    public Unit? Unit { get; set; }
}


/// <summary>La conversación de una estancia. Una por reserva.</summary>
public class GuestConversation
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid BookingId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime LastMessageAtUtc { get; set; }

    /// <summary>Hasta cuándo leyó el personal. Lo posterior del huésped cuenta como no leído.</summary>
    public DateTime? StaffReadAtUtc { get; set; }

    /// <summary>Hasta cuándo leyó el huésped.</summary>
    public DateTime? GuestReadAtUtc { get; set; }

    public Booking? Booking { get; set; }
    public ICollection<GuestMessage> Messages { get; set; } = [];
}

/// <summary>Un mensaje del chat.</summary>
public class GuestMessage
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid ConversationId { get; set; }

    public ChatAuthor Author { get; set; }

    /// <summary>Nota interna: solo la ve el personal, nunca el huésped.</summary>
    public bool IsInternal { get; set; }

    public Guid? StaffUserId { get; set; }

    /// <summary>Nombre del personal tal como se llamaba al escribir. Vacío si escribió el huésped.</summary>
    public string StaffName { get; set; } = "";

    public string Body { get; set; } = "";
    public DateTime SentAtUtc { get; set; }

    public GuestConversation? Conversation { get; set; }
}

/// <summary>
/// El hilo de una estancia ya cerrada, en un solo bloque.
/// </summary>
public class GuestConversationArchive
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid BookingId { get; set; }

    public DateTime OpenedAtUtc { get; set; }
    public DateTime ClosedAtUtc { get; set; }
    public int MessageCount { get; set; }

    public byte[] Transcript { get; set; } = [];

    public Booking? Booking { get; set; }
}

/// <summary>
/// El PIN con el que el huésped entra al portal. Uno por reserva.
/// </summary>
public class GuestPortalAccess
{
    public Guid BookingId { get; set; }
    public Guid PropertyId { get; set; }

    public string PinHash { get; set; } = "";

    /// <summary>
    /// Cuándo se emitió el PIN vigente.
    /// </summary>
    public DateTime IssuedAtUtc { get; set; }

    public int FailedAttempts { get; set; }
    public DateTime? LockedUntilUtc { get; set; }

    public Booking? Booking { get; set; }
}


/// <summary>Un pedido de servicio de una estancia.</summary>
public class ServiceOrder
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid BookingId { get; set; }

    /// <summary>El folio legible: <c>SRV-0012</c>. Único por propiedad.</summary>
    public string Code { get; set; } = "";

    /// <summary>El comando del cliente, para que un reintento no duplique.</summary>
    public Guid CommandId { get; set; }

    public ServiceOrderChannel Channel { get; set; }
    public ServiceOrderBilling Billing { get; set; }
    public ServiceOrderState State { get; set; }

    /// <summary>Lo que escribió quien pidió. Nunca lo rellena el personal por él.</summary>
    public string Notes { get; set; } = "";

    /// <summary>Hora de entrega pactada, si se pidió para más tarde.</summary>
    public DateTime? ScheduledAtUtc { get; set; }

    /// <summary>
    /// Suma de las líneas, congelada al crear el pedido.
    /// </summary>
    public decimal Total { get; set; }

    /// <summary>
    /// El folio al que se cargó, cuando se entregó con cargo a la estancia.
    /// </summary>
    public string? ChargeReference { get; set; }

    /// <summary>El cobro de <c>core.Payments</c>, si se pagó al entregar.</summary>
    public Guid? PaymentId { get; set; }

    /// <summary>Quién lo levantó, si lo levantó el personal. El portal no tiene usuario.</summary>
    public Guid? CreatedByUserId { get; set; }

    /// <summary>Quién lo entregó o lo canceló.</summary>
    public Guid? ClosedByUserId { get; set; }

    public string? CancelReason { get; set; }

    /// <summary>
    /// Por qué se anuló una entrega ya cargada. Solo en <see cref="ServiceOrderState.Reversed"/>.
    /// </summary>
    public string? ReverseReason { get; set; }

    /// <summary>Quién anuló la entrega. Lo exige la autorización crítica de Pagos.</summary>
    public Guid? ReversedByUserId { get; set; }

    /// <summary>
    /// El reembolso de <c>core.Payments</c>, si la entrega se había cobrado.
    /// </summary>
    public Guid? RefundPaymentId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public DateTime? ReversedAtUtc { get; set; }

    /// <summary>
    /// Testigo de concurrencia.
    /// </summary>
    public byte[] RowVersion { get; set; } = [];

    public Booking? Booking { get; set; }
    public Payment? Payment { get; set; }
    public ICollection<ServiceOrderLine> Lines { get; set; } = [];
}

/// <summary>Una línea de un pedido, con el precio que tenía al pedirse.</summary>
public class ServiceOrderLine
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid ServiceOrderId { get; set; }

    /// <summary>La clave del catálogo. Copia y no FK: el catálogo puede dejar de tenerla.</summary>
    public string CatalogKey { get; set; } = "";

    /// <summary>El nombre con el que se pidió.</summary>
    public string Name { get; set; } = "";

    /// <summary>El nombre que tenía la categoría al pedirse. Copia: renombrarla no cambia el historial.</summary>
    public string Category { get; set; } = "";

    public CategoryTone CategoryTone { get; set; }

    /// <summary>Quién lo prepara: cocina, spa, mantenimiento.</summary>
    public string Area { get; set; } = "";

    /// <summary>La persona del área que se hace cargo, si se eligió a alguien.</summary>
    public Guid? AssignedToUserId { get; set; }

    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }

    /// <summary>Precio por cantidad, congelado igual que el precio.</summary>
    public decimal LineTotal { get; set; }

    public ServiceOrder? Order { get; set; }
}

/// <summary>
/// Un servicio que el huésped puede pedir en su estancia: spa, asistencia o
/// mantenimiento.
/// </summary>
public class ServiceCatalogItem
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Lo que lee el huésped debajo del nombre.</summary>
    public string? Description { get; set; }

    public Guid CategoryId { get; set; }

    /// <summary>Opcional: no todas las categorías se dividen.</summary>
    public Guid? SubcategoryId { get; set; }

    public Category? Category { get; set; }
    public Subcategory? Subcategory { get; set; }

    /// <summary>El nombre del área que lo atiende. Manda <see cref="AreaId"/>; esto cubre a los servicios que aún no la eligieron de la lista.</summary>
    public string Area { get; set; } = "";

    /// <summary>El área que lo atiende, de las que el negocio tiene en Categorías.</summary>
    public Guid? AreaId { get; set; }

    public Category? AreaCategory { get; set; }

    /// <summary>Cero es gratuito: las asistencias no generan cargo.</summary>
    public decimal Price { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>El orden dentro de su categoría, de menor a mayor.</summary>
    public int SortOrder { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
