using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

public static class ProgressReportTypes
{
    public const string Final = "FINAL";
    public const string InternshipProgress = "INTERNSHIP_PROGRESS";
    public const string ProjectProgress = "PROJECT_PROGRESS";
    public const string InternshipDiary = "INTERNSHIP_DIARY";

    public static string GetDisplayName(string type) => type switch
    {
        Final => "Báo cáo cuối kỳ",
        InternshipProgress => "Báo cáo tiến độ thực tập",
        ProjectProgress => "Báo cáo tiến độ đồ án",
        InternshipDiary => "Nhật ký thực tập",
        _ => type
    };
}

public static class ProgressReportStatuses
{
    public const string Draft = "DRAFT";
    public const string Submitted = "SUBMITTED";
    public const string RevisionRequested = "REVISION_REQUESTED";
    public const string Approved = "APPROVED";

    public static readonly string[] All = [Draft, Submitted, RevisionRequested, Approved];

    public static string GetDisplayName(string status) => status switch
    {
        Draft => "Bản nháp",
        Submitted => "Đã nộp (Chờ duyệt)",
        RevisionRequested => "Yêu cầu chỉnh sửa",
        Approved => "Đã phê duyệt",
        _ => status
    };

    public static string GetBadgeClass(string status) => status switch
    {
        Draft => "bg-secondary",
        Submitted => "bg-warning text-dark",
        RevisionRequested => "bg-danger",
        Approved => "bg-success",
        _ => "bg-secondary"
    };
}

[Table("progress_reports")]
public class ProgressReport
{
    [Key]
    [Column("id")]
    public ulong Id { get; set; }

    [Column("assignment_id")]
    public ulong AssignmentId { get; set; }

    [Column("milestone_id")]
    public ulong? MilestoneId { get; set; }

    [Required]
    [MaxLength(50)]
    [Column("report_type")]
    public string ReportType { get; set; } = ProgressReportTypes.ProjectProgress;

    [Required]
    [MaxLength(250)]
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Column("period_start", TypeName = "date")]
    public DateTime PeriodStart { get; set; }

    [Column("period_end", TypeName = "date")]
    public DateTime PeriodEnd { get; set; }

    [Required]
    [Column("work_done")]
    public string WorkDone { get; set; } = string.Empty;

    [Column("result_summary")]
    public string? ResultSummary { get; set; }

    [Column("difficulties")]
    public string? Difficulties { get; set; }

    [Column("next_plan")]
    public string? NextPlan { get; set; }

    [Required]
    [MaxLength(30)]
    [Column("status")]
    public string Status { get; set; } = ProgressReportStatuses.Submitted;

    [Column("mentor_status"), MaxLength(30)]
    public string MentorStatus { get; set; } = MentorReviewStatuses.Pending;

    [Required]
    [MaxLength(255)]
    [Column("submitted_by_user_id")]
    public string SubmittedByUserId { get; set; } = string.Empty;

    [Column("submitted_at")]
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey(nameof(AssignmentId))]
    public virtual StudentAssignment? Assignment { get; set; }

    public virtual AssignmentMilestone? Milestone { get; set; }

    [ForeignKey(nameof(SubmittedByUserId))]
    public virtual ApplicationUser? SubmittedByUser { get; set; }

    public virtual ICollection<ReportAttachment> Attachments { get; set; } = new List<ReportAttachment>();
    public virtual ICollection<ReportReview> Reviews { get; set; } = new List<ReportReview>();
}
