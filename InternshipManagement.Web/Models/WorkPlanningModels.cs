using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

public static class WorkTaskStatuses
{
    public const string Todo = "TODO", InProgress = "IN_PROGRESS", PendingReview = "PENDING_REVIEW", Completed = "COMPLETED", Cancelled = "CANCELLED";
    public static readonly string[] All = [Todo, InProgress, PendingReview, Completed, Cancelled];
    public static string Label(string status) => status switch
    {
        Todo => "Cần làm",
        InProgress => "Đang thực hiện",
        PendingReview => "Chờ giảng viên duyệt",
        Completed => "Hoàn thành",
        Cancelled => "Đã hủy",
        _ => status
    };
}

[Table("work_milestones")]
public class WorkMilestone
{
    public ulong Id { get; set; }
    public ulong CampaignId { get; set; }
    [MaxLength(255)] public string StudentId { get; set; } = "";
    public bool IsWeeklyPlan { get; set; }
    [MaxLength(250)] public string Title { get; set; } = "";
    [MaxLength(4000)] public string? Description { get; set; }
    [MaxLength(2000)] public string ExpectedResult { get; set; } = "";
    [Column(TypeName = "date")] public DateTime StartsOn { get; set; }
    [Column(TypeName = "date")] public DateTime DueOn { get; set; }
    public int Revision { get; set; }
    [MaxLength(255)] public string CreatedById { get; set; } = "";
    [MaxLength(255)] public string UpdatedById { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public Campaign? Campaign { get; set; }
    public ApplicationUser? Student { get; set; }
    public ICollection<WorkTask> Tasks { get; set; } = new List<WorkTask>();
}

[Table("work_tasks")]
public class WorkTask
{
    public ulong Id { get; set; }
    public ulong MilestoneId { get; set; }
    [MaxLength(250)] public string Title { get; set; } = "";
    [MaxLength(4000)] public string? Description { get; set; }
    [MaxLength(2000)] public string ExpectedResult { get; set; } = "";
    [Column(TypeName = "date")] public DateTime StartsOn { get; set; }
    [Column(TypeName = "date")] public DateTime DueOn { get; set; }
    [MaxLength(30)] public string Status { get; set; } = WorkTaskStatuses.Todo;
    public DateTime? CompletedAt { get; set; }
    public int Revision { get; set; }
    [MaxLength(255)] public string CreatedById { get; set; } = "";
    [MaxLength(255)] public string UpdatedById { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public WorkMilestone? Milestone { get; set; }
}

[Table("work_change_audits")]
public class WorkChangeAudit
{
    public ulong Id { get; set; }
    public ulong CampaignId { get; set; }
    [MaxLength(255)] public string StudentId { get; set; } = "";
    [MaxLength(20)] public string EntityKind { get; set; } = "";
    public ulong EntityId { get; set; }
    [MaxLength(255)] public string ActorId { get; set; } = "";
    [MaxLength(180)] public string ActorName { get; set; } = "";
    [MaxLength(2000)] public string Summary { get; set; } = "";
    [MaxLength(1000)] public string Reason { get; set; } = "";
    public string? BeforeJson { get; set; }
    public string AfterJson { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
