using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

public static class ReportReviewActions
{
    public const string Comment = "COMMENT";
    public const string Approve = "APPROVE";
    public const string RequestRevision = "REQUEST_REVISION";

    public static readonly string[] All = [Comment, Approve, RequestRevision];

    public static string GetDisplayName(string action) => action switch
    {
        Comment => "Góp ý / Nhận xét",
        Approve => "Phê duyệt",
        RequestRevision => "Yêu cầu chỉnh sửa",
        _ => action
    };

    public static string GetBadgeClass(string action) => action switch
    {
        Comment => "bg-info text-dark",
        Approve => "bg-success",
        RequestRevision => "bg-danger",
        _ => "bg-secondary"
    };
}

[Table("report_reviews")]
public class ReportReview
{
    [Key]
    [Column("id")]
    public ulong Id { get; set; }

    [Column("report_id")]
    public ulong ReportId { get; set; }

    [Required]
    [MaxLength(255)]
    [Column("reviewer_user_id")]
    public string ReviewerUserId { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    [Column("action")]
    public string Action { get; set; } = ReportReviewActions.Comment;

    [Column("reviewer_role"), MaxLength(20)]
    public string ReviewerRole { get; set; } = "LECTURER";

    [Column("comment_text")]
    public string? CommentText { get; set; }

    [Column("reviewed_at")]
    public DateTime ReviewedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey(nameof(ReportId))]
    public virtual ProgressReport? Report { get; set; }

    [ForeignKey(nameof(ReviewerUserId))]
    public virtual ApplicationUser? ReviewerUser { get; set; }
}
