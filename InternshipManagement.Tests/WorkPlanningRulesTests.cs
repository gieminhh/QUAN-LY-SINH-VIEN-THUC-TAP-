using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;

namespace InternshipManagement.Tests;

public class WorkPlanningRulesTests
{
    [Theory]
    [InlineData(30)]
    [InlineData(31)]
    [InlineData(32)]
    [InlineData(33)]
    [InlineData(34)]
    [InlineData(35)]
    [InlineData(36)]
    public void EveryDayInTheSameWeekMapsToMondayThroughSunday(int offset)
    {
        var range = WorkPlanningRules.WeekRange(new DateTime(2026, 11, 1).AddDays(offset - 1), new DateTime(2026, 11, 1), new DateTime(2026, 12, 31));
        Assert.Equal(new DateTime(2026, 11, 30), range.Start);
        Assert.Equal(new DateTime(2026, 12, 6), range.End);
    }

    [Fact]
    public void FirstAndLastWeeksAreClippedToCampaignDates()
    {
        Assert.Equal((new DateTime(2026, 12, 2), new DateTime(2026, 12, 6)), WorkPlanningRules.WeekRange(new DateTime(2026, 12, 3), new DateTime(2026, 12, 2), new DateTime(2027, 1, 10)));
        Assert.Equal((new DateTime(2026, 11, 30), new DateTime(2026, 12, 4)), WorkPlanningRules.WeekRange(new DateTime(2026, 12, 3), new DateTime(2026, 11, 1), new DateTime(2026, 12, 4)));
    }

    [Fact]
    public void AWeekMayCrossCalendarYear()
    {
        var range = WorkPlanningRules.WeekRange(new DateTime(2027, 1, 1), new DateTime(2026, 12, 1), new DateTime(2027, 2, 1));
        Assert.Equal((new DateTime(2026, 12, 28), new DateTime(2027, 1, 3)), range);
    }

    [Theory]
    [InlineData(1, 5, true)]
    [InlineData(2, 4, true)]
    [InlineData(0, 4, false)]
    [InlineData(2, 6, false)]
    [InlineData(4, 2, false)]
    public void TaskScheduleMustFitMilestoneIncludingBothEndpoints(int start, int end, bool valid)
    {
        var baseline = new DateTime(2026, 12, 1);
        Assert.Equal(valid, WorkPlanningRules.Contains(baseline.AddDays(1), baseline.AddDays(5), baseline.AddDays(start), baseline.AddDays(end)));
    }

    [Theory]
    [InlineData(WorkTaskStatuses.Todo, -1, true)]
    [InlineData(WorkTaskStatuses.InProgress, -1, true)]
    [InlineData(WorkTaskStatuses.PendingReview, -1, true)]
    [InlineData(WorkTaskStatuses.Todo, 0, false)]
    [InlineData(WorkTaskStatuses.Todo, 1, false)]
    [InlineData(WorkTaskStatuses.Completed, -1, false)]
    [InlineData(WorkTaskStatuses.Cancelled, -1, false)]
    public void DueDateLastsUntilEndOfVietnamDayAndTerminalTasksAreNotOverdue(string status, int offset, bool expected)
    {
        var today = new DateTime(2026, 12, 5);
        Assert.Equal(expected, WorkPlanningRules.IsOverdue(new WorkTask { Status = status, DueOn = today.AddDays(offset) }, today));
    }

    [Fact]
    public void MyTaskDeadlineClassificationHandlesOverdueAndThreeDayBoundary()
    {
        var now = new DateTime(2026, 12, 5, 15, 30, 0);

        Assert.Equal(MyTaskDeadlineState.Overdue,
            MyTaskRules.ClassifyDeadline(now.Date.AddDays(-1), WorkTaskStatuses.Todo, now));
        Assert.Equal(MyTaskDeadlineState.DueSoon,
            MyTaskRules.ClassifyDeadline(now.Date.AddDays(MyTaskRules.DueSoonDays), WorkTaskStatuses.InProgress, now));
        Assert.Equal(MyTaskDeadlineState.Normal,
            MyTaskRules.ClassifyDeadline(now.Date.AddDays(MyTaskRules.DueSoonDays + 1), WorkTaskStatuses.Todo, now));
    }

    [Fact]
    public void CompletedOrMissingDeadlineIsNotClassifiedAsDue()
    {
        var now = new DateTime(2026, 12, 5, 15, 30, 0);

        Assert.Equal(MyTaskDeadlineState.Normal,
            MyTaskRules.ClassifyDeadline(now.Date.AddDays(-1), WorkTaskStatuses.Completed, now));
        Assert.Equal(MyTaskDeadlineState.Normal,
            MyTaskRules.ClassifyDeadline(null, WorkTaskStatuses.Todo, now));
    }

    [Fact]
    public void StudentCannotAccessAnotherStudentsTask()
    {
        Assert.False(MyTaskRules.CanAccessTask("student-b", "student-a"));
        Assert.True(MyTaskRules.CanAccessTask("student-a", "student-a"));
    }
}
