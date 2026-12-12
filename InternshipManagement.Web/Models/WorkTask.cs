using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

public static class AssignmentTaskStatuses
{
    public const string Todo = "TODO";
    public const string InProgress = "IN_PROGRESS";
    public const string PendingReview = "PENDING_REVIEW";
    public const string Completed = "COMPLETED";

    public static readonly string[] All = [Todo, InProgress, PendingReview, Completed];

    public static string GetDisplayName(string status) => status switch
    {
        Todo => "Cần làm (To-do)",
        InProgress => "Đang thực hiện (In Progress)",
        PendingReview => "Chờ duyệt (Pending Review)",
        Completed => "Đã hoàn thành (Completed)",
        _ => status
    };

    public static string GetBadgeClass(string status) => status switch
    {
        Todo => "bg-secondary",
        InProgress => "bg-primary",
        PendingReview => "bg-warning text-dark",
        Completed => "bg-success",
        _ => "bg-light text-dark"
    };
}

[Table("assignment_tasks")]
public class AssignmentTask
{
    [Key]
    [Column("id")]
    public ulong Id { get; set; }

    [Column("assignment_id")]
    public ulong AssignmentId { get; set; }

    [Column("milestone_id")]
    public ulong? MilestoneId { get; set; }

    [Required]
    [MaxLength(250)]
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Column("description")]
    public string? Description { get; set; }

    [Column("expected_result")]
    public string? ExpectedResult { get; set; }

    [NotMapped]
    public bool IsOverdue => Status != AssignmentTaskStatuses.Completed && DueAt < Sprint3Values.VietnamNow;

    [Column("due_at")]
    public DateTime DueAt { get; set; }

    [Required]
    [MaxLength(30)]
    [Column("status")]
    public string Status { get; set; } = AssignmentTaskStatuses.Todo;

    [Column("completed_at")]
    public DateTime? CompletedAt { get; set; }

    [Required]
    [MaxLength(255)]
    [Column("created_by_user_id")]
    public string CreatedByUserId { get; set; } = string.Empty;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey(nameof(AssignmentId))]
    public virtual StudentAssignment? Assignment { get; set; }

    public virtual AssignmentMilestone? Milestone { get; set; }

    [ForeignKey(nameof(CreatedByUserId))]
    public virtual ApplicationUser? CreatedByUser { get; set; }

    public virtual ICollection<TaskStatusHistory> StatusHistories { get; set; } = new List<TaskStatusHistory>();
}
