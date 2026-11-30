using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace InternshipManagement.Web.Controllers;

[Authorize]
public class InternshipAllocationsController : Controller
{
    private readonly ApplicationDbContext _context;

    public InternshipAllocationsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public class PlaceQuotaSummary
    {
        public ulong PlaceId { get; set; }
        public string PlaceName { get; set; } = string.Empty;
        public string CooperationStatus { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public int Quota { get; set; }
        public int AllocatedCount { get; set; }
        public int RemainingSlots => Math.Max(0, Quota - AllocatedCount);
        public List<string> ApprovedPositions { get; set; } = new();
    }

    public class StudentAllocationRow
    {
        public string StudentId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? ClassName { get; set; }
        public string? MajorName { get; set; }
        public ulong? RegistrationId { get; set; }
        public ulong? AllocatedPlaceId { get; set; }
        public string? AllocatedPlaceName { get; set; }
        public string? PositionTitle { get; set; }
        public string? ApprovalStatus { get; set; }
    }

    public class AllocationIndexViewModel
    {
        public ulong? SelectedCampaignId { get; set; }
        public string? Search { get; set; }
        public string AllocationFilter { get; set; } = "ALL"; // ALL | UNALLOCATED | ALLOCATED
        public List<PlaceQuotaSummary> PlaceQuotas { get; set; } = new();
        public List<StudentAllocationRow> Students { get; set; } = new();
    }

    [HttpGet]
    public async Task<IActionResult> Index(ulong? campaignId, string? search, string allocationFilter = "ALL")
    {
        var campaigns = await _context.Campaigns
            .OrderByDescending(c => c.Id)
            .Select(c => new { c.Id, Name = c.Code + " - " + c.Name })
            .ToListAsync();

        var activeCampaignId = campaignId ?? campaigns.FirstOrDefault()?.Id;

        ViewBag.Campaigns = new SelectList(campaigns, "Id", "Name", activeCampaignId);

        var vm = new AllocationIndexViewModel
        {
            SelectedCampaignId = activeCampaignId,
            Search = search?.Trim(),
            AllocationFilter = string.IsNullOrWhiteSpace(allocationFilter) ? "ALL" : allocationFilter.ToUpperInvariant()
        };

        if (!activeCampaignId.HasValue)
        {
            return View(vm);
        }

        var cid = activeCampaignId.Value;

        var places = await _context.InternshipPlaces
            .OrderBy(p => p.Name)
            .ToListAsync();

        var approvedPositions = await _context.InternshipPositions
            .Where(pos => pos.CampaignId == cid && pos.ApprovalStatus == InternshipPositionApprovalStatuses.Approved)
            .ToListAsync();

        var registrations = await _context.InternshipRegistrations
            .Include(r => r.InternshipPlace)
            .Where(r => r.CampaignId == cid)
            .OrderByDescending(r => r.UpdatedAt)
            .ToListAsync();

        var activeRegsByPlace = registrations
            .Where(r => r.ApprovalStatus != InternshipRegistrationStatuses.Rejected)
            .GroupBy(r => r.InternshipPlaceId)
            .ToDictionary(g => g.Key, g => g.Count());

        var posByPlace = approvedPositions
            .GroupBy(pos => pos.InternshipPlaceId)
            .ToDictionary(g => g.Key, g => g.ToList());

        vm.PlaceQuotas = places.Select(p =>
        {
            posByPlace.TryGetValue(p.Id, out var pPositions);
            activeRegsByPlace.TryGetValue(p.Id, out var allocated);

            return new PlaceQuotaSummary
            {
                PlaceId = p.Id,
                PlaceName = p.Name,
                CooperationStatus = p.CooperationStatus,
                IsActive = p.IsActive,
                Quota = pPositions?.Sum(x => Math.Max(0, x.Slots)) ?? 0,
                AllocatedCount = allocated,
                ApprovedPositions = pPositions?
                    .Select(x => x.Title)
                    .Distinct()
                    .OrderBy(x => x)
                    .ToList() ?? new List<string>()
            };
        }).ToList();

        ViewBag.TargetPlaces = new SelectList(
            vm.PlaceQuotas
                .Where(q => q.IsActive && q.CooperationStatus != BusinessCooperationStatuses.Terminated)
                .Select(q => new
                {
                    q.PlaceId,
                    Label = $"{q.PlaceName} (Còn {q.RemainingSlots}/{q.Quota} chỗ)"
                }),
            "PlaceId",
            "Label");

        var participants = await _context.CampaignParticipants
            .Where(cp => cp.CampaignId == cid)
            .Join(
                _context.Users.Include(u => u.Major),
                cp => cp.StudentId,
                u => u.Id,
                (cp, u) => new
                {
                    u.Id,
                    u.FullName,
                    u.Email,
                    u.ClassName,
                    MajorName = u.Major != null ? u.Major.Name : null
                })
            .OrderBy(u => u.FullName)
            .ToListAsync();

        var latestActiveRegByStudent = registrations
            .Where(r => r.ApprovalStatus != InternshipRegistrationStatuses.Rejected)
            .GroupBy(r => r.StudentUserId)
            .ToDictionary(g => g.Key, g => g.First());

        var rows = participants.Select(u =>
        {
            latestActiveRegByStudent.TryGetValue(u.Id, out var reg);
            return new StudentAllocationRow
            {
                StudentId = u.Id,
                FullName = u.FullName,
                Email = u.Email,
                ClassName = u.ClassName,
                MajorName = u.MajorName,
                RegistrationId = reg?.Id,
                AllocatedPlaceId = reg?.InternshipPlaceId,
                AllocatedPlaceName = reg?.InternshipPlace?.Name,
                PositionTitle = reg?.PositionTitle,
                ApprovalStatus = reg?.ApprovalStatus
            };
        }).ToList();

        if (!string.IsNullOrWhiteSpace(vm.Search))
        {
            var kw = vm.Search.ToLowerInvariant();
            rows = rows.Where(r =>
                r.FullName.ToLowerInvariant().Contains(kw) ||
                (!string.IsNullOrEmpty(r.Email) && r.Email.ToLowerInvariant().Contains(kw)) ||
                (!string.IsNullOrEmpty(r.ClassName) && r.ClassName.ToLowerInvariant().Contains(kw)) ||
                (!string.IsNullOrEmpty(r.AllocatedPlaceName) && r.AllocatedPlaceName.ToLowerInvariant().Contains(kw)))
                .ToList();
        }

        if (vm.AllocationFilter == "UNALLOCATED")
        {
            rows = rows.Where(r => r.AllocatedPlaceId == null).ToList();
        }
        else if (vm.AllocationFilter == "ALLOCATED")
        {
            rows = rows.Where(r => r.AllocatedPlaceId != null).ToList();
        }

        vm.Students = rows;
        return View(vm);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Allocate(
        ulong campaignId,
        ulong internshipPlaceId,
        string? positionTitle,
        List<string>? studentIds)
    {
        if (studentIds == null || studentIds.Count == 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn ít nhất một sinh viên để phân bổ.";
            return RedirectToAction(nameof(Index), new { campaignId });
        }

        var distinctStudentIds = studentIds
            .Where(id => !string.IsNullOrWhiteSpace(id))
            .Distinct()
            .ToList();

        var place = await _context.InternshipPlaces.FirstOrDefaultAsync(p => p.Id == internshipPlaceId);
        if (place == null || !place.IsActive || place.CooperationStatus == BusinessCooperationStatuses.Terminated)
        {
            TempData["ErrorMessage"] = "Đơn vị thực tập không hợp lệ hoặc đang ngừng hợp tác.";
            return RedirectToAction(nameof(Index), new { campaignId });
        }

        var quota = await _context.InternshipPositions
            .Where(pos => pos.CampaignId == campaignId
                       && pos.InternshipPlaceId == internshipPlaceId
                       && pos.ApprovalStatus == InternshipPositionApprovalStatuses.Approved)
            .SumAsync(pos => pos.Slots);

        var currentAllocated = await _context.InternshipRegistrations
            .CountAsync(r => r.CampaignId == campaignId
                          && r.InternshipPlaceId == internshipPlaceId
                          && r.ApprovalStatus != InternshipRegistrationStatuses.Rejected);

        var remainingSlots = Math.Max(0, quota - currentAllocated);

        var alreadyAllocatedStudentIds = await _context.InternshipRegistrations
            .Where(r => r.CampaignId == campaignId
                     && distinctStudentIds.Contains(r.StudentUserId)
                     && r.ApprovalStatus != InternshipRegistrationStatuses.Rejected)
            .Select(r => r.StudentUserId)
            .ToListAsync();

        var eligibleStudentIds = distinctStudentIds
            .Except(alreadyAllocatedStudentIds)
            .ToList();

        if (eligibleStudentIds.Count == 0)
        {
            TempData["ErrorMessage"] = "Tất cả sinh viên được chọn đã có phân bổ/hồ sơ hiệu lực trong đợt này.";
            return RedirectToAction(nameof(Index), new { campaignId });
        }

        if (eligibleStudentIds.Count > remainingSlots)
        {
            TempData["ErrorMessage"] =
                $"Không đủ hạn mức tại {place.Name}: chỉ còn {remainingSlots} chỗ trống (đang chọn phân bổ {eligibleStudentIds.Count} sinh viên).";
            return RedirectToAction(nameof(Index), new { campaignId });
        }

        var actorId = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? string.Empty;
        var chosenPosition = string.IsNullOrWhiteSpace(positionTitle)
            ? place.DefaultPosition
            : positionTitle.Trim();

        var now = DateTime.UtcNow;
        foreach (var studentId in eligibleStudentIds)
        {
            _context.InternshipRegistrations.Add(new InternshipRegistration
            {
                CampaignId = campaignId,
                StudentUserId = studentId,
                InternshipPlaceId = internshipPlaceId,
                PositionTitle = chosenPosition,
                ApprovalStatus = InternshipRegistrationStatuses.Pending,
                Note = "Phân bổ từ chức năng quản lý hạn mức đơn vị thực tập.",
                ReviewedByUserId = string.IsNullOrEmpty(actorId) ? null : actorId,
                SubmittedAt = now,
                CreatedAt = now,
                UpdatedAt = now
            });
        }

        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] =
            $"Đã phân bổ thành công {eligibleStudentIds.Count} sinh viên vào {place.Name}.";
        return RedirectToAction(nameof(Index), new { campaignId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CancelAllocation(ulong id, ulong? campaignId)
    {
        var reg = await _context.InternshipRegistrations.FirstOrDefaultAsync(r => r.Id == id);
        if (reg == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy bản ghi phân bổ.";
            return RedirectToAction(nameof(Index), new { campaignId });
        }

        if (reg.ApprovalStatus == InternshipRegistrationStatuses.Approved)
        {
            TempData["ErrorMessage"] = "Hồ sơ đã được duyệt chính thức, không thể hủy trực tiếp tại đây.";
            return RedirectToAction(nameof(Index), new { campaignId = campaignId ?? reg.CampaignId });
        }

        _context.InternshipRegistrations.Remove(reg);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã hủy phân bổ và hoàn lại hạn mức cho đơn vị thực tập.";
        return RedirectToAction(nameof(Index), new { campaignId = campaignId ?? reg.CampaignId });
    }
}