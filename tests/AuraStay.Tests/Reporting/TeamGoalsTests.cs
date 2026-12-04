using AuraStay.Web.Features.Hospitality.Reporting.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using Xunit;

namespace AuraStay.Tests.Reporting;

/// <summary>
/// Reglas puras de Metas del personal: estado, avance, ponderación y validación.
/// </summary>
/// <remarks>
/// Lo que toca la base —duplicados, versiones, plantillas, notas— está en
/// <see cref="StaffGoalStoreSqlTests"/>.
/// </remarks>
public sealed class TeamGoalsTests
{
    private static readonly DateOnly Month = new(2026, 12, 1);
    private static readonly TeamMember Clerk = new(Guid.CreateVersion7(), "Ana Recepción", "Recepción", TeamArea.Reception);

    [Theory]
    [InlineData(90, GoalStatus.Achieved)]
    [InlineData(89.99, GoalStatus.AtRisk)]
    [InlineData(75, GoalStatus.AtRisk)]
    [InlineData(74.99, GoalStatus.OffTarget)]
    public void Status_respects_boundary_values(double value, GoalStatus expected) =>
        Assert.Equal(expected, TeamGoalRules.Status((decimal)value));

    [Fact]
    public void Maximum_goals_reward_lower_values_and_handle_zero_limits()
    {
        var goal = new StaffGoal { Rule = GoalRule.Maximum, Target = 2, Actual = 2.8m };
        Assert.InRange(goal.Progress, 71, 72);
        goal.Actual = 1;
        Assert.Equal(100, goal.Progress);
        goal.Target = 0; goal.Actual = 1;
        Assert.Equal(0, goal.Progress);
        goal.Actual = 0;
        Assert.Equal(100, goal.Progress);
    }

    /// <summary>
    /// La prioridad alta pesa doble, y pasarse en una meta no tapa la que falta.
    /// </summary>
    [Fact]
    public void Priority_changes_weight_without_allowing_excess_to_hide_shortfalls()
    {
        StaffGoal[] goals = [new() { Target = 10, Actual = 20 }, new() { Target = 10, Actual = 5, Priority = GoalPriority.High }];
        Assert.InRange(TeamGoalRules.Average(goals), 66, 67);
        Assert.Equal(0, TeamGoalRules.Average([]));
    }

    [Fact]
    public void Quarterly_goals_cover_three_months()
    {
        var goal = new StaffGoal { Start = Month, End = Month.AddMonths(3).AddDays(-1) };
        Assert.True(goal.ActiveIn(Month.AddMonths(2)));
        Assert.False(goal.ActiveIn(Month.AddMonths(3)));
        Assert.False(goal.ActiveIn(Month.AddMonths(-1)));
    }

    /// <summary>
    /// Cada plantilla de puesto trae tres indicadores, todos de ese puesto.
    /// </summary>
    [Theory]
    [InlineData(TeamArea.Management)]
    [InlineData(TeamArea.Reception)]
    [InlineData(TeamArea.Operations)]
    public void Each_template_has_three_metrics_of_its_area(TeamArea area)
    {
        var metrics = StaffGoalCatalog.Template(area).ToArray();
        Assert.Equal(3, metrics.Length);
        Assert.All(metrics, m => Assert.Equal(area, m.Area));
        Assert.Equal(metrics.Length, metrics.Select(m => m.Key).Distinct().Count());
    }

    [Fact]
    public void A_valid_catalog_goal_passes()
    {
        Assert.Null(TeamGoalRules.Validate(Catalog("chat"), Clerk));
    }

    [Fact]
    public void A_metric_from_another_area_is_rejected()
    {
        Assert.NotNull(TeamGoalRules.Validate(Catalog("revpar"), Clerk));
    }

    [Fact]
    public void A_catalog_metric_keeps_its_unit()
    {
        var goal = Catalog("chat");
        goal.Unit = "%";
        Assert.NotNull(TeamGoalRules.Validate(goal, Clerk));
    }

    [Theory]
    [InlineData(101, 0)]
    [InlineData(50, 101)]
    [InlineData(-1, 0)]
    public void Percentages_outside_range_are_rejected(double target, double actual)
    {
        var goal = Custom("%");
        goal.Target = (decimal)target;
        goal.Actual = (decimal)actual;
        Assert.NotNull(TeamGoalRules.Validate(goal, Clerk));
    }

    [Fact]
    public void Yes_no_goals_only_accept_yes_as_target_and_zero_or_one_as_progress()
    {
        var goal = Custom("Sí/No");
        goal.Target = 1;
        Assert.Null(TeamGoalRules.Validate(goal, Clerk));
        goal.Actual = 0.5m;
        Assert.NotNull(TeamGoalRules.Validate(goal, Clerk));
        goal.Actual = 1; goal.Rule = GoalRule.Maximum;
        Assert.NotNull(TeamGoalRules.Validate(goal, Clerk));
    }

    /// <summary>
    /// Una meta personalizada no puede colarse como si fuera del catálogo.
    /// </summary>
    [Fact]
    public void A_custom_goal_cannot_carry_a_catalog_key()
    {
        var goal = Custom("#");
        goal.MetricKey = "chat";
        Assert.NotNull(TeamGoalRules.Validate(goal, Clerk));
    }

    [Fact]
    public void A_blank_title_and_a_period_not_starting_on_day_one_are_rejected()
    {
        var blank = Custom("#");
        blank.Title = "   ";
        Assert.NotNull(TeamGoalRules.Validate(blank, Clerk));

        var shifted = Custom("#");
        shifted.Start = Month.AddDays(3);
        Assert.NotNull(TeamGoalRules.Validate(shifted, Clerk));
    }

    [Fact]
    public void Access_never_lets_staff_manage_their_own_goals()
    {
        var self = Guid.CreateVersion7();
        var supervisor = new StaffGoalAccess(self, CanManage: true, IsOwner: false);
        Assert.False(supervisor.CanManageMember(self));
        Assert.True(supervisor.CanManageMember(Guid.CreateVersion7()));

        var owner = supervisor with { IsOwner = true };
        Assert.True(owner.CanManageMember(self));

        var reader = new StaffGoalAccess(self, CanManage: false, IsOwner: true);
        Assert.False(reader.CanManageMember(Guid.CreateVersion7()));
    }

    private static StaffGoal Catalog(string key)
    {
        var metric = StaffGoalCatalog.Find(key)!;
        return new StaffGoal
        {
            MemberId = Clerk.Id, Origin = GoalOrigin.Catalog, MetricKey = key, Title = metric.Title,
            Unit = metric.Unit, Rule = metric.Rule, Target = metric.Target, Start = Month, End = Month.AddMonths(1).AddDays(-1)
        };
    }

    private static StaffGoal Custom(string unit) => new()
    {
        MemberId = Clerk.Id, Origin = GoalOrigin.Custom, Title = "Meta del mes", Unit = unit,
        Rule = GoalRule.Minimum, Target = 10, Start = Month, End = Month.AddMonths(1).AddDays(-1)
    };
}
