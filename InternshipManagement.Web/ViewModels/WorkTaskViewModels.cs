using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.ViewModels;

public class WorkTaskListViewModel
{
    public StudentAssignment? Assignment { get; set; }
    public AssignmentProgressView? Progress { get; set; }
    public List<AssignmentMilestone> Milestones { get; set; } = new();
    public List<AssignmentTask> UnassignedTasks { get; set; } = new();
    public bool IsStudent { get; set; }
    public bool IsLecturer { get; set; }
    public bool CanManageTasks { get; set; }
    public bool CanManageMilestones { get; set; }
    public List<StudentAssignment> LecturerAssignments { get; set; } = new();
    public ulong? SelectedAssignmentId { get; set; }
}

public class WorkMilestoneCreateViewModel
{
    [Required]
    public ulong AssignmentId { get; set; }

    [Required(ErrorMessage = "Tiêu đề mốc công việc không được để trống")]
    [MaxLength(250, ErrorMessage = "Tiêu đề tối đa 250 ký tự")]
    [Display(Name = "Tiêu đề mốc")]
    public string Title { get; set; } = string.Empty;

    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [Display(Name = "Ngày bắt đầu")]
    [DataType(DataType.Date)]
    public DateTime? StartsOn { get; set; }

    [BindRequired]
    [Required(ErrorMessage = "Hạn hoàn thành mốc không được để trống")]
    [Display(Name = "Hạn hoàn thành")]
    [DataType(DataType.Date)]
    public DateTime DueOn { get; set; } = DateTime.UtcNow.Date.AddDays(14);
}

public class WorkTaskCreateViewModel
{
    [Required]
    public ulong AssignmentId { get; set; }

    [Display(Name = "Thuộc mốc công việc")]
    public ulong? MilestoneId { get; set; }

    [Required(ErrorMessage = "Tiêu đề nhiệm vụ không được để trống")]
    [MaxLength(250, ErrorMessage = "Tiêu đề tối đa 250 ký tự")]
    [Display(Name = "Tên nhiệm vụ")]
    public string Title { get; set; } = string.Empty;

    [Display(Name = "Mô tả chi tiết")]
    public string? Description { get; set; }

    [Display(Name = "Kết quả dự kiến")]
    public string? ExpectedResult { get; set; }

    [BindRequired]
    [Required(ErrorMessage = "Hạn hoàn thành không được để trống")]
    [Display(Name = "Hạn hoàn thành")]
    public DateTime DueAt { get; set; } = DateTime.UtcNow.AddDays(7);

    public List<SelectListItem> MilestoneOptions { get; set; } = new();
}

public class WorkTaskChangeStatusViewModel
{
    [BindRequired]
    public long ExpectedVersion { get; set; }

    [Required]
    public ulong TaskId { get; set; }

    [Required(ErrorMessage = "Vui lòng chọn trạng thái mới")]
    public string NewStatus { get; set; } = string.Empty;

    [MaxLength(1000, ErrorMessage = "Ghi chú tối đa 1000 ký tự")]
    [Display(Name = "Ghi chú / Nhận xét thay đổi")]
    public string? Note { get; set; }
}

public class WorkTaskDetailsViewModel
{
    public AssignmentTask Task { get; set; } = null!;
    public List<string> AllowedStatuses { get; set; } = new();
}
