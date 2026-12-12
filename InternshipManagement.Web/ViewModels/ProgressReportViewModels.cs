using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.ViewModels;

public class ProgressReportListViewModel
{
    public StudentAssignment? Assignment { get; set; }
    public AssignmentProgressView? Progress { get; set; }
    public List<ProgressReport> Reports { get; set; } = new();
    public bool IsStudent { get; set; }
    public bool IsLecturer { get; set; }
    public bool CanSubmitReport { get; set; }
    public List<StudentAssignment> LecturerAssignments { get; set; } = new();
    public ulong? SelectedAssignmentId { get; set; }
}

public class ProgressReportCreateViewModel
{
    public bool SaveAsDraft { get; set; }
    [Required]
    public ulong AssignmentId { get; set; }

    [Display(Name = "Mốc công việc liên kết (tùy chọn)")]
    public ulong? MilestoneId { get; set; }

    [Required]
    [Display(Name = "Loại báo cáo")]
    public string ReportType { get; set; } = ProgressReportTypes.ProjectProgress;

    [Required(ErrorMessage = "Tiêu đề báo cáo không được để trống")]
    [MaxLength(250, ErrorMessage = "Tiêu đề tối đa 250 ký tự")]
    [Display(Name = "Tiêu đề báo cáo / Nhật ký")]
    public string Title { get; set; } = string.Empty;

    [BindRequired]
    [Required(ErrorMessage = "Ngày bắt đầu kỳ báo cáo không được để trống")]
    [Display(Name = "Từ ngày")]
    [DataType(DataType.Date)]
    public DateTime PeriodStart { get; set; } = DateTime.UtcNow.Date.AddDays(-7);

    [BindRequired]
    [Required(ErrorMessage = "Ngày kết thúc kỳ báo cáo không được để trống")]
    [Display(Name = "Đến ngày")]
    [DataType(DataType.Date)]
    public DateTime PeriodEnd { get; set; } = DateTime.UtcNow.Date;

    [Required(ErrorMessage = "Nội dung công việc đã thực hiện không được để trống")]
    [Display(Name = "Nội dung công việc đã làm")]
    public string WorkDone { get; set; } = string.Empty;

    [Display(Name = "Tóm tắt kết quả đạt được")]
    public string? ResultSummary { get; set; }

    [Display(Name = "Khó khăn / Vướng mắc gặp phải")]
    public string? Difficulties { get; set; }

    [Display(Name = "Kế hoạch công việc tiếp theo")]
    public string? NextPlan { get; set; }

    [Display(Name = "Tệp đính kèm (PDF hoặc Word .docx, tối đa 15MB)")]
    public IFormFile? Attachment { get; set; }

    public List<SelectListItem> MilestoneOptions { get; set; } = new();
    public string CampaignKind { get; set; } = CampaignKinds.Project;
}

public class ProgressReportEditViewModel
{
    public bool SaveAsDraft { get; set; }
    [BindRequired]
    public long ExpectedVersion { get; set; }

    [Required]
    public ulong ReportId { get; set; }

    [Required]
    public ulong AssignmentId { get; set; }

    [Display(Name = "Mốc công việc liên kết (tùy chọn)")]
    public ulong? MilestoneId { get; set; }

    [Required]
    [Display(Name = "Loại báo cáo")]
    public string ReportType { get; set; } = ProgressReportTypes.ProjectProgress;

    [Required(ErrorMessage = "Tiêu đề báo cáo không được để trống")]
    [MaxLength(250, ErrorMessage = "Tiêu đề tối đa 250 ký tự")]
    [Display(Name = "Tiêu đề báo cáo / Nhật ký")]
    public string Title { get; set; } = string.Empty;

    [BindRequired]
    [Required(ErrorMessage = "Ngày bắt đầu kỳ báo cáo không được để trống")]
    [Display(Name = "Từ ngày")]
    [DataType(DataType.Date)]
    public DateTime PeriodStart { get; set; }

    [BindRequired]
    [Required(ErrorMessage = "Ngày kết thúc kỳ báo cáo không được để trống")]
    [Display(Name = "Đến ngày")]
    [DataType(DataType.Date)]
    public DateTime PeriodEnd { get; set; }

    [Required(ErrorMessage = "Nội dung công việc đã thực hiện không được để trống")]
    [Display(Name = "Nội dung công việc đã làm")]
    public string WorkDone { get; set; } = string.Empty;

    [Display(Name = "Tóm tắt kết quả đạt được")]
    public string? ResultSummary { get; set; }

    [Display(Name = "Khó khăn / Vướng mắc gặp phải")]
    public string? Difficulties { get; set; }

    [Display(Name = "Kế hoạch công việc tiếp theo")]
    public string? NextPlan { get; set; }

    public string Status { get; set; } = ProgressReportStatuses.Submitted;

    [Display(Name = "Tải lên tệp đính kèm mới (bổ sung, tối đa 15 MB)")]
    public IFormFile? NewAttachment { get; set; }

    public List<ReportAttachment> ExistingAttachments { get; set; } = new();
    public List<SelectListItem> MilestoneOptions { get; set; } = new();
}

public class ProgressReportDetailsViewModel
{
    public ProgressReport Report { get; set; } = null!;
    public List<ProgressReportVersion> Versions { get; set; } = [];
    public bool CanEdit { get; set; }
    public bool CanReview { get; set; }
    public bool CanMentorReview { get; set; }
    public bool IsStudent { get; set; }
}

public class ReportReviewSubmitViewModel
{
    [BindRequired]
    public long ExpectedVersion { get; set; }

    [Required]
    public ulong ReportId { get; set; }

    [BindRequired]
    [Required(ErrorMessage = "Vui lòng chọn quyết định xét duyệt")]
    public string Action { get; set; } = ReportReviewActions.Comment;

    [Display(Name = "Nội dung nhận xét / Ý kiến phản hồi")]
    public string? CommentText { get; set; }
}
