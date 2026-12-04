using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;

// Entidades del esquema `ops`: la operación del mostrador. Hoy solo el
// guardaequipaje; Objetos perdidos vendrá aquí mismo cuando tenga pantalla.
//
// Va en fichero propio y no en ModuleEntities porque este esquema SÍ tiene
// slice que lo consume —Features/Luggage/Storage—, que es justo la condición
// que aquel fichero pone para separarse.

// ─────────────────────── ops: guardaequipaje ───────────────────────

/// <summary>Una bodega o punto de resguardo del hotel.</summary>
/// <remarks>
/// La capacidad se mide en <b>bultos y no en folios</b>: una familia con seis
/// maletas ocupa seis huecos del rack. Contar folios diría que una bodega de
/// veinte espacios aguanta veinte familias.
/// </remarks>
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
/// <remarks>
/// <b>No lleva columna de estado, y es deliberado.</b> Si un tag está libre o
/// tomado se deduce de los folios sin entregar. Una columna <c>IsInUse</c>
/// que diga «en uso» sobre un folio ya cerrado es un tag perdido del
/// inventario, y con cuarenta etiquetas físicas eso deja al mostrador sin
/// poder recibir equipaje en una semana sin que nadie sepa por qué.
///
/// Esta tabla existe para saber <b>qué etiquetas se grabaron</b> y poder dar
/// una de baja cuando se rompa, no para llevar su estado momento a momento.
/// </remarks>
public class LuggageTag
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary><c>TAG-07</c>. Único dentro de la propiedad.</summary>
    public string Code { get; set; } = "";

    /// <summary>
    /// Etiqueta de equipaje o pulsera. Solo las de equipaje forman el pool del guardaequipaje.
    /// </summary>
    /// <remarks>Añadido el 1 de diciembre de 2026, cuando Dispositivos pasó a gestionar esta tabla.</remarks>
    public TagKind Kind { get; set; } = TagKind.Luggage;

    /// <summary>
    /// El UID grabado en el chip, <c>04:A2:9F:1C:8B:07:D7</c>. <c>null</c> mientras no se haya leído.
    /// </summary>
    /// <remarks>
    /// Un lote de etiquetas se da de alta antes de leerlas: el UID se rellena
    /// al pasar cada una por el lector, y nunca se inventa.
    /// </remarks>
    public string? Uid { get; set; }

    /// <summary><c>Acrílico</c>, <c>PLA / 3D</c>, <c>Silicón</c>.</summary>
    public string Material { get; set; } = "";

    /// <summary>
    /// El estado físico: bien, dañado, extraviado o dado de baja.
    /// </summary>
    /// <remarks>
    /// Sustituye al antiguo <c>IsActive</c>, que solo distinguía «sirve» de «no
    /// sirve». Que el tag esté <b>en uso</b> sigue sin guardarse: se deduce de
    /// los folios abiertos. Un tag dañado no entra en el pool aunque nadie lo
    /// tenga.
    /// </remarks>
    public TagCondition Condition { get; set; } = TagCondition.Ok;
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
    /// <remarks>
    /// Nullable a conciencia, no por descuido: mucha gente deja equipaje
    /// <b>sin estar hospedada</b> —llega antes de hacer el check-in, o ni
    /// siquiera se aloja— y la pantalla ya distingue ese caso como
    /// «Pre-check-in / Externo».
    /// </remarks>
    public Guid? BookingId { get; set; }

    /// <summary>Pulsera NFC del huésped, en resorts de todo incluido.</summary>
    public string? WristbandId { get; set; }

    public Guid StorageRackId { get; set; }
    public StorageMoment Moment { get; set; }

    public DateTime ReceivedAtUtc { get; set; }

    /// <summary><c>null</c> mientras el folio siga en bodega.</summary>
    public DateTime? DeliveredAtUtc { get; set; }

    /// <summary>
    /// Por qué se entregó incompleto, si se autorizó la excepción.
    /// </summary>
    /// <remarks>
    /// Sin motivo escrito, mañana nadie se acuerda de por qué faltaban dos
    /// bultos y lo que queda es un folio raro sin explicación. Que esté lleno
    /// es además lo que distingue una entrega parcial de una completa: no hay
    /// un segundo campo de estado.
    /// </remarks>
    public string? PartialReason { get; set; }

    public ICollection<LuggagePiece> Pieces { get; set; } = [];

    /// <summary>
    /// La estancia vinculada, si la hay.
    /// </summary>
    /// <remarks>
    /// Existe para que el folio pueda enseñar el código de reserva y la unidad
    /// <b>sin copiarlos</b>: son de la estancia, y duplicarlos daría un folio
    /// que sigue nombrando una unidad de la que al huésped ya movieron.
    /// </remarks>
    public Booking? Booking { get; set; }
}

/// <summary>
/// Un bulto con su tag.
/// </summary>
/// <remarks>
/// <b>Tabla propia y no una columna JSON del folio.</b> La verificación es
/// pieza por pieza —es lo que la pantalla de entrega lee y escribe todo el
/// rato— y el pool de tags se calcula de estas filas. En JSON ninguna de las
/// dos cosas se puede indexar ni consultar.
/// </remarks>
public class LuggagePiece
{
    public Guid Id { get; set; }
    public Guid LuggageTicketId { get; set; }

    /// <summary>
    /// El código grabado en la etiqueta, copiado.
    /// </summary>
    /// <remarks>
    /// Copiado y no una FK a <see cref="LuggageTag"/>: el tag se reutiliza, y
    /// el folio de hace tres meses tiene que seguir diciendo con qué etiqueta
    /// se guardó aunque esa etiqueta esté hoy en otra maleta. Es un snapshot,
    /// como <c>BookingNightlyRates.AppliedRuleName</c>.
    /// </remarks>
    public string Tag { get; set; } = "";

    public LuggagePieceKind Kind { get; set; }
    public bool IsFragile { get; set; }

    /// <summary><c>Maleta rígida azul</c>.</summary>
    public string? Description { get; set; }

    /// <summary>Cuándo se leyó su tag en la entrega. <c>null</c> mientras siga guardada.</summary>
    public DateTime? VerifiedAtUtc { get; set; }

    public LuggageTicket? Ticket { get; set; }
}

// ─────────────────────── ops: objetos perdidos ───────────────────────
//
// Distinto del guardaequipaje aunque compartan esquema y sección de menú: allí
// se guarda lo que el huésped entrega a sabiendas, aquí lo que aparece
// olvidado. Por eso no reutilizan tabla.

/// <summary>Un objeto que alguien del personal encontró olvidado.</summary>
/// <remarks>
/// <para>
/// <b>No lleva columna de estado.</b> Encontrado, notificado, reclamado o
/// descartado se deduce de qué marcas de tiempo están llenas, igual que el
/// folio del guardaequipaje. Una columna aparte que dijera «Notificado» con
/// <see cref="ClaimedAtUtc"/> lleno sería un objeto devuelto que la bandeja
/// sigue contando como pendiente.
/// </para>
/// <para>
/// <b>El huésped no se copia.</b> Nombre, correo y teléfono salen de
/// <see cref="Booking"/>: si recepción corrige el teléfono en la reserva, el
/// aviso tiene que ir al teléfono corregido.
/// </para>
/// </remarks>
public class LostItem
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary><c>OP-0112</c>. Único dentro de la propiedad; va impreso en el QR de la bolsa.</summary>
    public string Code { get; set; } = "";

    public string Description { get; set; } = "";
    public LostItemCategory Category { get; set; }
    public bool IsHighValue { get; set; }

    /// <summary>La unidad donde apareció. <c>null</c> si fue en un área común.</summary>
    public Guid? UnitId { get; set; }

    /// <summary>
    /// El área común donde apareció. <c>null</c> si fue en una unidad.
    /// </summary>
    /// <remarks>
    /// Texto y no tabla: las áreas (<c>Beach Club</c>, <c>Lobby</c>…) no
    /// existen en ningún otro sitio del modelo. Un CHECK obliga a que esté
    /// llena exactamente una de las dos columnas de lugar.
    /// </remarks>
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
/// <remarks>
/// <b>Tabla aparte y no una columna del objeto.</b> Una foto pesa cientos de KB
/// y avisar, entregar o descartar no la tocan. Separada, esas escrituras no
/// arrastran los bytes.
/// </remarks>
public class LostItemPhoto
{
    /// <summary>Es a la vez la PK y la FK: una foto por objeto.</summary>
    public Guid LostItemId { get; set; }

    /// <summary><c>image/jpeg</c>, <c>image/png</c>, <c>image/webp</c> o <c>image/svg+xml</c>.</summary>
    public string ContentType { get; set; } = "";

    public byte[] Data { get; set; } = [];

    public LostItem? Item { get; set; }
}

// ─────────────────────── ops: dispositivos ───────────────────────
//
// Los tags y pulseras no tienen tabla propia: son ops.LuggageTags. Dos
// inventarios del mismo objeto físico acabarían contradiciéndose.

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
    /// <remarks>
    /// No hay un agente en el mostrador que mande latidos, así que «conectado»
    /// significa «respondió la última vez que se probó», con su hora al lado.
    /// Lo mismo que el último estado HTTP de un webhook.
    /// </remarks>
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
    /// <remarks>
    /// Va impresa en el QR, así que cambiarla deja inservibles las placas que
    /// ya estén colgadas. La pantalla lo sabe y la exporta de nuevo.
    /// </remarks>
    public string TargetPath { get; set; } = "";

    public bool IsActive { get; set; } = true;
    public DateTime CreatedAtUtc { get; set; }
}

// ─────────────────────── ops: insumos y almacén ───────────────────────
//
// Dos tablas y no tres. Una compra es una entrada que lleva costo y forma de
// pago: guardarla aparte sería una segunda fuente del mismo gasto, y las dos
// acabarían sumando distinto. La pestaña «Compras y costos» es una
// proyección de las entradas con pago.

/// <summary>Un insumo del almacén: café, jabón, toallas, leña.</summary>
public class SupplyItem
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    public string Name { get; set; } = "";

    /// <summary><c>INS-013</c>. Único dentro de la propiedad, también entre los inactivos.</summary>
    public string Sku { get; set; } = "";

    public StockCategory Category { get; set; }
    public StockMeasure Measure { get; set; }
    public StockPlace Place { get; set; }

    /// <summary>
    /// Existencia actual.
    /// </summary>
    /// <remarks>
    /// Es una caché del último <see cref="SupplyMovement.After"/>: solo cambia
    /// junto con un movimiento, en la misma transacción.
    /// </remarks>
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
    /// <remarks>
    /// Un entero y no un <c>rowversion</c> porque la pantalla ya razona con
    /// él (<c>ExpectedVersion</c>) y lo devuelve en cada formulario. Repetir
    /// el mismo comando falla por versión y no duplica stock ni gasto.
    /// </remarks>
    public long Version { get; set; } = 1;

    public DateTime CreatedAtUtc { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
}

/// <summary>
/// Un cambio de existencia: entrada, salida o conteo.
/// </summary>
/// <remarks>
/// Inmutable. Guarda una foto del nombre, SKU, categoría y medida del insumo
/// en ese momento: renombrarlo después no reescribe el historial ni las
/// compras.
/// </remarks>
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

    /// <summary>Quién lo registró. <c>null</c> en la semilla.</summary>
    public Guid? StaffUserId { get; set; }

    /// <summary>El nombre de quien lo registró, tal como se llamaba entonces.</summary>
    public string StaffName { get; set; } = "";

    public string ItemName { get; set; } = "";
    public string ItemSku { get; set; } = "";
    public StockCategory ItemCategory { get; set; }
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

// ─────────────────────── ops: chat de Atención al huésped ───────────────────────
//
// Decisiones en guestcarechat.md. Mientras dura la estancia, un mensaje por
// fila. Al check-out, más el periodo de gracia, el hilo entero pasa a
// GuestConversationArchive como JSON comprimido, y las filas sueltas se
// borran en la misma transacción.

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
/// <remarks>
/// El id lo genera quien escribe, antes de enviar. Un reintento llega con el
/// mismo id y no se duplica.
/// </remarks>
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
/// <remarks>
/// Se consulta desde la reserva, y se respalda con el resto de la base. El
/// contenido va comprimido con gzip; el formato está en <c>ChatTranscript</c>.
/// </remarks>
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
/// <remarks>
/// Se guarda con hash: el personal lo ve una sola vez, al generarlo. Deja de
/// servir solo, al hacer check-out, porque cada acceso comprueba que la
/// reserva siga en casa.
/// </remarks>
public class GuestPortalAccess
{
    public Guid BookingId { get; set; }
    public Guid PropertyId { get; set; }

    public string PinHash { get; set; } = "";

    /// <summary>
    /// Cuándo se emitió el PIN vigente.
    /// </summary>
    /// <remarks>
    /// Va dentro del token de sesión del portal: regenerar el PIN lo cambia y
    /// expulsa a quien entró con el anterior.
    /// </remarks>
    public DateTime IssuedAtUtc { get; set; }

    public int FailedAttempts { get; set; }
    public DateTime? LockedUntilUtc { get; set; }

    public Booking? Booking { get; set; }
}

// ─────────────────── ops: pedidos de servicio a la unidad ───────────────────
//
// Lo que el huésped pide desde el portal, y lo que recepción levanta por
// teléfono. Antes vivía en memoria (`GuestOrderMemoryStore`): se perdía al
// reiniciar y no podía cargarse al folio, porque un cargo que desaparece con
// el proceso no es un cargo. Decisiones en guestcarechat.md, sección 10.

/// <summary>Un pedido de servicio de una estancia.</summary>
/// <remarks>
/// <para>
/// Las líneas guardan <b>copia</b> del nombre y del precio con los que se
/// pidió: el catálogo cambia de precio y el pedido de ayer siguió costando lo
/// que costó. Por eso <see cref="ServiceOrderLine"/> no es una FK al catálogo.
/// </para>
/// <para>
/// <see cref="CommandId"/> es la idempotencia: lo genera quien pide, antes de
/// enviar, y un reintento con el mismo valor no crea un segundo pedido. El
/// índice único está por propiedad y reserva, que es el alcance donde dos
/// envíos del mismo formulario pueden competir.
/// </para>
/// </remarks>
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
    /// <remarks>
    /// Columna derivada, como los agregados del folio (<c>staydatabase.md</c>,
    /// sección 1): se escribe en la misma transacción que las líneas. Sin ella
    /// la bandeja tendría que sumar las líneas de cada pedido para pintar una
    /// lista.
    /// </remarks>
    public decimal Total { get; set; }

    /// <summary>
    /// El folio al que se cargó, cuando se entregó con cargo a la estancia.
    /// </summary>
    /// <remarks>
    /// Es la prueba de que el cargo se escribió: mientras sea <c>null</c>, la
    /// pantalla no puede decir «cargado al folio». Lo rellena la misma
    /// transacción que mueve <c>Bookings.ServicesAmount</c>.
    /// </remarks>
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
    /// <remarks>
    /// Junto con <see cref="PaymentId"/> deja escrito el viaje completo del
    /// dinero: entró por un cobro y salió por este reembolso.
    /// </remarks>
    public Guid? RefundPaymentId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? DeliveredAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }
    public DateTime? ReversedAtUtc { get; set; }

    /// <summary>
    /// Testigo de concurrencia.
    /// </summary>
    /// <remarks>
    /// Dos recepciones entregando el mismo pedido a la vez cargarían el folio
    /// dos veces. Con esto la segunda falla y la pantalla lo dice.
    /// </remarks>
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

    public ServiceCategory Category { get; set; }

    /// <summary>Quién lo prepara: cocina, spa, mantenimiento.</summary>
    public string Area { get; set; } = "";

    public decimal UnitPrice { get; set; }
    public int Quantity { get; set; }

    /// <summary>Precio por cantidad, congelado igual que el precio.</summary>
    public decimal LineTotal { get; set; }

    public ServiceOrder? Order { get; set; }
}

// ─────────────────────── ops: catálogo de servicios ───────────────────────

/// <summary>
/// Un servicio que el huésped puede pedir en su estancia: spa, asistencia o
/// mantenimiento.
/// </summary>
/// <remarks>
/// <para>
/// Los alimentos no están aquí: salen de la carta del restaurante
/// (<c>restaurant.Dishes</c>), que es su dueña. Un CHECK lo impide.
/// </para>
/// <para>
/// Antes este catálogo se proyectaba de los extras de reserva
/// (<c>core.Addons</c>) y de cinco asistencias escritas en el código. Los
/// extras son otra cosa —se contratan con la reserva y tienen tipo de
/// cobro—, y una lista en el código no la puede cambiar gerencia.
/// </para>
/// <para>
/// Borrar es físico y no hace falta <c>IsDeleted</c>: las líneas de pedido
/// guardan copia de la clave, del nombre y del precio, así que un servicio
/// retirado no reescribe ningún folio. Para dejar de ofrecerlo sin perderlo,
/// se apaga.
/// </para>
/// </remarks>
public class ServiceCatalogItem
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    public string Name { get; set; } = "";

    /// <summary>Lo que lee el huésped debajo del nombre.</summary>
    public string? Description { get; set; }

    public ServiceCategory Category { get; set; }

    /// <summary>Quién lo atiende: Spa, Limpieza, Recepción, Mantenimiento.</summary>
    public string Area { get; set; } = "";

    /// <summary>Cero es gratuito: las asistencias no generan cargo.</summary>
    public decimal Price { get; set; }

    public bool IsActive { get; set; } = true;

    /// <summary>El orden dentro de su categoría, de menor a mayor.</summary>
    public int SortOrder { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}
