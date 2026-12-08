using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize]
public class ProgressReportsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public ProgressReportsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(ulong? campaignId, string? statusFilter)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        var roles = await _userManager.GetRolesAsync(user);

        bool isStudent = roles.Contains(AppRoles.Student);
        bool isLecturer = roles.Contains(AppRoles.Lecturer);
        bool isManager = roles.Any(r => r is AppRoles.Admin or AppRoles.TrainingManager or AppRoles.FacultyManager);

        var campaigns = await _db.Campaigns.OrderByDescending(c => c.Id).ToListAsync();
        var selectedCampaignId = campaignId ?? campaigns.FirstOrDefault()?.Id ?? 0;

        var query = _db.InternshipProgressReports
            .Include(r => r.Campaign)
            .Include(r => r.Milestone)
            .Include(r => r.StudentUser)
            .Include(r => r.ReviewedByUser)
            .Where(r => selectedCampaignId == 0 || r.CampaignId == selectedCampaignId);

        if (isStudent && !isLecturer && !isManager)
        {
            query = query.Where(r => r.StudentUserId == user.Id);
        }
        else if (isLecturer && !isManager)
        {
            var supervisedIds = await _db.InternshipRegistrations
                .Where(x => x.AdvisorUserId == user.Id)
                .Select(x => x.StudentUserId)
                .Union(_db.TopicStudentAssignments
                    .Where(a => a.TopicId != null && _db.TopicLecturers.Any(tl => tl.TopicId == a.TopicId && tl.LecturerUserId == user.Id))
                    .Select(a => a.StudentUserId))
                .Distinct()
                .ToListAsync();

            if (supervisedIds.Any())
                query = query.Where(r => supervisedIds.Contains(r.StudentUserId));
        }

        if (!string.IsNullOrWhiteSpace(statusFilter) && statusFilter != "ALL")
        {
            query = query.Where(r => r.ReviewStatus == statusFilter);
        }

        ViewBag.Campaigns = campaigns;
        ViewBag.SelectedCampaignId = selectedCampaignId;
        ViewBag.StatusFilter = statusFilter ?? "ALL";
        ViewBag.IsStudent = isStudent;
        ViewBag.CanReview = isLecturer || isManager;
        ViewBag.Milestones = await _db.InternshipMilestones
            .Where(m => selectedCampaignId == 0 || m.CampaignId == selectedCampaignId)
            .OrderBy(m => m.WeekNumber)
            .ToListAsync();

        var reports = await query.OrderByDescending(r => r.WeekNumber).ThenByDescending(r => r.SubmittedAt).ToListAsync();
        return View(reports);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Submit(ulong campaignId, ulong? milestoneId, int weekNumber, string title, string workDone, string? nextPlan, string? issuesEncountered, int completionPercent, string? evidenceUrl)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        if (string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(workDone))
        {
            TempData["ErrorMessage"] = "Vui lòng nhập tiêu đề và nội dung công việc đã thực hiện.";
            return RedirectToAction(nameof(Index), new { campaignId });
        }

        _db.InternshipProgressReports.Add(new InternshipProgressReport
        {
            CampaignId = campaignId,
            MilestoneId = milestoneId,
            StudentUserId = user.Id,
            WeekNumber = weekNumber < 1 ? 1 : weekNumber,
            Title = title.Trim(),
            WorkDone = workDone.Trim(),
            NextPlan = nextPlan?.Trim(),
            IssuesEncountered = issuesEncountered?.Trim(),
            CompletionPercent = Math.Clamp(completionPercent, 0, 100),
            EvidenceUrl = evidenceUrl?.Trim(),
            ReviewStatus = "SUBMITTED",
            SubmittedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã nộp báo cáo tiến độ Tuần {weekNumber} thành công.";
        return RedirectToAction(nameof(Index), new { campaignId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Lecturer},{AppRoles.Admin},{AppRoles.TrainingManager}")]
    public async Task<IActionResult> Review(ulong id, string reviewStatus, decimal? score, string? lecturerFeedback)
    {
        var reviewer = await _userManager.GetUserAsync(User);
        var report = await _db.InternshipProgressReports.FindAsync(id);
        if (report == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy báo cáo.";
            return RedirectToAction(nameof(Index));
        }

        report.ReviewStatus = reviewStatus;
        report.Score = score;
        report.LecturerFeedback = lecturerFeedback?.Trim();
        report.ReviewedByUserId = reviewer?.Id;
        report.ReviewedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();
        TempData["SuccessMessage"] = "Đã lưu đánh giá và phản hồi cho sinh viên.";
        return RedirectToAction(nameof(Index), new { campaignId = report.CampaignId });
    }
}