using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;

/// <summary>
/// Un conteo físico de bodega: la cabecera que agrupa lo que se revisó.
/// </summary>
public class SupplyCount
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary>Legible: <c>CNT-0001</c>. Único por propiedad.</summary>
    public string Code { get; set; } = "";

    /// <summary>El comando del diálogo: un reintento devuelve el mismo conteo.</summary>
    public Guid CommandId { get; set; }

    /// <summary>Si se capturó a ciegas, aunque la revisión final enseñara saldos.</summary>
    public bool Blind { get; set; }

    /// <summary>Quien contó. Declarado: no hay PIN que lo compruebe todavía.</summary>
    public Guid CounterUserId { get; set; }
    public string CounterName { get; set; } = "";

    /// <summary>El usuario de la sesión que guardó. Este sí está comprobado.</summary>
    public Guid RecordedByUserId { get; set; }
    public string RecordedByName { get; set; } = "";

    public DateTime CreatedAtUtc { get; set; }

    public ICollection<SupplyCountLine> Lines { get; set; } = [];
}

/// <summary>
/// Una partida revisada, con lo que decía el sistema y lo que se contó.
/// </summary>
public class SupplyCountLine
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid SupplyCountId { get; set; }
    public Guid SupplyItemId { get; set; }

    public string ItemName { get; set; } = "";
    public string ItemSku { get; set; } = "";
    public StockMeasure ItemMeasure { get; set; }
    public StockPlace ItemPlace { get; set; }

    /// <summary>El saldo del sistema leído de la fila al guardar, no el del formulario.</summary>
    public decimal SystemStock { get; set; }

    public decimal Counted { get; set; }

    /// <summary>El costo de referencia al contar. <c>null</c> si era desconocido.</summary>
    public decimal? UnitCost { get; set; }

    public string Reason { get; set; } = "";

    /// <summary>El ajuste que generó, si hubo diferencia.</summary>
    public Guid? SupplyMovementId { get; set; }

    public SupplyCount? Count { get; set; }
}
