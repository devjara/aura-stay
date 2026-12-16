using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;


/// <summary>
/// Un turno de caja: desde que alguien la abre con un fondo hasta su corte Z.
/// </summary>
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

    /// <summary>De dónde salió el fondo al abrir: el de la persona, el del hotel o escrito a mano. <c>null</c> en las cajas de antes del 15 de diciembre de 2026.</summary>
    public CashFloatSource? FloatSource { get; set; }

    public Guid OpenedByUserId { get; set; }

    /// <summary>El nombre de quien abrió, copiado: el usuario puede renombrarse.</summary>
    public string OpenedByName { get; set; } = "";

    public DateTime OpenedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }

    /// <summary>
    /// Último corte o salida registrados.
    /// </summary>
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>
    /// Testigo de concurrencia.
    /// </summary>
    public byte[] RowVersion { get; set; } = [];

    public ICollection<CashOutflow> Outflows { get; set; } = [];
    public ICollection<CashCut> Cuts { get; set; } = [];
}

/// <summary>
/// Efectivo que sale de la caja sin ser un reembolso: un retiro a gerencia,
/// un pago menor.
/// </summary>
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

    /// <summary>Quien autorizó con su PIN una salida por encima del tope del hotel. <c>null</c> si no hizo falta.</summary>
    public Guid? ApprovedByUserId { get; set; }

    public CashShift? Shift { get; set; }
}

/// <summary>
/// Un arqueo: lo que había que tener, lo que se contó y quién responde.
/// </summary>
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

    public decimal OpeningFloat { get; set; }

    /// <summary>Cobros en efectivo del turno, sin restar reembolsos.</summary>
    public decimal CashReceipts { get; set; }

    /// <summary>Reembolsos en efectivo del turno.</summary>
    public decimal CashRefunds { get; set; }

    /// <summary>Salidas de efectivo: retiros y compras de Insumos pagadas en efectivo.</summary>
    public decimal OutflowsTotal { get; set; }

    /// <summary>Fondo + cobros − reembolsos − salidas, tal como se calculó.</summary>
    public decimal ExpectedCash { get; set; }

    public decimal CountedCash { get; set; }

    /// <summary>El fondo que se queda para el turno siguiente.</summary>
    public decimal RetainedFloat { get; set; }

    public decimal TransferExpected { get; set; }
    public decimal TransferConfirmed { get; set; }
    public decimal PosExpected { get; set; }
    public decimal PosConfirmed { get; set; }

    /// <summary>Las pasarelas no se confirman a mano: lo esperado es lo confirmado.</summary>
    public decimal StripeExpected { get; set; }

    public decimal MercadoPagoExpected { get; set; }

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

    /// <summary>El tope de descuadre del hotel al cortar, congelado. <c>null</c> en los cortes de antes de las cajitas.</summary>
    public decimal? DiscrepancyLimit { get; set; }

    /// <summary>Bandera roja: un Z cuya diferencia pasó del tope. Se queda aunque se revise.</summary>
    public bool IsFlagged { get; set; }

    /// <summary>Quién de gerencia revisó la bandera, cuándo y qué anotó.</summary>
    public Guid? ReviewedByUserId { get; set; }

    public string? ReviewedByName { get; set; }
    public DateTime? ReviewedAtUtc { get; set; }
    public string? ReviewNote { get; set; }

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

/// <summary>
/// Las reglas de caja de un hotel. Sin fila, valen los valores por defecto.
/// </summary>
public class PropertyCashSettings
{
    public const decimal DefaultDiscrepancyLimit = 50m;
    public const decimal DefaultOutflowLimit = 500m;

    public Guid PropertyId { get; set; }

    /// <summary>Una diferencia mayor en el Z de una cajita es bandera roja.</summary>
    public decimal DiscrepancyLimit { get; set; } = DefaultDiscrepancyLimit;

    /// <summary>Hasta cuánto saca efectivo alguien sin autorización.</summary>
    public decimal OutflowLimit { get; set; } = DefaultOutflowLimit;

    /// <summary>El fondo que recibe quien no tiene uno propio.</summary>
    public decimal DefaultFloat { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}
