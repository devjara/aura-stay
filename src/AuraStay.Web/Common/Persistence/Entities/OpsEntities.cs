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

    /// <summary>Se apaga cuando el tag se pierde o se rompe.</summary>
    public bool IsActive { get; set; } = true;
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
