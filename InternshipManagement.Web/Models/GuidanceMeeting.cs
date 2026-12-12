using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace InternshipManagement.Web.Models;

public static class MentorReviewStatuses
{
    public const string Pending = "PENDING";
    public const string Confirmed = "CONFIRMED";
    public const string RevisionRequested = "REVISION_REQUESTED";
    public static string Display(string value) => value switch
    {
        Confirmed => "DN đã xác nhận",
        RevisionRequested => "DN yêu cầu sửa",
        _ => "Chờ DN xác nhận"
    };
}

[Table("guidance_meetings")]
public class GuidanceMeeting
{
    [Key, Column("id")] public ulong Id { get; set; }
    [Column("assignment_id")] public ulong AssignmentId { get; set; }
    [Required, MaxLength(250), Column("title")] public string Title { get; set; } = "";
    [Column("starts_at")] public DateTime StartsAt { get; set; }
    [Column("ends_at")] public DateTime EndsAt { get; set; }
    [Required, MaxLength(500), Column("location")] public string Location { get; set; } = "";
    [Required, Column("agenda")] public string Agenda { get; set; } = "";
    [Column("outcome")] public string? Outcome { get; set; }
    [Column("next_actions")] public string? NextActions { get; set; }
    [Required, MaxLength(255), Column("created_by_user_id")] public string CreatedByUserId { get; set; } = "";
    [MaxLength(255), Column("confirmed_by_user_id")] public string? ConfirmedByUserId { get; set; }
    [Column("confirmed_at")] public DateTime? ConfirmedAt { get; set; }
    [Column("updated_at")] public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public StudentAssignment? Assignment { get; set; }
}
