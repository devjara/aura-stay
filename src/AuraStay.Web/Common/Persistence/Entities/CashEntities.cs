using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;

// Turnos y cortes de caja, en el esquema `ops`. Fichero propio porque son
// cuatro tablas que solo se entienden juntas.
//
// La regla de todo el fichero: el corte CONGELA. Lo que se esperaba, lo que se
// contó, quién lo contó y qué salió de la caja se copian al guardar. Si el
// corte apuntara a las filas vivas, un reembolso tardío o un usuario
// renombrado reescribirían un arqueo que ya se firmó.

/// <summary>
/// Un turno de caja: desde que alguien la abre con un fondo hasta su corte Z.
/// </summary>
/// <remarks>
/// <para>
/// <b>Uno abierto por propiedad.</b> Lo sostiene un índice único filtrado por
/// <c>Status = 'open'</c>, no una comprobación en C#: dos recepciones abriendo
/// a la vez pasarían las dos la comprobación.
/// </para>
/// <para>
/// <b>Los cobros se sellan con el turno</b> en <c>core.Payments.CashShiftId</c>
/// al registrarse. El turno no guarda sumas: las calcula el corte y las
/// congela.
/// </para>
/// </remarks>
public class CashShift
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary>Legible: <c>T-20261203-01</c>. Único por propiedad.</summary>
    public string Code { get; set; } = "";

    /// <summary>El comando de quien abrió, para que un doble clic no abra dos.</summary>
    public Guid CommandId { get; set; }

    public CashShiftStatus Status { get; set; }

    /// <summary>El efectivo con el que arranca la caja.</summary>
    public decimal OpeningFloat { get; set; }

    public Guid OpenedByUserId { get; set; }

    /// <summary>El nombre de quien abrió, copiado: el usuario puede renombrarse.</summary>
    public string OpenedByName { get; set; } = "";

    public DateTime OpenedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }

    /// <summary>
    /// Último corte o salida registrados.
    /// </summary>
    /// <remarks>
    /// Existe para mover el <see cref="RowVersion"/>: EF no escribe una fila
    /// sin cambios, y un corte X no cambia nada más del turno.
    /// </remarks>
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>
    /// Testigo de concurrencia.
    /// </summary>
    /// <remarks>
    /// Cada corte y cada salida de efectivo lo tocan. Así, una salida
    /// registrada mientras otro cuenta hace fallar el corte —que habría
    /// congelado un esperado sin ella— en vez de dejar un arqueo descuadrado.
    /// </remarks>
    public byte[] RowVersion { get; set; } = [];

    public ICollection<CashOutflow> Outflows { get; set; } = [];
    public ICollection<CashCut> Cuts { get; set; } = [];
}

/// <summary>
/// Efectivo que sale de la caja sin ser un reembolso: un retiro a gerencia,
/// un pago menor.
/// </summary>
/// <remarks>
/// Las compras de Insumos pagadas en efectivo <b>no</b> se copian aquí: se leen
/// de <c>ops.SupplyMovements</c>, que es su única fuente. Copiarlas daría dos
/// filas del mismo dinero, y la segunda acabaría discrepando.
/// </remarks>
public class CashOutflow
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid CashShiftId { get; set; }

    /// <summary>El comando del formulario, para que un reintento no retire dos veces.</summary>
    public Guid CommandId { get; set; }

    public string Concept { get; set; } = "";
    public decimal Amount { get; set; }

    public Guid RegisteredByUserId { get; set; }
    public string RegisteredByName { get; set; } = "";
    public DateTime AtUtc { get; set; }

    public CashShift? Shift { get; set; }
}

/// <summary>
/// Un arqueo: lo que había que tener, lo que se contó y quién responde.
/// </summary>
/// <remarks>
/// <para>
/// Todos los importes se copian al guardar. El esperado lo calcula el
/// servidor con lo que hay en la base en ese instante; lo que mande el
/// navegador solo vale para el conteo y las confirmaciones de banco.
/// </para>
/// <para>
/// <b>Las identidades son declaradas</b> salvo la de quien registra, que sale de
/// la sesión. <see cref="IdentitySource"/> lo dice con palabras para que
/// el ticket no afirme más de lo que se comprobó.
/// </para>
/// </remarks>
public class CashCut
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid CashShiftId { get; set; }

    /// <summary>Legible: <c>X-0004</c>, <c>Z-0005</c>. Numeración única por propiedad.</summary>
    public string Code { get; set; } = "";

    /// <summary>El comando del diálogo de arqueo: un reintento devuelve el mismo corte.</summary>
    public Guid CommandId { get; set; }

    public CashCutType Type { get; set; }

    // ── Lo esperado, congelado ──

    public decimal OpeningFloat { get; set; }

    /// <summary>Cobros en efectivo del turno, sin restar reembolsos.</summary>
    public decimal CashReceipts { get; set; }

    /// <summary>Reembolsos en efectivo del turno.</summary>
    public decimal CashRefunds { get; set; }

    /// <summary>Salidas de efectivo: retiros y compras de Insumos pagadas en efectivo.</summary>
    public decimal OutflowsTotal { get; set; }

    /// <summary>Fondo + cobros − reembolsos − salidas, tal como se calculó.</summary>
    public decimal ExpectedCash { get; set; }

    // ── Lo contado ──

    public decimal CountedCash { get; set; }

    /// <summary>El fondo que se queda para el turno siguiente.</summary>
    public decimal RetainedFloat { get; set; }

    // ── Bancos: esperado por el sistema y confirmado por quien cuenta ──

    public decimal TransferExpected { get; set; }
    public decimal TransferConfirmed { get; set; }
    public decimal PosExpected { get; set; }
    public decimal PosConfirmed { get; set; }

    /// <summary>Las pasarelas no se confirman a mano: lo esperado es lo confirmado.</summary>
    public decimal StripeExpected { get; set; }

    public decimal MercadoPagoExpected { get; set; }

    // ── Quién ──

    /// <summary>Quien contó. Declarado, salvo que sea quien registra.</summary>
    public Guid CountedByUserId { get; set; }
    public string CountedByName { get; set; } = "";

    /// <summary>Quien recibe o audita. Obligatorio en el Z.</summary>
    public Guid? ReceivedByUserId { get; set; }
    public string? ReceivedByName { get; set; }

    /// <summary>El usuario de la sesión que guardó el corte. Este sí está comprobado.</summary>
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";

    /// <summary>Cómo se sabe quién contó, en palabras para el ticket.</summary>
    public string IdentitySource { get; set; } = "";

    public string Notes { get; set; } = "";
    public DateTime CreatedAtUtc { get; set; }

    public CashShift? Shift { get; set; }
    public ICollection<CashCutDenomination> Denominations { get; set; } = [];
    public ICollection<CashCutOutflow> Outflows { get; set; } = [];
}

/// <summary>Cuántas piezas de una denominación se contaron.</summary>
public class CashCutDenomination
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid CashCutId { get; set; }

    public decimal Value { get; set; }
    public bool IsBill { get; set; }
    public int Quantity { get; set; }

    public CashCut? Cut { get; set; }
}

/// <summary>
/// Una salida de efectivo tal como estaba al cortar.
/// </summary>
/// <remarks>
/// Copia y no FK: la fuente puede ser una fila de <c>ops.CashOutflows</c> o
/// un movimiento de <c>ops.SupplyMovements</c>, y el ticket tiene que poder
/// reimprimirse igual aunque cualquiera de las dos cambie.
/// </remarks>
public class CashCutOutflow
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid CashCutId { get; set; }

    /// <summary>La fila de origen, en la tabla que diga <see cref="IsSupplyPurchase"/>.</summary>
    public Guid SourceId { get; set; }

    public bool IsSupplyPurchase { get; set; }
    public string Concept { get; set; } = "";
    public decimal Amount { get; set; }

    /// <summary>Copia sin FK: una compra de Insumos puede no tener usuario.</summary>
    public Guid? RegisteredByUserId { get; set; }

    public string RegisteredByName { get; set; } = "";
    public DateTime AtUtc { get; set; }

    public CashCut? Cut { get; set; }
}
