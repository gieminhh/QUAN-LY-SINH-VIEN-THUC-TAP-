using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

// ==================== ISSUE #36 ====================
[Table("change_requests")]
public class ChangeRequest
{
    [Key]
    [Column("id")]
    public ulong Id { get; set; }

    [Column("campaign_id")]
    public ulong CampaignId { get; set; }

    [Required, MaxLength(255)]
    [Column("student_user_id")]
    public string StudentUserId { get; set; } = string.Empty;

    [Required, MaxLength(30)]
    [Column("request_type")]
    public string RequestType { get; set; } = "TOPIC"; // TOPIC | PLACE

    [Column("old_topic_id")]
    public ulong? OldTopicId { get; set; }

    [Column("new_topic_id")]
    public ulong? NewTopicId { get; set; }

    [Column("old_place_id")]
    public ulong? OldPlaceId { get; set; }

    [Column("new_place_id")]
    public ulong? NewPlaceId { get; set; }

    [MaxLength(200)]
    [Column("new_position_title")]
    public string? NewPositionTitle { get; set; }

    [Required]
    [Column("reason", TypeName = "longtext")]
    public string Reason { get; set; } = string.Empty;

    [Required, MaxLength(20)]
    [Column("status")]
    public string Status { get; set; } = "PENDING"; // PENDING | APPROVED | REJECTED

    [Column("reviewer_note", TypeName = "longtext")]
    public string? ReviewerNote { get; set; }

    [MaxLength(255)]
    [Column("reviewed_by_user_id")]
    public string? ReviewedByUserId { get; set; }

    [Column("reviewed_at")]
    public DateTime? ReviewedAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(CampaignId))]
    public virtual Campaign? Campaign { get; set; }

    [ForeignKey(nameof(StudentUserId))]
    public virtual ApplicationUser? StudentUser { get; set; }

    [ForeignKey(nameof(OldTopicId))]
    public virtual Topic? OldTopic { get; set; }

    [ForeignKey(nameof(NewTopicId))]
    public virtual Topic? NewTopic { get; set; }

    [ForeignKey(nameof(OldPlaceId))]
    public virtual InternshipPlace? OldPlace { get; set; }

    [ForeignKey(nameof(NewPlaceId))]
    public virtual InternshipPlace? NewPlace { get; set; }

    [ForeignKey(nameof(ReviewedByUserId))]
    public virtual ApplicationUser? ReviewedByUser { get; set; }
}

// ==================== ISSUE #37 ====================
[Table("internship_milestones")]
public class InternshipMilestone
{
    [Key]
    [Column("id")]
    public ulong Id { get; set; }

    [Column("campaign_id")]
    public ulong CampaignId { get; set; }

    [Required, MaxLength(255)]
    [Column("lecturer_user_id")]
    public string LecturerUserId { get; set; } = string.Empty;

    [MaxLength(255)]
    [Column("student_user_id")]
    public string? StudentUserId { get; set; }

    [Range(1, 52)]
    [Column("week_number")]
    public int WeekNumber { get; set; } = 1;

    [Required, MaxLength(250)]
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Column("description", TypeName = "longtext")]
    public string? Description { get; set; }

    [Column("deliverables", TypeName = "longtext")]
    public string? Deliverables { get; set; }

    [Column("due_date")]
    public DateTime DueDate { get; set; } = DateTime.UtcNow.AddDays(7);

    [Required, MaxLength(30)]
    [Column("status")]
    public string Status { get; set; } = "IN_PROGRESS"; // PLANNED | IN_PROGRESS | COMPLETED

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(CampaignId))]
    public virtual Campaign? Campaign { get; set; }

    [ForeignKey(nameof(LecturerUserId))]
    public virtual ApplicationUser? LecturerUser { get; set; }

    [ForeignKey(nameof(StudentUserId))]
    public virtual ApplicationUser? StudentUser { get; set; }
}

// ==================== ISSUE #38 ====================
[Table("internship_progress_reports")]
public class InternshipProgressReport
{
    [Key]
    [Column("id")]
    public ulong Id { get; set; }

    [Column("campaign_id")]
    public ulong CampaignId { get; set; }

    [Column("milestone_id")]
    public ulong? MilestoneId { get; set; }

    [Required, MaxLength(255)]
    [Column("student_user_id")]
    public string StudentUserId { get; set; } = string.Empty;

    [Range(1, 52)]
    [Column("week_number")]
    public int WeekNumber { get; set; } = 1;

    [Required, MaxLength(250)]
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Required]
    [Column("work_done", TypeName = "longtext")]
    public string WorkDone { get; set; } = string.Empty;

    [Column("next_plan", TypeName = "longtext")]
    public string? NextPlan { get; set; }

    [Column("issues_encountered", TypeName = "longtext")]
    public string? IssuesEncountered { get; set; }

    [Range(0, 100)]
    [Column("completion_percent")]
    public int CompletionPercent { get; set; }

    [MaxLength(500)]
    [Column("evidence_url")]
    public string? EvidenceUrl { get; set; }

    [Required, MaxLength(30)]
    [Column("review_status")]
    public string ReviewStatus { get; set; } = "SUBMITTED"; // SUBMITTED | APPROVED | REVISION_REQUIRED

    [Column("lecturer_feedback", TypeName = "longtext")]
    public string? LecturerFeedback { get; set; }

    [Column("score", TypeName = "decimal(4,2)")]
    public decimal? Score { get; set; }

    [MaxLength(255)]
    [Column("reviewed_by_user_id")]
    public string? ReviewedByUserId { get; set; }

    [Column("reviewed_at")]
    public DateTime? ReviewedAt { get; set; }

    [Column("submitted_at")]
    public DateTime SubmittedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(CampaignId))]
    public virtual Campaign? Campaign { get; set; }

    [ForeignKey(nameof(MilestoneId))]
    public virtual InternshipMilestone? Milestone { get; set; }

    [ForeignKey(nameof(StudentUserId))]
    public virtual ApplicationUser? StudentUser { get; set; }

    [ForeignKey(nameof(ReviewedByUserId))]
    public virtual ApplicationUser? ReviewedByUser { get; set; }
}