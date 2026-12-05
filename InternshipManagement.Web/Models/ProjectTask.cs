using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

public static class ProjectTaskStatuses
{
    public const string Todo = "TODO";
    public const string InProgress = "IN_PROGRESS";
    public const string Done = "DONE";

    public static readonly string[] All = [Todo, InProgress, Done];

    public static bool IsValid(string? status) =>
        status is Todo or InProgress or Done;
}

[Table("project_tasks")]
public sealed class ProjectTask
{
    [Key]
    [Column("id")]
    public ulong Id { get; set; }

    [Column("milestone_id")]
    public ulong MilestoneId { get; set; }

    [Required, MaxLength(180)]
    [Column("title")]
    public string Title { get; set; } = string.Empty;

    [Required, MaxLength(2000)]
    [Column("expected_result")]
    public string ExpectedResult { get; set; } = string.Empty;

    [Column("due_date", TypeName = "date")]
    public DateTime DueDate { get; set; }

    [Required, MaxLength(20)]
    [Column("status")]
    public string Status { get; set; } = ProjectTaskStatuses.Todo;

    [Required, MaxLength(255)]
    [Column("assigned_to_user_id")]
    public string AssignedToUserId { get; set; } = string.Empty;

    [Column("created_at")]
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    [Column("updated_at")]
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;

    public ProjectMilestone? Milestone { get; set; }
    public ApplicationUser? AssignedToUser { get; set; }
}
