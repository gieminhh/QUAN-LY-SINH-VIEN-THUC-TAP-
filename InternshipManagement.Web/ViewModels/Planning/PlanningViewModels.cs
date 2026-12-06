using System.ComponentModel.DataAnnotations;
using InternshipManagement.Web.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace InternshipManagement.Web.ViewModels.Planning;

public sealed class PlanningViewModel
{
    public ulong? AssignmentId { get; set; }
    public string StudentName { get; set; } = string.Empty;
    public string CampaignName { get; set; } = string.Empty;
    public bool CanEdit { get; set; }
    public List<SelectListItem> AssignmentOptions { get; set; } = new();
    public List<ProjectMilestone> Milestones { get; set; } = new();
}

public sealed class MilestoneForm : IValidatableObject
{
    public ulong? Id { get; set; }
    public ulong AssignmentId { get; set; }

    [Required, StringLength(180)]
    public string Title { get; set; } = string.Empty;

    [StringLength(2000)]
    public string? Description { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime? StartDate { get; set; }

    [Required, DataType(DataType.Date)]
    public DateTime? DueDate { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (StartDate.HasValue && DueDate.HasValue &&
            DueDate.Value.Date < StartDate.Value.Date)
        {
            yield return new ValidationResult(
                "Hạn milestone phải từ ngày bắt đầu trở đi.",
                [nameof(DueDate)]);
        }
    }
}

public sealed class ProjectTaskForm : IValidatableObject
{
    public ulong? Id { get; set; }
    public ulong MilestoneId { get; set; }

    [Required, StringLength(180)]
    public string Title { get; set; } = string.Empty;

    [Required, StringLength(2000)]
    public string ExpectedResult { get; set; } = string.Empty;

    [Required, DataType(DataType.Date)]
    public DateTime? DueDate { get; set; }

    [Required]
    public string Status { get; set; } = ProjectTaskStatuses.Todo;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!ProjectTaskStatuses.IsValid(Status))
        {
            yield return new ValidationResult(
                "Trạng thái task không hợp lệ.",
                [nameof(Status)]);
        }
    }
}
