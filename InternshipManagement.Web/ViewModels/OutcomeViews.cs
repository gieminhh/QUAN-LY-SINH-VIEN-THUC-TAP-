using InternshipManagement.Web.Models;
namespace InternshipManagement.Web.ViewModels;

public record SummaryRow(StudentAssignment Assignment, int Total, int Done, int Reports, decimal? Score,
    string Company, PlacementReview? Review, Defense? Defense, int Missing, int Commits)
{
    public decimal Percent => Total==0 ? 0 : Math.Round(100m*Done/Total,1);
}
public record Overview(List<SummaryRow> Rows, List<Campaign> Campaigns, bool Manager, ulong? CampaignId);
public record RecordView(StudentAssignment Assignment, bool Manager, bool Teacher, bool Owner, bool Mentor,
    List<Rubric> Rubrics, List<Evaluation> Scores, Grade? Grade, Defense? Defense, List<LecturerProfile> Faculty,
    List<Attendance> Days, List<PlacementChange> Changes, List<PlacementMentor> Mentors, PlacementReview? Review);
