using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

[Table("similarity_reports")]
public class SimilarityReport
{
    public ulong Id { get; set; }
    public ulong CampaignId { get; set; }
    [MaxLength(255)] public string OwnerId { get; set; } = "";
    [MaxLength(250)] public string Title { get; set; } = "";
    [MaxLength(255)] public string FileName { get; set; } = "";
    [MaxLength(150)] public string ContentType { get; set; } = "";
    [MaxLength(64)] public string Sha256 { get; set; } = "";
    public long SizeBytes { get; set; }
    public DateTime UploadedAt { get; set; }
    public bool AllowExternalScan { get; set; }
    public int PermissionRevision { get; set; }
    public Campaign? Campaign { get; set; }
    public ApplicationUser? Owner { get; set; }
    public SimilarityReportContent? Content { get; set; }
    public ReportSimilarityScan? Scan { get; set; }
    public ICollection<SimilarityPermissionAudit> PermissionHistory { get; set; } = new List<SimilarityPermissionAudit>();
}

[Table("similarity_report_contents")]
public class SimilarityReportContent
{
    [Key] public ulong ReportId { get; set; }
    public byte[] Data { get; set; } = [];
    public SimilarityReport? Report { get; set; }
}

[Table("similarity_permission_audits")]
public class SimilarityPermissionAudit
{
    public ulong Id { get; set; }
    public ulong ReportId { get; set; }
    [MaxLength(255)] public string ActorId { get; set; } = "";
    public bool Allowed { get; set; }
    public int Revision { get; set; }
    public DateTime CreatedAt { get; set; }
    public SimilarityReport? Report { get; set; }
}

[Table("report_similarity_scans")]
public class ReportSimilarityScan
{
    [Key, MaxLength(32)] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public ulong ReportId { get; set; }
    [MaxLength(255)] public string RequestedById { get; set; } = "";
    public int OwnerPermissionRevision { get; set; }
    public bool IsSandbox { get; set; }
    [MaxLength(20)] public string Status { get; set; } = SimilarityScanStatuses.Submitting;
    public decimal? SimilarityPercent { get; set; }
    public string SourcesJson { get; set; } = "[]";
    [MaxLength(500)] public string? ErrorMessage { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public SimilarityReport? Report { get; set; }
}

public static class SimilarityScanStatuses
{
    public const string Submitting = "SUBMITTING", Queued = "QUEUED", Awaiting = "AWAITING", Failed = "FAILED", Completed = "COMPLETED", ProviderError = "PROVIDER_ERROR";
    public static string Label(string status) => status switch
    {
        Submitting => "Đang gửi", Queued => "Đang chờ kết quả", Awaiting => "Chờ đối soát việc gửi",
        Failed => "Chưa gửi được", Completed => "Đã có kết quả", ProviderError => "Dịch vụ không hoàn tất", _ => status
    };
}

public sealed record InternetSimilaritySource(string Title, string? Url, string Introduction, int MatchedWords);
