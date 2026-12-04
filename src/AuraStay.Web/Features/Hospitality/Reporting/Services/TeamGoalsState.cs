using AuraStay.Web.Features.Hospitality.Reporting.Models;

namespace AuraStay.Web.Features.Hospitality.Reporting.Services;

/// <summary>Demostración por instancia de Reportes; no comparte datos ni escribe en la base.</summary>
public sealed class TeamGoalsState
{
    public IReadOnlyList<TeamMember> Members { get; } =
    [
        new(1, "Sofía Vega", "Gerente", TeamArea.Management),
        new(2, "Ana López", "Recepción Matutino", TeamArea.Reception),
        new(3, "Carlos Ruiz", "Recepción Vespertino", TeamArea.Reception),
        new(4, "Diego Morales", "Recepción Nocturno", TeamArea.Reception),
        new(5, "Laura Díaz", "Operación y Bodega", TeamArea.Operations)
    ];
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
    public List<StaffGoal> Goals { get; } = [];
    private readonly Dictionary<(int, DateOnly), string> _notes = [];
    public DateOnly SeedMonth { get; }
    public DateOnly ActiveMonth { get; set; }

    public TeamGoalsState() : this(DateOnly.FromDateTime(DateTime.Today)) { }
    public TeamGoalsState(DateOnly today)
    {
        SeedMonth = new(today.Year, today.Month, 1);
        ActiveMonth = SeedMonth;
        Seed(1, "revpar", 2115); Seed(1, "waste", 2.8m); Seed(1, "direct", 37);
        SeedManual(1, "Revisión semanal de bloqueos", "#", 4, 3);
        Seed(2, "balanced", 100); Seed(2, "chat", 4); Seed(2, "upsell", 11500);
        SeedManual(2, "Capacitación de protocolo check-in", "Sí/No", 1, 1);
        Seed(3, "balanced", 88); Seed(3, "chat", 12); Seed(3, "upsell", 8200);
        SeedManual(3, "Seguimiento de cotizaciones", "#", 10, 8);
        Seed(4, "balanced", 96); Seed(4, "chat", 14); Seed(4, "bookings", 10);
        SeedManual(4, "Revisión del protocolo nocturno", "Sí/No", 1, 0);
        Seed(5, "counts", 4); Seed(5, "delivery", 82); Seed(5, "inventory", 97);
        SeedManual(5, "Organización de bodega por zona", "%", 100, 65);
    }

    public StaffGoal Draft(int memberId, DateOnly month) => new()
    {
        MemberId = memberId, Origin = GoalOrigin.Manual, Start = month, End = month.AddMonths(1).AddDays(-1)
    };
    public decimal SampleActual(int memberId, string key) => Goals.FirstOrDefault(g => g.MemberId == memberId && g.MetricKey == key)?.Actual
        ?? key switch { "occupancy" => 76, "revpar" => 2115, "direct" => 37, "waste" => 2.8m, "blocked" => 4, "balanced" => 94, "chat" => 11, "upsell" => 9200, "bookings" => 12, "counts" => 3, "delivery" => 90, "inventory" => 96, _ => 0 };
    public string Notes(int memberId, DateOnly month) => _notes.GetValueOrDefault((memberId, month), "");
    public void SaveNotes(int memberId, DateOnly month, string value) => _notes[(memberId, month)] = value.Trim();
    public string? Save(StaffGoal goal)
    {
        var member = Members.FirstOrDefault(m => m.Id == goal.MemberId);
        if (member is null) return "Selecciona un colaborador.";
        if (string.IsNullOrWhiteSpace(goal.Title) || goal.Title.Length > 120) return "Escribe un título de hasta 120 caracteres.";
        if (goal.Target < 0 || goal.Target > 100000000 || goal.Actual < 0 || goal.Actual > 100000000) return "Los valores deben estar entre 0 y 100,000,000.";
        if (goal.Rule == GoalRule.Minimum && goal.Target == 0) return "La meta mínima debe ser mayor que cero.";
        if (goal.Unit is not ("%" or "$" or "#" or "Sí/No" or "min")) return "Selecciona una unidad válida.";
        if (goal.Unit == "%" && (goal.Target > 100 || goal.Actual > 100)) return "Un porcentaje debe estar entre 0 y 100.";
        if (goal.Unit == "Sí/No" && (goal.Target != 1 || goal.Rule != GoalRule.Minimum || goal.Actual is not (0 or 1))) return "Para Sí/No, el objetivo es Sí (1), con condición Al menos.";
        if (goal.End < goal.Start) return "La vigencia no es válida.";
        if (goal.Origin == GoalOrigin.Automatic)
        {
            var metric = Metrics.FirstOrDefault(m => m.Key == goal.MetricKey && m.Area == member.Area);
            if (metric is null) return "Selecciona una métrica del puesto del colaborador.";
            if (Goals.Any(g => g.Id != goal.Id && g.MemberId == goal.MemberId && g.MetricKey == metric.Key && g.Start <= goal.End && g.End >= goal.Start)) return "Esta métrica ya está asignada en esa vigencia. Puedes editar su objetivo desde el expediente.";
            goal.Title = metric.Title; goal.Unit = metric.Unit;
            goal.Actual = SampleActual(goal.MemberId, metric.Key);
        }
        goal.Title = goal.Title.Trim();
        var index = Goals.FindIndex(g => g.Id == goal.Id);
        if (index < 0) Goals.Add(goal.Copy()); else Goals[index] = goal.Copy();
        return null;
    }
    public int ApplyTemplate(TeamArea area, DateOnly month)
    {
        var added = 0;
        foreach (var member in Members.Where(m => m.Area == area))
        foreach (var metric in TemplateMetrics(area))
        {
            var goal = Draft(member.Id, month);
            goal.Origin = GoalOrigin.Automatic; goal.MetricKey = metric.Key; goal.Title = metric.Title;
            goal.Unit = metric.Unit; goal.Rule = metric.Rule; goal.Target = metric.Target;
            if (Save(goal) is null) added++;
        }
        return added;
    }
    public static IEnumerable<GoalMetric> TemplateMetrics(TeamArea area)
    {
        string[] keys = area switch { TeamArea.Management => ["revpar", "direct", "waste"], TeamArea.Reception => ["balanced", "chat", "upsell"], _ => ["counts", "delivery", "inventory"] };
        return keys.Select(key => Metrics.Single(m => m.Key == key));
    }
    private void Seed(int memberId, string key, decimal actual)
    {
        var metric = Metrics.Single(m => m.Key == key);
        var goal = Draft(memberId, SeedMonth);
        goal.Origin = GoalOrigin.Automatic; goal.MetricKey = key; goal.Title = metric.Title;
        goal.Unit = metric.Unit; goal.Rule = metric.Rule; goal.Target = metric.Target; goal.Actual = actual;
        Goals.Add(goal);
    }
    private void SeedManual(int memberId, string title, string unit, decimal target, decimal actual)
    {
        var goal = Draft(memberId, SeedMonth);
        goal.Title = title; goal.Unit = unit; goal.Target = target; goal.Actual = actual;
        Goals.Add(goal);
    }
}
