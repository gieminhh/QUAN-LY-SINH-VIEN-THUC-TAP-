using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace InternshipManagement.Web.Models;

[Table("plagiarism_scans")]
public class PlagiarismScan
{
    [Key, Column("id"), MaxLength(32)] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [Column("attachment_id")] public ulong AttachmentId { get; set; }
    [Column("requested_by_user_id"), MaxLength(255)] public string RequestedByUserId { get; set; } = "";
    [Column("status"), MaxLength(20)] public string Status { get; set; } = "SUBMITTING";
    [Column("is_sandbox")] public bool IsSandbox { get; set; }
    [Column("similarity_percent")] public decimal? SimilarityPercent { get; set; }
    [Column("sources_json")] public string SourcesJson { get; set; } = "[]";
    [Column("error_message"), MaxLength(500)] public string? ErrorMessage { get; set; }
    [Column("created_at")] public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [Column("updated_at")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public ReportAttachment? Attachment { get; set; }
}
public sealed record SimilaritySource(string Title, string? Url, string Introduction, int MatchedWords);
