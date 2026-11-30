using System.Security.Claims;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services.Matching;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

public record TopicRecommendationRow(ulong TopicId, string Title, string Campaign, TopicFitResult Fit);
public record TopicRecommendationPage(List<TopicRecommendationRow> Rows);

[Authorize(Roles = AppRoles.Student)]
public sealed class TopicRecommendationsController(ApplicationDbContext db, TimeProvider clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var actor = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var student = await db.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == actor && u.IsActive &&
            db.UserRoles.Any(ur => ur.UserId == u.Id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == AppRoles.Student)));
        if (student is null) return Forbid();
        var today = clock.GetUtcNow().UtcDateTime.AddHours(7).Date;
        var topics = await db.Topics.AsNoTracking().Include(t => t.Campaign).Where(t =>
            student.MajorId.HasValue && t.MajorId == student.MajorId && t.Campaign!.MajorId == student.MajorId &&
            t.ApprovalStatus == TopicApprovalStatuses.Approved && t.Status == TopicStatuses.Published &&
            t.Campaign.Status == CampaignStatuses.Open && t.Campaign.StartDate <= today && t.Campaign.EndDate >= today &&
            ((t.TopicType == TopicTypes.Individual && (!t.MaxStudents.HasValue || db.TopicStudentAssignments.Count(a => a.TopicId == t.Id && a.Status == MatchStatus.Matched) < t.MaxStudents)) ||
             (t.TopicType == TopicTypes.Group && (!t.MaxGroups.HasValue || db.TopicAssignmentGroups.Count(g => g.TopicId == t.Id) < t.MaxGroups))))
            .OrderBy(t => t.Id).ToListAsync();
        var rows = topics.Select(t => new TopicRecommendationRow(t.Id, t.Title, t.Campaign!.Name,
            TopicFitScorer.Evaluate(student.Skills, student.Interests, student.Gpa4, t.Technologies, t.Specialty, t.RecommendedGpa4)))
            .OrderByDescending(r => r.Fit.EvidenceCount).ThenByDescending(r => r.Fit.Score).ThenBy(r => r.TopicId).ToList();
        return View(new TopicRecommendationPage(rows));
    }
}
