using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.ViewModels;

public record WorkProfile(ulong CampaignId, string StudentId, string CampaignName, string StudentName);

public class WorkMilestoneForm
{
    public ulong? Id { get; set; }
    public ulong CampaignId { get; set; }
    [Required] public string StudentId { get; set; } = "";
    public bool IsWeeklyPlan { get; set; }
    public int Revision { get; set; }
    [Required(ErrorMessage = "Nhập tiêu đề."), StringLength(250)] public string Title { get; set; } = "";
    [StringLength(4000)] public string? Description { get; set; }
    [Required(ErrorMessage = "Nhập kết quả cần đạt."), StringLength(2000)] public string ExpectedResult { get; set; } = "";
    [BindRequired, DataType(DataType.Date)] public DateTime StartsOn { get; set; }
    [DataType(DataType.Date)] public DateTime DueOn { get; set; }
    [StringLength(1000)] public string? Reason { get; set; }
}

public class WorkTaskForm
{
    public ulong? Id { get; set; }
    public ulong MilestoneId { get; set; }
    public int Revision { get; set; }
    [Required(ErrorMessage = "Nhập tên nhiệm vụ."), StringLength(250)] public string Title { get; set; } = "";
    [StringLength(4000)] public string? Description { get; set; }
    [Required(ErrorMessage = "Nhập kết quả cần đạt."), StringLength(2000)] public string ExpectedResult { get; set; } = "";
    [BindRequired, DataType(DataType.Date)] public DateTime StartsOn { get; set; }
    [BindRequired, DataType(DataType.Date)] public DateTime DueOn { get; set; }
    public string Status { get; set; } = WorkTaskStatuses.Todo;
    [StringLength(1000)] public string? Reason { get; set; }
    public List<SelectListItem> Milestones { get; set; } = [];
}

public class WorkPlanningBoard
{
    public List<WorkProfile> Profiles { get; set; } = [];
    public WorkProfile? Profile { get; set; }
    public bool CanEdit { get; set; }
    public DateTime Today { get; set; }
    public List<WorkMilestone> Milestones { get; set; } = [];
    public List<WorkChangeAudit> History { get; set; } = [];
}

public class WorkTaskDetail
{
    public WorkTask Task { get; set; } = null!;
    public bool CanEdit { get; set; }
    public bool IsOverdue { get; set; }
    public List<WorkChangeAudit> History { get; set; } = [];
    public bool CanStudentUpdate { get; set; }
    public bool CanApprove { get; set; }
}
