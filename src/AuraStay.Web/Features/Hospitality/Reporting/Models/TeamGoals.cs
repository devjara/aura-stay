using System.Globalization;

namespace AuraStay.Web.Features.Hospitality.Reporting.Models;

public enum TeamArea { Management, Reception, Operations }
public enum GoalStatus { Achieved, AtRisk, OffTarget }

/// <summary>
/// De dónde salió el objetivo que gerencia asignó.
/// </summary>
/// <remarks>
/// <c>Catalog</c>: de la lista de indicadores sugeridos para el puesto.
/// <c>Custom</c>: escrito por gerencia. <b>En los dos el avance lo registra
/// gerencia</b>: el sistema no mide a nadie por su cuenta.
/// </remarks>
public enum GoalOrigin { Catalog, Custom }
public enum GoalRule { Minimum, Maximum }
public enum GoalPriority { Normal, High }

/// <summary>Una persona del equipo: un usuario activo de la propiedad.</summary>
/// <param name="Role">El perfil de acceso, para leer, no para decidir permisos.</param>
public sealed record TeamMember(Guid Id, string Name, string Role, TeamArea Area)
{
    public string Initials => string.Concat(Name.Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(x => x[0]));
    public string AreaLabel => TeamGoalRules.AreaLabel(Area);
    public string Tone => Area switch { TeamArea.Management => "purple", TeamArea.Reception => "primary", _ => "info" };
}

public sealed record GoalMetric(string Key, string Title, TeamArea Area, string Unit, GoalRule Rule, decimal Target);

public sealed class StaffGoal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid MemberId { get; set; }
    public string Title { get; set; } = "";
    public GoalOrigin Origin { get; set; }
    public string? MetricKey { get; set; }
    public string Unit { get; set; } = "%";
    public GoalRule Rule { get; set; }
    public decimal Target { get; set; } = 100;
    public decimal Actual { get; set; }
    public GoalPriority Priority { get; set; }
    public DateOnly Start { get; set; }
    public DateOnly End { get; set; }
    public bool Quarterly { get; set; }

    /// <summary>
    /// La versión de la fila con la que se abrió; <c>null</c> en una meta nueva.
    /// </summary>
    /// <remarks>Si otra persona la cambió entretanto, guardar falla en vez de pisarla.</remarks>
    public byte[]? Version { get; set; }

    public decimal Progress => Rule == GoalRule.Minimum
        ? Target <= 0 ? 100 : Math.Clamp(Actual / Target * 100, 0, 100)
        : Actual <= Target ? 100 : Actual == 0 ? 100 : Math.Clamp(Target / Actual * 100, 0, 100);
    public GoalStatus Status => TeamGoalRules.Status(Progress);
    public bool ActiveIn(DateOnly month) => Start <= month.AddMonths(1).AddDays(-1) && End >= month;
    public StaffGoal Copy() => (StaffGoal)MemberwiseClone();
}

/// <summary>Los indicadores sugeridos por puesto. Plantillas de objetivo, no mediciones.</summary>
public static class StaffGoalCatalog
{
    public static IReadOnlyList<GoalMetric> Metrics { get; } =
    [
        new("occupancy", "Ocupación de la propiedad", TeamArea.Management, "%", GoalRule.Minimum, 80),
        new("revpar", "RevPAR", TeamArea.Management, "$", GoalRule.Minimum, 2200),
        new("direct", "Venta directa", TeamArea.Management, "%", GoalRule.Minimum, 45),
        new("waste", "Tope de merma en bodega", TeamArea.Management, "%", GoalRule.Maximum, 2),
        new("blocked", "Tope de noches bloqueadas", TeamArea.Management, "%", GoalRule.Maximum, 5),
        new("balanced", "Cortes de turno cuadrados ($0)", TeamArea.Reception, "%", GoalRule.Minimum, 95),
        new("chat", "Tiempo máximo de respuesta en chat", TeamArea.Reception, "min", GoalRule.Maximum, 10),
        new("upsell", "Ventas de extras / upsells", TeamArea.Reception, "$", GoalRule.Minimum, 12000),
        new("bookings", "Reservas directas o cotizaciones cerradas", TeamArea.Reception, "#", GoalRule.Minimum, 15),
        new("counts", "Conteos físicos realizados", TeamArea.Operations, "#", GoalRule.Minimum, 4),
        new("delivery", "Pedidos a unidad entregados a tiempo", TeamArea.Operations, "%", GoalRule.Minimum, 95),
        new("inventory", "Exactitud de inventario", TeamArea.Operations, "%", GoalRule.Minimum, 98)
    ];

    public static GoalMetric? Find(string? key) => Metrics.FirstOrDefault(m => m.Key == key);

    /// <summary>Las tres metas que la plantilla del puesto asigna a cada integrante.</summary>
    public static IEnumerable<GoalMetric> Template(TeamArea area)
    {
        string[] keys = area switch
        {
            TeamArea.Management => ["revpar", "direct", "waste"],
            TeamArea.Reception => ["balanced", "chat", "upsell"],
            _ => ["counts", "delivery", "inventory"]
        };
        return keys.Select(key => Metrics.Single(m => m.Key == key));
    }
}

public static class TeamGoalRules
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-MX");
    public static readonly string[] Units = ["%", "$", "#", "Sí/No", "min"];
    public static GoalStatus Status(decimal progress) => progress >= 90 ? GoalStatus.Achieved : progress >= 75 ? GoalStatus.AtRisk : GoalStatus.OffTarget;
    public static string Label(GoalStatus status) => status switch { GoalStatus.Achieved => "Cumplido", GoalStatus.AtRisk => "En riesgo", _ => "Fuera de meta" };
    public static string Tone(GoalStatus status) => status switch { GoalStatus.Achieved => "success", GoalStatus.AtRisk => "warning", _ => "danger" };
    public static string AreaLabel(TeamArea area) => area switch { TeamArea.Management => "Gerencia", TeamArea.Reception => "Recepción", _ => "Operación y Bodega" };
    public static string OriginLabel(GoalOrigin origin) => origin == GoalOrigin.Catalog ? "Del catálogo" : "Personalizada";
    public static decimal Average(IEnumerable<StaffGoal> source)
    {
        var goals = source.ToArray();
        return goals.Length == 0 ? 0 : goals.Sum(g => g.Progress * (g.Priority == GoalPriority.High ? 2 : 1)) / goals.Sum(g => g.Priority == GoalPriority.High ? 2 : 1);
    }
    public static string Number(decimal value, string unit) => unit switch
    {
        "$" => value.ToString("C0", Culture), "%" => $"{value.ToString("0.#", Culture)}%",
        "Sí/No" => value >= 1 ? "Sí" : "No", "min" => $"{value.ToString("0.#", Culture)} min",
        _ => value.ToString("0.#", Culture)
    };
    public static string Percent(decimal value) => $"{value.ToString("0", Culture)}%";

    /// <summary>
    /// Por qué no se puede guardar esta meta, o <c>null</c> si se puede.
    /// </summary>
    /// <remarks>
    /// Pura, para que la llame el servidor antes de escribir y las pruebas sin
    /// base. Lo que necesita la base —que la persona sea de la propiedad, que
    /// no haya otra igual en la vigencia— lo comprueba el almacén.
    /// </remarks>
    public static string? Validate(StaffGoal goal, TeamMember member)
    {
        if (string.IsNullOrWhiteSpace(goal.Title) || goal.Title.Trim().Length > 120) return "Escribe un título de hasta 120 caracteres.";
        if (goal.Target < 0 || goal.Target > 100000000 || goal.Actual < 0 || goal.Actual > 100000000) return "Los valores deben estar entre 0 y 100,000,000.";
        if (goal.Rule == GoalRule.Minimum && goal.Target == 0) return "La meta mínima debe ser mayor que cero.";
        if (!Units.Contains(goal.Unit)) return "Selecciona una unidad válida.";
        if (goal.Unit == "%" && (goal.Target > 100 || goal.Actual > 100)) return "Un porcentaje debe estar entre 0 y 100.";
        if (goal.Unit == "Sí/No" && (goal.Target != 1 || goal.Rule != GoalRule.Minimum || goal.Actual is not (0 or 1))) return "Para Sí/No, el objetivo es Sí (1), con condición Al menos.";
        if (goal.Start.Day != 1 || goal.End < goal.Start) return "La vigencia no es válida.";
        if (goal.Origin == GoalOrigin.Catalog)
        {
            var metric = StaffGoalCatalog.Find(goal.MetricKey);
            if (metric is null || metric.Area != member.Area) return "Selecciona un indicador del puesto del colaborador.";
            if (goal.Unit != metric.Unit) return "La unidad de un indicador del catálogo no se cambia.";
        }
        else if (goal.MetricKey is not null) return "Una meta personalizada no lleva indicador del catálogo.";
        return null;
    }
}
