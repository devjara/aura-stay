using System.Globalization;

namespace AuraStay.Web.Features.Hospitality.Reporting.Models;

public enum TeamArea { Management, Reception, Operations }
public enum GoalStatus { Achieved, AtRisk, OffTarget }
public enum GoalOrigin { Automatic, Manual }
public enum GoalRule { Minimum, Maximum }
public enum GoalPriority { Normal, High }

public sealed record TeamMember(int Id, string Name, string Role, TeamArea Area)
{
    public string Initials => string.Concat(Name.Split(' ').Take(2).Select(x => x[0]));
    public string AreaLabel => Area switch { TeamArea.Management => "Gerencia", TeamArea.Reception => "Recepción", _ => "Operación y Bodega" };
    public string Tone => Area switch { TeamArea.Management => "purple", TeamArea.Reception => "primary", _ => "info" };
}

public sealed record GoalMetric(string Key, string Title, TeamArea Area, string Unit, GoalRule Rule, decimal Target);

public sealed class StaffGoal
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public int MemberId { get; set; }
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
    public decimal Progress => Rule == GoalRule.Minimum
        ? Target <= 0 ? 100 : Math.Clamp(Actual / Target * 100, 0, 100)
        : Actual <= Target ? 100 : Actual == 0 ? 100 : Math.Clamp(Target / Actual * 100, 0, 100);
    public GoalStatus Status => TeamGoalRules.Status(Progress);
    public bool ActiveIn(DateOnly month) => Start <= month.AddMonths(1).AddDays(-1) && End >= month;
    public StaffGoal Copy() => (StaffGoal)MemberwiseClone();
}

public static class TeamGoalRules
{
    public static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-MX");
    public static GoalStatus Status(decimal progress) => progress >= 90 ? GoalStatus.Achieved : progress >= 75 ? GoalStatus.AtRisk : GoalStatus.OffTarget;
    public static string Label(GoalStatus status) => status switch { GoalStatus.Achieved => "Cumplido", GoalStatus.AtRisk => "En riesgo", _ => "Fuera de meta" };
    public static string Tone(GoalStatus status) => status switch { GoalStatus.Achieved => "success", GoalStatus.AtRisk => "warning", _ => "danger" };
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
}
