using AuraStay.Web.Features.Hospitality.Reporting.Models;

namespace AuraStay.Web.Common.Persistence.Entities;

/// <summary>
/// Un objetivo que gerencia asigna a una persona del equipo.
/// </summary>
/// <remarks>
/// <para>
/// <b>Las metas vienen de arriba.</b> Gerencia fija el objetivo y registra el
/// avance; el sistema no mide a nadie por su cuenta. Por eso no hay valores
/// «automáticos»: una métrica como «ocupación» o «RevPAR» es de la propiedad,
/// no de una persona, y atribuírsela a alguien sería inventar.
/// </para>
/// <para>
/// <see cref="MetricKey"/> solo dice que el objetivo salió del catálogo de
/// indicadores (y sirve para no asignar dos veces el mismo en una vigencia);
/// el avance se escribe igual que en una meta personalizada.
/// </para>
/// </remarks>
public class StaffGoal
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }

    /// <summary>A quién se asigna: un usuario activo de la propiedad.</summary>
    public Guid UserId { get; set; }

    public string Title { get; set; } = "";
    public GoalOrigin Origin { get; set; }

    /// <summary>Clave del catálogo, solo en las metas de catálogo.</summary>
    public string? MetricKey { get; set; }

    /// <summary><c>%</c>, <c>$</c>, <c>#</c>, <c>Sí/No</c> o <c>min</c>.</summary>
    public string Unit { get; set; } = "%";

    public GoalRule Rule { get; set; }
    public decimal Target { get; set; }
    public decimal Actual { get; set; }
    public GoalPriority Priority { get; set; }

    /// <summary>Primer día del mes de inicio.</summary>
    public DateOnly StartDate { get; set; }

    /// <summary>Último día de la vigencia, inclusivo.</summary>
    public DateOnly EndDate { get; set; }

    public bool Quarterly { get; set; }

    public Guid CreatedByUserId { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public Guid UpdatedByUserId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }

    /// <summary>Dos gerentes editando la misma meta: el segundo recibe aviso, no pisa.</summary>
    public byte[] RowVersion { get; set; } = [];
}

/// <summary>
/// Nota privada de gerencia sobre una persona en un mes.
/// </summary>
/// <remarks>
/// Solo la leen y escriben Admin y SuperAdmin, y eso lo comprueba el servidor:
/// ocultarla en pantalla no basta.
/// </remarks>
public class StaffGoalNote
{
    public Guid Id { get; set; }
    public Guid PropertyId { get; set; }
    public Guid UserId { get; set; }

    /// <summary>Primer día del mes.</summary>
    public DateOnly Month { get; set; }

    public string Body { get; set; } = "";

    public Guid UpdatedByUserId { get; set; }
    public DateTime UpdatedAtUtc { get; set; }
    public byte[] RowVersion { get; set; } = [];
}
