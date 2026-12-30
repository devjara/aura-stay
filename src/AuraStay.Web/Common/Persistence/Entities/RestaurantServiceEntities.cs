using AuraStay.Web.Common.Domain;

namespace AuraStay.Web.Common.Persistence.Entities;

/// <summary>Un platillo pedido en una silla de la mesa.</summary>
public class TableOrderLine
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary>La mesa. Un comensal sin reserva también tiene la suya, ya sentada.</summary>
    public Guid RestaurantReservationId { get; set; }

    /// <summary>Silla, desde 1.</summary>
    public int Seat { get; set; }

    /// <summary>Referencia viva a la carta, para cruzar las etiquetas de dieta.</summary>
    public Guid? DishId { get; set; }

    /// <summary>El nombre con el que se pidió.</summary>
    public string Name { get; set; } = "";

    /// <summary>El precio con el que se pidió: cambiar la carta no reescribe la cuenta.</summary>
    public decimal UnitPrice { get; set; }

    public int Quantity { get; set; } = 1;
    public TableLineState State { get; set; }

    /// <summary>«Sin cebolla», «término medio».</summary>
    public string? Notes { get; set; }

    /// <summary>La cuenta que la paga. <c>null</c> mientras la mesa no se parte.</summary>
    public Guid? TableCheckId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? SentAtUtc { get; set; }

    /// <summary>Cuándo dijo cocina que ya está. Sigue en cocina hasta que se sirve.</summary>
    public DateTime? ReadyAtUtc { get; set; }

    public DateTime? ServedAtUtc { get; set; }
    public DateTime? CancelledAtUtc { get; set; }

    /// <summary>El mesero.</summary>
    public Guid? CreatedByUserId { get; set; }

    public RestaurantReservation? Reservation { get; set; }
    public TableCheck? Check { get; set; }
}

/// <summary>
/// Una cuenta de la mesa. Una mesa tiene una o varias: uno paga todo, cada
/// quien lo suyo, por grupos o en parte.
/// </summary>
public class TableCheck
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid RestaurantReservationId { get; set; }

    /// <summary>El folio legible: <c>CHK-0412</c>. Único por propiedad.</summary>
    public string Code { get; set; } = "";

    /// <summary>«Mesa completa», «Silla 2», «Grupo A».</summary>
    public string Label { get; set; } = "";

    /// <summary>Suma de sus líneas servidas, congelada al cerrar.</summary>
    public decimal Total { get; set; }

    /// <summary>Propina cobrada con la terminal.</summary>
    public decimal TipCard { get; set; }

    /// <summary>Propina dejada en efectivo.</summary>
    public decimal TipCash { get; set; }

    public TableCheckBilling Billing { get; set; }

    /// <summary>El folio del cargo, cuando se cargó a la estancia.</summary>
    public string? ChargeReference { get; set; }

    /// <summary>El cobro del consumo en <c>core.Payments</c>, si se pagó en la mesa.</summary>
    public Guid? PaymentId { get; set; }

    /// <summary>El movimiento de la propina, aparte del consumo.</summary>
    public Guid? TipPaymentId { get; set; }

    public DateTime CreatedAtUtc { get; set; }
    public DateTime? ClosedAtUtc { get; set; }
    public Guid? ClosedByUserId { get; set; }

    /// <summary>Testigo de concurrencia: dos cierres a la vez no cobran dos veces.</summary>
    public byte[] RowVersion { get; set; } = [];

    public RestaurantReservation? Reservation { get; set; }
    public ICollection<TableOrderLine> Lines { get; set; } = [];
}

/// <summary>Una alergia o dieta de una silla, o de toda la mesa con la silla 0.</summary>
public class ReservationDietFlag
{
    public Guid RestaurantReservationId { get; set; }

    /// <summary><c>0</c> es toda la mesa.</summary>
    public int Seat { get; set; }

    public DietFlag Flag { get; set; }
}

/// <summary>Un reparto de propinas que registró el encargado.</summary>
public class TipPayout
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary>El comando del formulario: un doble clic no reparte dos veces.</summary>
    public Guid CommandId { get; set; }

    /// <summary>El día cuyas propinas se reparten.</summary>
    public DateOnly ServiceDate { get; set; }

    public TipPayoutMethod Method { get; set; }
    public decimal Total { get; set; }

    /// <summary>La salida de caja con la que se entregó el efectivo.</summary>
    public Guid CashOutflowId { get; set; }

    public Guid RegisteredByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }

    public ICollection<TipPayoutShare> Shares { get; set; } = [];
}

/// <summary>Lo que le tocó a una persona en un reparto.</summary>
public class TipPayoutShare
{
    public Guid TipPayoutId { get; set; }
    public Guid UserId { get; set; }

    /// <summary>El nombre copiado: el usuario puede renombrarse.</summary>
    public string Name { get; set; } = "";

    public decimal Amount { get; set; }

    public TipPayout? Payout { get; set; }
}
