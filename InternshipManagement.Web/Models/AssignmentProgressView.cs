using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

public class AssignmentProgressView
{
    [Column("assignment_id")]
    public ulong AssignmentId { get; set; }

    [Column("campaign_id")]
    public ulong CampaignId { get; set; }

    [Column("student_profile_id")]
    public ulong StudentProfileId { get; set; }

    [Column("lecturer_profile_id")]
    public ulong LecturerProfileId { get; set; }

    [Column("total_tasks")]
    public long TotalTasks { get; set; }

    [Column("completed_tasks")]
    public decimal? CompletedTasks { get; set; }

    [Column("progress_percent")]
    public decimal? ProgressPercent { get; set; }

    // Helper calculated properties
    [NotMapped]
    public int CompletedTasksCount => (int)(CompletedTasks ?? 0);

    [NotMapped]
    public double ProgressPercentage => (double)(ProgressPercent ?? 0m);
}
