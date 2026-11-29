using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

[Table("supervision_policies")]
public sealed class SupervisionPolicy
{
    [Key] public ulong CampaignId { get; set; }
    public bool PreferTopicAuthor { get; set; }
    public bool RequireSpecialtyMatch { get; set; } = true;
    public int Revision { get; set; }
}

[Table("supervision_assignment_audits")]
public sealed class SupervisionAssignmentAudit
{
    public ulong Id { get; set; }
    public ulong AssignmentId { get; set; }
    [Required, MaxLength(255)] public string ActorId { get; set; } = "";
    [MaxLength(255)] public string? PreviousLecturerId { get; set; }
    [Required, MaxLength(255)] public string LecturerId { get; set; } = "";
    [Required, MaxLength(30)] public string Action { get; set; } = "";
    [Required, MaxLength(1000)] public string Reason { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}
