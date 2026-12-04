using AuraStay.Web.Features.Hospitality.Reporting.Models;
using AuraStay.Web.Features.Hospitality.Reporting.Services;
using Xunit;

namespace AuraStay.Tests.Reporting;

public sealed class TeamGoalsTests
{
    private static readonly DateOnly Month = new(2026, 12, 1);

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

    [Fact]
    public void Priority_changes_weight_without_allowing_excess_to_hide_shortfalls()
    {
        StaffGoal[] goals = [new() { Target = 10, Actual = 20 }, new() { Target = 10, Actual = 5, Priority = GoalPriority.High }];
        Assert.InRange(TeamGoalRules.Average(goals), 66, 67);
        Assert.Equal(0, TeamGoalRules.Average([]));
    }

    [Fact]
    public void Demo_instances_are_isolated_and_seed_twenty_goals_for_five_members()
    {
        var state = new TeamGoalsState(Month);
        Assert.Equal(5, state.Members.Count);
        Assert.Equal(20, state.Goals.Count);
        Assert.All(state.Members, m => Assert.Equal(4, state.Goals.Count(g => g.MemberId == m.Id)));
        Assert.All(Enum.GetValues<GoalStatus>(), status => Assert.Contains(state.Goals, g => g.Status == status));
        state.Goals.Clear();
        Assert.Equal(20, new TeamGoalsState(Month).Goals.Count);
    }

    [Fact]
    public void Templates_apply_to_every_member_of_the_role_and_skip_duplicates()
    {
        var state = new TeamGoalsState(Month);
        var next = Month.AddMonths(1);
        Assert.Equal(9, state.ApplyTemplate(TeamArea.Reception, next));
        Assert.Equal(0, state.ApplyTemplate(TeamArea.Reception, next));
        Assert.All(state.Goals.Where(g => g.ActiveIn(next)), g => Assert.Equal(TeamArea.Reception, state.Members.Single(m => m.Id == g.MemberId).Area));
        Assert.Equal(0, state.ApplyTemplate(TeamArea.Management, Month));
    }

    [Fact]
    public void Saving_manual_progress_recalculates_and_rejects_invalid_percentages()
    {
        var state = new TeamGoalsState(Month);
        var goal = state.Goals.Single(g => g.MemberId == 5 && g.Origin == GoalOrigin.Manual).Copy();
        var before = TeamGoalRules.Average(state.Goals);
        goal.Actual = 101;
        Assert.NotNull(state.Save(goal));
        Assert.Equal(65, state.Goals.Single(g => g.Id == goal.Id).Actual);
        goal.Actual = 100;
        Assert.Null(state.Save(goal));
        Assert.True(TeamGoalRules.Average(state.Goals) > before);
        goal.Actual = 0;
        Assert.Equal(100, state.Goals.Single(g => g.Id == goal.Id).Actual);
    }

    [Fact]
    public void Automatic_goals_keep_simulated_measurements_and_reject_cross_role_metrics()
    {
        var state = new TeamGoalsState(Month);
        var goal = state.Goals.First(g => g.MetricKey == "waste").Copy();
        goal.Actual = 0;
        Assert.Null(state.Save(goal));
        Assert.Equal(2.8m, state.Goals.Single(g => g.Id == goal.Id).Actual);
        goal.MemberId = 2;
        Assert.NotNull(state.Save(goal));
    }

    [Fact]
    public void Quarterly_goals_overlap_three_months_and_notes_are_month_scoped()
    {
        var goal = new StaffGoal { Start = Month, End = Month.AddMonths(3).AddDays(-1) };
        Assert.True(goal.ActiveIn(Month.AddMonths(2)));
        Assert.False(goal.ActiveIn(Month.AddMonths(3)));
        Assert.False(goal.ActiveIn(Month.AddMonths(-1)));
        var state = new TeamGoalsState(Month);
        state.SaveNotes(1, Month, "Acuerdo del mes");
        Assert.Equal("", state.Notes(2, Month));
        Assert.Equal("", state.Notes(1, Month.AddMonths(1)));
        Assert.Equal("Acuerdo del mes", state.Notes(1, Month));
    }
}
