using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize]
public class WeeklyPlansController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public WeeklyPlansController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index(ulong? campaignId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        var roles = await _userManager.GetRolesAsync(user);

        bool isLecturer = roles.Contains(AppRoles.Lecturer);
        bool isManager = roles.Any(r => r is AppRoles.Admin or AppRoles.TrainingManager or AppRoles.FacultyManager);

        var campaigns = await _db.Campaigns.OrderByDescending(c => c.Id).ToListAsync();
        var selectedCampaignId = campaignId ?? campaigns.FirstOrDefault()?.Id ?? 0;

        var query = _db.InternshipMilestones
            .Include(m => m.Campaign)
            .Include(m => m.LecturerUser)
            .Include(m => m.StudentUser)
            .Where(m => selectedCampaignId == 0 || m.CampaignId == selectedCampaignId);

        if (isLecturer && !isManager)
        {
            query = query.Where(m => m.LecturerUserId == user.Id);
        }
        else if (!isLecturer && !isManager)
        {
            // Sinh viên xem mốc chung hoặc mốc giao riêng cho mình
            var myAdvisorIds = await _db.InternshipRegistrations
                .Where(r => r.StudentUserId == user.Id && r.AdvisorUserId != null)
                .Select(r => r.AdvisorUserId!)
                .Distinct()
                .ToListAsync();

            var myTopicLecturerIds = await _db.TopicStudentAssignments
                .Where(a => a.StudentUserId == user.Id && a.TopicId != null)
                .Join(_db.TopicLecturers, a => a.TopicId, tl => tl.TopicId, (a, tl) => tl.LecturerUserId)
                .Distinct()
                .ToListAsync();

            var allowedLecturers = myAdvisorIds.Union(myTopicLecturerIds).ToList();
            query = query.Where(m =>
                m.StudentUserId == user.Id ||
                (m.StudentUserId == null && (!allowedLecturers.Any() || allowedLecturers.Contains(m.LecturerUserId))));
        }

        // Danh sách sinh viên do giảng viên hướng dẫn để giao nhiệm vụ riêng
        var supervisedStudentIds = await _db.InternshipRegistrations
            .Where(r => r.AdvisorUserId == user.Id)
            .Select(r => r.StudentUserId)
            .Union(_db.TopicStudentAssignments
                .Where(a => a.TopicId != null && _db.TopicLecturers.Any(tl => tl.TopicId == a.TopicId && tl.LecturerUserId == user.Id))
                .Select(a => a.StudentUserId))
            .Distinct()
            .ToListAsync();

        ViewBag.SupervisedStudents = await _db.Users
            .Where(u => supervisedStudentIds.Contains(u.Id))
            .OrderBy(u => u.FullName)
            .ToListAsync();

        ViewBag.Campaigns = campaigns;
        ViewBag.SelectedCampaignId = selectedCampaignId;
        ViewBag.CanManage = isLecturer || isManager;

        var items = await query.OrderBy(m => m.WeekNumber).ThenBy(m => m.DueDate).ToListAsync();
        return View(items);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Lecturer},{AppRoles.Admin},{AppRoles.TrainingManager}")]
    public async Task<IActionResult> Create(ulong campaignId, string? studentUserId, int weekNumber, string title, string? description, string? deliverables, DateTime dueDate)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        if (string.IsNullOrWhiteSpace(title))
        {
            TempData["ErrorMessage"] = "Vui lòng nhập tên mốc tiến độ / kế hoạch tuần.";
            return RedirectToAction(nameof(Index), new { campaignId });
        }

        _db.InternshipMilestones.Add(new InternshipMilestone
        {
            CampaignId = campaignId,
            LecturerUserId = user.Id,
            StudentUserId = string.IsNullOrWhiteSpace(studentUserId) ? null : studentUserId,
            WeekNumber = weekNumber < 1 ? 1 : weekNumber,
            Title = title.Trim(),
            Description = description?.Trim(),
            Deliverables = deliverables?.Trim(),
            DueDate = dueDate == default ? DateTime.UtcNow.AddDays(7) : dueDate,
            Status = "IN_PROGRESS",
            CreatedAt = DateTime.UtcNow
        });

        await _db.SaveChangesAsync();
        TempData["SuccessMessage"] = $"Đã tạo kế hoạch Tuần {weekNumber} và giao nhiệm vụ thành công.";
        return RedirectToAction(nameof(Index), new { campaignId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Lecturer},{AppRoles.Admin},{AppRoles.TrainingManager}")]
    public async Task<IActionResult> UpdateStatus(ulong id, string status)
    {
        var item = await _db.InternshipMilestones.FindAsync(id);
        if (item != null)
        {
            item.Status = status;
            await _db.SaveChangesAsync();
            TempData["SuccessMessage"] = "Đã cập nhật trạng thái mốc tiến độ.";
        }
        return RedirectToAction(nameof(Index), new { campaignId = item?.CampaignId });
    }
}