using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

[Table("task_status_history")]
public class TaskStatusHistory
{
    [Key]
    [Column("id")]
    public ulong Id { get; set; }

    [Column("task_id")]
    public ulong TaskId { get; set; }

    [MaxLength(30)]
    [Column("from_status")]
    public string? FromStatus { get; set; }

    [Required]
    [MaxLength(30)]
    [Column("to_status")]
    public string ToStatus { get; set; } = string.Empty;

    [Required]
    [MaxLength(255)]
    [Column("changed_by_user_id")]
    public string ChangedByUserId { get; set; } = string.Empty;

    [MaxLength(1000)]
    [Column("note")]
    public string? Note { get; set; }

    [Column("changed_at")]
    public DateTime ChangedAt { get; set; } = DateTime.UtcNow;

    // Navigation properties
    [ForeignKey(nameof(TaskId))]
    public virtual AssignmentTask? Task { get; set; }

    [ForeignKey(nameof(ChangedByUserId))]
    public virtual ApplicationUser? ChangedByUser { get; set; }
}
