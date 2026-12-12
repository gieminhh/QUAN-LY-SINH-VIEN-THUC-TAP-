using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
namespace InternshipManagement.Web.Models;

[Table("campaign_windows")]
public class CampaignWindow
{
    [Key] public ulong Id { get; set; }
    public ulong CampaignId { get; set; }
    [Required, MaxLength(30)] public string Stage { get; set; } = "REGISTRATION";
    public DateTime OpensAt { get; set; }
    public DateTime ClosesAt { get; set; }
}
[Table("campaign_exceptions")]
public class CampaignException
{
    [Key] public ulong Id { get; set; }
    public ulong CampaignId { get; set; }
    [Required, MaxLength(255)] public string UserId { get; set; } = "";
    [Required, MaxLength(30)] public string Stage { get; set; } = "REGISTRATION";
    public DateTime ExpiresAt { get; set; }
    [Required, MaxLength(1000)] public string Reason { get; set; } = "";
    [Required, MaxLength(255)] public string ApprovedBy { get; set; } = "";
}
[Table("companies")]
public class CompanyRegistration
{
    [Key] public ulong Id { get; set; }
    [Required, MaxLength(255)] public string OwnerUserId { get; set; } = "";
    public ulong MajorId { get; set; }
    [Required, MaxLength(200)] public string Name { get; set; } = "";
    [Required, MaxLength(60)] public string RegistrationCode { get; set; } = "";
    [Required, EmailAddress, MaxLength(256)] public string Email { get; set; } = "";
    [Required, MaxLength(180)] public string ContactName { get; set; } = "";
    [Required, MaxLength(255)] public string Address { get; set; } = "";
    [Required, MaxLength(20)] public string Status { get; set; } = "PENDING";
    [MaxLength(1000)] public string? ReviewReason { get; set; }
    [MaxLength(255)] public string? ReviewedBy { get; set; }
    public DateTime? ReviewedAt { get; set; }
}
[Table("placement_mentors")]
public class PlacementMentor
{
    [Key] public ulong Id { get; set; }
    public ulong CompanyId { get; set; }
    [Required, MaxLength(255)] public string UserId { get; set; } = "";
    [Required, MaxLength(180)] public string Name { get; set; } = "";
}
[Table("student_assignments")]
public class StudentAssignment
{
    [Key] public ulong Id { get; set; }
    public ulong CampaignId { get; set; }
    public ulong StudentProfileId { get; set; }
    public ulong LecturerProfileId { get; set; }
    public ulong? CompanyMentorId { get; set; }
    [MaxLength(1000)] public string? QuotaOverrideReason { get; set; }
    [Required, MaxLength(255)] public string AssignedBy { get; set; } = "";
    public DateTime AssignedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey(nameof(CampaignId))]
    public virtual Campaign? Campaign { get; set; }

    [ForeignKey(nameof(StudentProfileId))]
    public virtual StudentProfile? StudentProfile { get; set; }

    [ForeignKey(nameof(LecturerProfileId))]
    public virtual LecturerProfile? LecturerProfile { get; set; }

    [ForeignKey(nameof(CompanyMentorId))]
    public virtual PlacementMentor? PlacementMentor { get; set; }

    [ForeignKey(nameof(AssignedBy))]
    public virtual ApplicationUser? AssignedByUser { get; set; }

    public virtual ICollection<AssignmentMilestone> Milestones { get; set; } = new List<AssignmentMilestone>();
    public virtual ICollection<AssignmentTask> Tasks { get; set; } = new List<AssignmentTask>();
    public virtual ICollection<ProgressReport> ProgressReports { get; set; } = new List<ProgressReport>();
}
