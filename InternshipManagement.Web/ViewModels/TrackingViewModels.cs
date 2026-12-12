using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using InternshipManagement.Web.Models;
namespace InternshipManagement.Web.ViewModels;
public class PlanForm
{
    public ulong Id { get; set; }
    public ulong AssignmentId { get; set; }
    public long ExpectedVersion { get; set; }
    [Required, MaxLength(250)] public string Title { get; set; } = "";
    [Required] public string Description { get; set; } = "";
    [Required] public string ExpectedResult { get; set; } = "";
    [BindRequired, DataType(DataType.Date)] public DateTime StartsOn { get; set; } = CampaignRulesToday;
    [BindRequired, DataType(DataType.Date)] public DateTime DueOn { get; set; } = CampaignRulesToday.AddDays(6);
    private static DateTime CampaignRulesToday => DateTime.UtcNow.AddHours(7).Date;
}
public class MeetingForm
{
    public ulong Id { get; set; }
    public ulong AssignmentId { get; set; }
    public long ExpectedVersion { get; set; }
    [Required, MaxLength(250)] public string Title { get; set; } = "";
    [BindRequired] public DateTime StartsAt { get; set; } = DateTime.UtcNow.AddHours(8);
    [BindRequired] public DateTime EndsAt { get; set; } = DateTime.UtcNow.AddHours(9);
    [Required, MaxLength(500)] public string Location { get; set; } = "";
    [Required] public string Agenda { get; set; } = "";
    public string? Outcome { get; set; }
    public string? NextActions { get; set; }
    public bool Confirm { get; set; }
}
public record TrackingRow(StudentAssignment Assignment, decimal Progress, int Overdue, int Pending,
    int Missing, DateTime? LastUpdate, int Drafts, bool HasPlan, int NeedsRevision);
public class TrackingDetails
{
    public StudentAssignment Assignment { get; set; } = null!;
    public List<AssignmentMilestone> Plans { get; set; } = [];
    public List<GuidanceMeeting> Meetings { get; set; } = [];
    public List<ProgressReport> Diaries { get; set; } = [];
    public HashSet<ulong> MissingPlans { get; set; } = [];
    public bool CanPlan { get; set; }
    public bool CanMeet { get; set; }
}
