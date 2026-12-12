using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

[Table("assignment_milestones")]
public class AssignmentMilestone
{
    [Key]
    [Column("id")]
    public ulong Id { get; set; }

    [Column("assignment_id")]
    public ulong AssignmentId { get; set; }

    [Required]
    [MaxLength(250)]
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Column("description")]
    public string? Description { get; set; }

    [Column("is_weekly_plan")]
    public bool IsWeeklyPlan { get; set; }

    [Column("expected_result")]
    public string? ExpectedResult { get; set; }

    [Column("starts_on", TypeName = "date")]
    public DateTime? StartsOn { get; set; }

    [Column("due_on", TypeName = "date")]
    public DateTime DueOn { get; set; }

    [Required]
    [MaxLength(255)]
    [Column("created_by_user_id")]
    public string CreatedByUserId { get; set; } = string.Empty;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey(nameof(AssignmentId))]
    public virtual StudentAssignment? Assignment { get; set; }

    [ForeignKey(nameof(CreatedByUserId))]
    public virtual ApplicationUser? CreatedByUser { get; set; }

    public virtual ICollection<AssignmentTask> Tasks { get; set; } = new List<AssignmentTask>();
    public virtual ICollection<ProgressReport> Reports { get; set; } = new List<ProgressReport>();
}
