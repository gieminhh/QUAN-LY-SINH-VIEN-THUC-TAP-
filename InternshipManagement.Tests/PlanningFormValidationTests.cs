using System.ComponentModel.DataAnnotations;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.ViewModels.Planning;

namespace InternshipManagement.Tests;

public class PlanningFormValidationTests
{
    [Fact]
    public void MilestoneForm_RejectsMissingFieldsAndEndBeforeStart()
    {
        var empty = Validate(new MilestoneForm());

        Assert.Contains(empty, result => result.MemberNames.Contains(nameof(MilestoneForm.Title)));
        Assert.Contains(empty, result => result.MemberNames.Contains(nameof(MilestoneForm.StartDate)));
        Assert.Contains(empty, result => result.MemberNames.Contains(nameof(MilestoneForm.DueDate)));

        var reversed = Validate(new MilestoneForm
        {
            Title = "Tuần 1",
            StartDate = new DateTime(2026, 12, 10),
            DueDate = new DateTime(2026, 12, 9)
        });

        Assert.Contains(reversed, result => result.MemberNames.Contains(nameof(MilestoneForm.DueDate)));
    }

    [Theory]
    [InlineData(ProjectTaskStatuses.Todo, true)]
    [InlineData(ProjectTaskStatuses.InProgress, true)]
    [InlineData(ProjectTaskStatuses.Done, true)]
    [InlineData("CANCELLED", false)]
    public void ProjectTaskForm_OnlyAcceptsSupportedStatuses(string status, bool isValid)
    {
        var results = Validate(new ProjectTaskForm
        {
            Title = "Hoàn thành báo cáo",
            ExpectedResult = "Nộp bản báo cáo",
            DueDate = new DateTime(2026, 12, 10),
            Status = status
        });

        Assert.Equal(isValid, results.Count == 0);
    }

    [Fact]
    public void ProjectTaskForm_RequiresExpectedResultAndDeadline()
    {
        var results = Validate(new ProjectTaskForm { Title = "Task" });

        Assert.Contains(results, result => result.MemberNames.Contains(nameof(ProjectTaskForm.ExpectedResult)));
        Assert.Contains(results, result => result.MemberNames.Contains(nameof(ProjectTaskForm.DueDate)));
    }

    private static List<ValidationResult> Validate(object model)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(
            model,
            new ValidationContext(model),
            results,
            validateAllProperties: true);
        return results;
    }
}
