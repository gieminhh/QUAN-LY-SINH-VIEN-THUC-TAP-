using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

public static class ReportAttachmentContentTypes
{
    public const string Pdf = "application/pdf";
    public const string WordDocx = "application/vnd.openxmlformats-officedocument.wordprocessingml.document";

    public static readonly string[] Allowed = [Pdf, WordDocx];

    public static bool IsAllowed(string contentType) => Allowed.Contains(contentType);
}

[Table("report_attachments")]
public class ReportAttachment
{
    [Key]
    [Column("id")]
    public ulong Id { get; set; }

    [Column("report_id")]
    public ulong ReportId { get; set; }

    [Required]
    [MaxLength(255)]
    [Column("original_file_name")]
    public string OriginalFileName { get; set; } = string.Empty;

    [Required]
    [MaxLength(500)]
    [Column("storage_key")]
    public string StorageKey { get; set; } = string.Empty;

    [Required]
    [MaxLength(150)]
    [Column("content_type")]
    public string ContentType { get; set; } = ReportAttachmentContentTypes.Pdf;

    [Column("size_bytes")]
    public ulong SizeBytes { get; set; }

    [Required]
    [MaxLength(255)]
    [Column("uploaded_by_user_id")]
    public string UploadedByUserId { get; set; } = string.Empty;

    [Column("uploaded_at")]
    public DateTime UploadedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey(nameof(ReportId))]
    public virtual ProgressReport? Report { get; set; }

    [ForeignKey(nameof(UploadedByUserId))]
    public virtual ApplicationUser? UploadedByUser { get; set; }
}
