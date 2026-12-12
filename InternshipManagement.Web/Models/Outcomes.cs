using System.ComponentModel.DataAnnotations.Schema;
namespace InternshipManagement.Web.Models;

[Table("prj_rubric")]
public sealed class Rubric
{
    public ulong Id { get; set; }
    public ulong CampaignId { get; set; }
    public string Name { get; set; } = "";
    public string Audience { get; set; } = "";
    public string Criteria { get; set; } = "";
}

[Table("prj_evaluation")]
public sealed class Evaluation
{
    public ulong Id { get; set; }
    public ulong AssignmentId { get; set; }
    public ulong RubricId { get; set; }
    public string Author { get; set; } = "";
    public string Audience { get; set; } = "";
    public string Marks { get; set; } = "";
    public decimal Score { get; set; }
    public string Feedback { get; set; } = "";
    public DateTime UpdatedAt { get; set; }
}

[Table("prj_grade")]
public sealed class Grade
{
    public ulong Id { get; set; }
    public ulong AssignmentId { get; set; }
    public int LecturerWeight { get; set; }
    public decimal Score { get; set; }
    public string Status { get; set; } = "";
    public string? Appeal { get; set; }
    public string? Resolution { get; set; }
    public DateTime UpdatedAt { get; set; }
}

[Table("prj_placementreview")]
public sealed class PlacementReview
{
    public ulong Id { get; set; }
    public ulong AssignmentId { get; set; }
    public ulong CompanyId { get; set; }
    public int Rating { get; set; }
    public string Employment { get; set; } = "";
    public string Comment { get; set; } = "";
}

[Table("prj_attendance")]
public sealed class Attendance
{
    public ulong Id { get; set; }
    public ulong AssignmentId { get; set; }
    public DateTime Day { get; set; }
    public bool Present { get; set; }
    public string Note { get; set; } = "";
}

[Table("prj_placementchange")]
public sealed class PlacementChange
{
    public ulong Id { get; set; }
    public ulong AssignmentId { get; set; }
    public string Reason { get; set; } = "";
    public ulong? PreviousMentor { get; set; }
    public ulong? NewMentor { get; set; }
    public DateTime CreatedAt { get; set; }
}

[Table("prj_defense")]
public sealed class Defense
{
    public ulong Id { get; set; }
    public ulong AssignmentId { get; set; }
    public ulong Reviewer { get; set; }
    public ulong Chair { get; set; }
    public ulong Secretary { get; set; }
    public DateTime StartsAt { get; set; }
    public string Room { get; set; } = "";
    public string? Minutes { get; set; }
}

[Table("prj_discussion")]
public sealed class Discussion
{
    public ulong Id { get; set; }
    public ulong ReportId { get; set; }
    public long Version { get; set; }
    public string Author { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

[Table("prj_notice")]
public sealed class Notice
{
    public ulong Id { get; set; }
    public string Recipient { get; set; } = "";
    public string Dedup { get; set; } = "";
    public string Message { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public bool Seen { get; set; }
    public DateTime? SentAt { get; set; }
}

[Table("prj_auditevent")]
public sealed class AuditEvent
{
    public ulong Id { get; set; }
    public string Actor { get; set; } = "";
    public string Entity { get; set; } = "";
    public string RecordKey { get; set; } = "";
    public string Action { get; set; } = "";
    public string Fields { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

[Table("prj_matchingrun")]
public sealed class MatchingRun
{
    public ulong Id { get; set; }
    public ulong CampaignId { get; set; }
    public string Actor { get; set; } = "";
    public string Algorithm { get; set; } = "";
    public string Input { get; set; } = "";
    public string Output { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public bool Published { get; set; }
}

[Table("prj_gitlink")]
public sealed class GitLink
{
    public ulong Id { get; set; }
    public string UserId { get; set; } = "";
    public long GithubId { get; set; }
    public string Login { get; set; } = "";
}

[Table("prj_pushcommit")]
public sealed class PushCommit
{
    public ulong Id { get; set; }
    public string Repository { get; set; } = "";
    public string Sha { get; set; } = "";
    public long? GithubId { get; set; }
    public string Login { get; set; } = "";
    public string Delivery { get; set; } = "";
    public DateTime PushedAt { get; set; }
}
