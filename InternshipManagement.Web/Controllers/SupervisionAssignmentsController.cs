using System.Security.Claims;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize]
public class SupervisionAssignmentsController : Controller
{
    private readonly ApplicationDbContext _context;
    private readonly SupervisionAssignmentService _service;

    public SupervisionAssignmentsController(
        ApplicationDbContext context,
        SupervisionAssignmentService service)
    {
        _context = context;
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> Index(
        ulong? campaignId,
        ulong? placeId,
        string statusFilter = "ALL",
        string? keyword = null)
    {
        var campaigns = await _context.Campaigns
            .Where(c => c.Kind == CampaignKinds.Internship)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        var selectedCampaignId = campaignId ?? campaigns.FirstOrDefault()?.Id ?? 0;

        var baseQuery = _context.InternshipRegistrations
            .Include(r => r.StudentUser)
            .Include(r => r.InternshipPlace)
            .Include(r => r.AdvisorUser)
            .Include(r => r.CompanyMentor)
            .Where(r => r.CampaignId == selectedCampaignId
                     && r.ApprovalStatus == InternshipRegistrationStatuses.Approved);

        var allApproved = await baseQuery.ToListAsync();

        var filtered = allApproved.AsEnumerable();

        if (placeId.HasValue && placeId.Value > 0)
            filtered = filtered.Where(r => r.InternshipPlaceId == placeId.Value);

        filtered = statusFilter switch
        {
            "UNASSIGNED" => filtered.Where(r => string.IsNullOrEmpty(r.AdvisorUserId) && r.CompanyMentorId == null),
            "MISSING_ADVISOR" => filtered.Where(r => string.IsNullOrEmpty(r.AdvisorUserId)),
            "MISSING_MENTOR" => filtered.Where(r => r.CompanyMentorId == null),
            "COMPLETED" => filtered.Where(r => !string.IsNullOrEmpty(r.AdvisorUserId) && r.CompanyMentorId != null),
            _ => filtered
        };

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var kw = keyword.Trim().ToLower();
            filtered = filtered.Where(r =>
                (r.StudentUser?.FullName?.ToLower().Contains(kw) ?? false) ||
                (r.StudentUser?.UserName?.ToLower().Contains(kw) ?? false) ||
                (r.InternshipPlace?.Name?.ToLower().Contains(kw) ?? false));
        }

        // Lấy danh sách giảng viên (từ UserRoleScopes thuộc đợt hoặc role giảng viên)
        var advisorCounts = allApproved
            .Where(r => !string.IsNullOrEmpty(r.AdvisorUserId))
            .GroupBy(r => r.AdvisorUserId!)
            .ToDictionary(g => g.Key, g => g.Count());

        var advisorUsers = await _context.UserRoleScopes
            .Include(s => s.User)
            .Where(s => s.CampaignId == selectedCampaignId && s.User != null)
            .Select(s => s.User!)
            .Distinct()
            .ToListAsync();

        // Fallback nếu chưa gán UserRoleScope riêng cho đợt thì lấy danh sách Users
        if (advisorUsers.Count == 0)
            advisorUsers = await _context.Users.OrderBy(u => u.FullName).ToListAsync();

        var placesInCampaign = allApproved
            .Where(r => r.InternshipPlace != null)
            .Select(r => r.InternshipPlace!)
            .DistinctBy(p => p.Id)
            .OrderBy(p => p.Name)
            .ToList();

        var vm = new SupervisionIndexViewModel
        {
            SelectedCampaignId = selectedCampaignId,
            SelectedPlaceId = placeId,
            StatusFilter = statusFilter,
            Keyword = keyword,
            TotalApprovedStudents = allApproved.Count,
            AssignedAdvisorCount = allApproved.Count(r => !string.IsNullOrEmpty(r.AdvisorUserId)),
            AssignedMentorCount = allApproved.Count(r => r.CompanyMentorId != null),
            FullyAssignedCount = allApproved.Count(r => !string.IsNullOrEmpty(r.AdvisorUserId) && r.CompanyMentorId != null),
            Campaigns = campaigns.Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = $"{c.Code} - {c.Name}",
                Selected = c.Id == selectedCampaignId
            }).ToList(),
            InternshipPlaces = placesInCampaign.Select(p => new SelectListItem
            {
                Value = p.Id.ToString(),
                Text = p.Name,
                Selected = placeId == p.Id
            }).ToList(),
            AvailableAdvisors = advisorUsers.Select(u =>
            {
                var count = advisorCounts.GetValueOrDefault(u.Id, 0);
                var display = string.IsNullOrWhiteSpace(u.FullName) ? u.UserName : u.FullName;
                return new SelectListItem
                {
                    Value = u.Id,
                    Text = $"{display} ({count}/15 SV)"
                };
            }).ToList(),
            Students = filtered.Select(r => new SupervisionStudentRowVm
            {
                RegistrationId = r.Id,
                StudentUserId = r.StudentUserId,
                StudentName = r.StudentUser?.FullName ?? r.StudentUser?.UserName ?? r.StudentUserId,
                StudentEmail = r.StudentUser?.Email,
                InternshipPlaceId = r.InternshipPlaceId,
                InternshipPlaceName = r.InternshipPlace?.Name ?? "N/A",
                PositionTitle = r.PositionTitle,
                AdvisorUserId = r.AdvisorUserId,
                AdvisorName = r.AdvisorUser?.FullName ?? r.AdvisorUser?.UserName,
                CompanyMentorId = r.CompanyMentorId,
                CompanyMentorName = r.CompanyMentor?.FullName,
                CompanyMentorPhone = r.CompanyMentor?.Phone,
                SupervisionAssignedAt = r.SupervisionAssignedAt,
                SupervisionNote = r.SupervisionNote
            }).ToList()
        };

        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(
        ulong campaignId,
        List<ulong> registrationIds,
        string? advisorUserId,
        ulong? companyMentorId,
        string? note)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var (success, message) = await _service.AssignAsync(
            campaignId, registrationIds, advisorUserId, companyMentorId, note, currentUserId);

        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Index), new { campaignId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClearAssignment(
        ulong campaignId,
        ulong registrationId,
        bool clearAdvisor,
        bool clearMentor)
    {
        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var (success, message) = await _service.ClearAssignmentAsync(
            registrationId, clearAdvisor, clearMentor, currentUserId);

        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Index), new { campaignId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateMentor(
        ulong campaignId,
        ulong internshipPlaceId,
        string fullName,
        string? jobTitle,
        string? department,
        string? phone,
        string? email,
        int maxStudents = 5)
    {
        var (success, message, _) = await _service.CreateMentorAsync(
            internshipPlaceId, fullName, jobTitle, department, phone, email, maxStudents);

        TempData[success ? "SuccessMessage" : "ErrorMessage"] = message;
        return RedirectToAction(nameof(Index), new { campaignId, placeId = internshipPlaceId });
    }

    [HttpGet]
    public async Task<IActionResult> GetMentorsByPlace(ulong campaignId, ulong placeId)
    {
        var mentors = await _context.CompanyMentors
            .Where(m => m.InternshipPlaceId == placeId && m.IsActive)
            .OrderBy(m => m.FullName)
            .ToListAsync();

        var assignedCounts = await _context.InternshipRegistrations
            .Where(r => r.CampaignId == campaignId
                     && r.ApprovalStatus == InternshipRegistrationStatuses.Approved
                     && r.CompanyMentorId != null)
            .GroupBy(r => r.CompanyMentorId!.Value)
            .Select(g => new { MentorId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.MentorId, x => x.Count);

        var result = mentors.Select(m => new
        {
            id = m.Id,
            fullName = m.FullName,
            jobTitle = m.JobTitle,
            phone = m.Phone,
            currentCount = assignedCounts.GetValueOrDefault(m.Id, 0),
            maxStudents = m.MaxStudents
        });

        return Json(result);
    }
}