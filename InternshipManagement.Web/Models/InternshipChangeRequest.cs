using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

public static class InternshipChangeTypes
{
    public const string Topic = "TOPIC";
    public const string InternshipPlace = "INTERNSHIP_PLACE";
}

public static class InternshipChangeStatuses
{
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
}

public static class InternshipChangeRequestSource
{
    public static bool TryParse(string? value, out string changeType, out ulong sourceId)
    {
        changeType = string.Empty;
        sourceId = 0;
        var parts = value?.Split(':', 2);
        if (parts is not { Length: 2 }
            || (parts[0] != InternshipChangeTypes.Topic
                && parts[0] != InternshipChangeTypes.InternshipPlace)
            || !ulong.TryParse(parts[1], out sourceId)
            || sourceId == 0)
        {
            sourceId = 0;
            return false;
        }

        changeType = parts[0];
        return true;
    }
}

[Table("internship_change_requests")]
public class InternshipChangeRequest
{
    [Key]
    [Column("id")]
    public ulong Id { get; set; }

    [Column("campaign_id")]
    public ulong CampaignId { get; set; }

    [Required]
    [MaxLength(255)]
    [Column("student_user_id")]
    public string StudentUserId { get; set; } = string.Empty;

    [Required]
    [MaxLength(30)]
    [Column("change_type")]
    public string ChangeType { get; set; } = InternshipChangeTypes.InternshipPlace;

    [Column("source_id")]
    public ulong SourceId { get; set; }

    [Column("old_value_id")]
    public ulong OldValueId { get; set; }

    [Column("requested_value_id")]
    public ulong RequestedValueId { get; set; }

    [Required]
    [MaxLength(500)]
    [Column("old_value_snapshot")]
    public string OldValueSnapshot { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    [Column("requested_value_snapshot")]
    public string RequestedValueSnapshot { get; set; } = string.Empty;

    [Required]
    [Column("reason", TypeName = "longtext")]
    public string Reason { get; set; } = string.Empty;

    [MaxLength(255)]
    [Column("original_file_name")]
    public string? OriginalFileName { get; set; }

    [MaxLength(255)]
    [Column("stored_file_name")]
    public string? StoredFileName { get; set; }

    [MaxLength(120)]
    [Column("content_type")]
    public string? ContentType { get; set; }

    [Column("file_size")]
    public long? FileSize { get; set; }

    [Required]
    [MaxLength(20)]
    [Column("status")]
    public string Status { get; set; } = InternshipChangeStatuses.Pending;

    [MaxLength(80)]
    [Column("pending_source_key")]
    public string? PendingSourceKey { get; set; }

    [Column("reviewer_comment", TypeName = "longtext")]
    public string? ReviewerComment { get; set; }

    [MaxLength(255)]
    [Column("reviewed_by_user_id")]
    public string? ReviewedByUserId { get; set; }

    [Column("reviewed_at")]
    public DateTime? ReviewedAt { get; set; }

    [Column("effective_at")]
    public DateTime? EffectiveAt { get; set; }

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [ForeignKey(nameof(CampaignId))]
    public virtual Campaign? Campaign { get; set; }

    [ForeignKey(nameof(StudentUserId))]
    public virtual ApplicationUser? StudentUser { get; set; }

    [ForeignKey(nameof(ReviewedByUserId))]
    public virtual ApplicationUser? ReviewedByUser { get; set; }
}
