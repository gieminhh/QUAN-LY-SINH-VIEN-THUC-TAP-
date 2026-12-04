using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

public static class AssignmentChangeKinds
{
    public const string Topic = "TOPIC";
    public const string InternshipPlace = "INTERNSHIP_PLACE";
    public static string Label(string kind) => kind == Topic ? "Đổi đề tài" : "Đổi đơn vị thực tập";
}

public static class AssignmentChangeStatuses
{
    public const string Pending = "PENDING";
    public const string Approved = "APPROVED";
    public const string Rejected = "REJECTED";
    public const string Cancelled = "CANCELLED";
    public static string Label(string status) => status switch
    {
        Pending => "Chờ duyệt", Approved => "Đã duyệt", Rejected => "Từ chối",
        Cancelled => "Đã hủy", _ => status
    };
}

[Table("assignment_change_requests")]
public class AssignmentChangeRequest
{
    public ulong Id { get; set; }
    public ulong CampaignId { get; set; }
    [MaxLength(255)] public string StudentId { get; set; } = "";
    [MaxLength(30)] public string Kind { get; set; } = "";
    // Scalar source/target IDs deliberately survive deletion of the original assignment.
    public ulong SourceId { get; set; }
    public ulong PreviousValueId { get; set; }
    public ulong TargetValueId { get; set; }
    public ulong? TargetGroupId { get; set; }
    [MaxLength(250)] public string PreviousLabel { get; set; } = "";
    [MaxLength(250)] public string TargetLabel { get; set; } = "";
    [MaxLength(2000)] public string Reason { get; set; } = "";
    public string BeforeSnapshot { get; set; } = "";
    public string? AfterSnapshot { get; set; }
    [MaxLength(20)] public string Status { get; set; } = AssignmentChangeStatuses.Pending;
    public int Revision { get; set; }
    public DateTime SubmittedAt { get; set; }
    [MaxLength(255)] public string? ReviewedById { get; set; }
    [MaxLength(2000)] public string? ReviewComment { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime? EffectiveAt { get; set; }
    public Campaign? Campaign { get; set; }
    public ApplicationUser? Student { get; set; }
    public ApplicationUser? ReviewedBy { get; set; }
    public ICollection<AssignmentChangeEvent> Events { get; set; } = new List<AssignmentChangeEvent>();
    public AssignmentChangeDocument? Document { get; set; }
}

[Table("assignment_change_events")]
public class AssignmentChangeEvent
{
    public ulong Id { get; set; }
    public ulong RequestId { get; set; }
    [MaxLength(30)] public string Action { get; set; } = "";
    [MaxLength(255)] public string ActorId { get; set; } = "";
    [MaxLength(180)] public string ActorName { get; set; } = "";
    [MaxLength(2000)] public string Comment { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public AssignmentChangeRequest? Request { get; set; }
}

// Kept out of list/detail queries; fetched only through the authorized download action.
[Table("assignment_change_documents")]
public class AssignmentChangeDocument
{
    [Key] public ulong RequestId { get; set; }
    [MaxLength(255)] public string FileName { get; set; } = "";
    [MaxLength(120)] public string ContentType { get; set; } = "";
    public byte[] Data { get; set; } = [];
    public AssignmentChangeRequest? Request { get; set; }
}
