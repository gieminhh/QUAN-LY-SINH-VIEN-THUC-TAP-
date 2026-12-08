using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize]
public class ChangeRequestsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public ChangeRequestsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();
        var roles = await _userManager.GetRolesAsync(user);
        bool isManager = roles.Any(r => r is AppRoles.Admin or AppRoles.TrainingManager or AppRoles.FacultyManager);

        var query = _db.ChangeRequests
            .Include(x => x.Campaign)
            .Include(x => x.StudentUser)
            .Include(x => x.OldTopic)
            .Include(x => x.NewTopic)
            .Include(x => x.OldPlace)
            .Include(x => x.NewPlace)
            .Include(x => x.ReviewedByUser)
            .AsQueryable();

        if (!isManager)
        {
            query = query.Where(x => x.StudentUserId == user.Id);
            ViewBag.Campaigns = await _db.Campaigns.OrderByDescending(c => c.Id).ToListAsync();
            ViewBag.Topics = await _db.Topics.Where(t => t.ApprovalStatus == TopicApprovalStatuses.Approved).ToListAsync();
            ViewBag.Places = await _db.InternshipPlaces.Where(p => p.IsActive).ToListAsync();
        }

        ViewBag.IsManager = isManager;
        var list = await query.OrderByDescending(x => x.CreatedAt).ToListAsync();
        return View(list);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Create(ulong campaignId, string requestType, ulong? newTopicId, ulong? newPlaceId, string? newPositionTitle, string reason)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null) return Challenge();

        if (string.IsNullOrWhiteSpace(reason))
        {
            TempData["ErrorMessage"] = "Vui lòng nhập lý do xin thay đổi.";
            return RedirectToAction(nameof(Index));
        }

        bool hasPending = await _db.ChangeRequests.AnyAsync(x => x.StudentUserId == user.Id && x.CampaignId == campaignId && x.Status == "PENDING");
        if (hasPending)
        {
            TempData["ErrorMessage"] = "Bạn đang có một yêu cầu thay đổi chờ duyệt trong đợt này.";
            return RedirectToAction(nameof(Index));
        }

        var req = new ChangeRequest
        {
            CampaignId = campaignId,
            StudentUserId = user.Id,
            RequestType = requestType,
            Reason = reason.Trim(),
            Status = "PENDING",
            CreatedAt = DateTime.UtcNow
        };

        if (requestType == "TOPIC")
        {
            if (!newTopicId.HasValue)
            {
                TempData["ErrorMessage"] = "Vui lòng chọn đề tài mới muốn chuyển sang.";
                return RedirectToAction(nameof(Index));
            }
            var currentTopic = await _db.TopicStudentAssignments
                .FirstOrDefaultAsync(x => x.StudentUserId == user.Id && x.CampaignId == campaignId);
            req.OldTopicId = currentTopic?.TopicId;
            req.NewTopicId = newTopicId;
        }
        else
        {
            if (!newPlaceId.HasValue)
            {
                TempData["ErrorMessage"] = "Vui lòng chọn đơn vị thực tập mới.";
                return RedirectToAction(nameof(Index));
            }
            var currentReg = await _db.InternshipRegistrations
                .OrderByDescending(x => x.Id)
                .FirstOrDefaultAsync(x => x.StudentUserId == user.Id && x.CampaignId == campaignId && x.ApprovalStatus == InternshipRegistrationStatuses.Approved);
            req.OldPlaceId = currentReg?.InternshipPlaceId;
            req.NewPlaceId = newPlaceId;
            req.NewPositionTitle = newPositionTitle?.Trim();
        }

        _db.ChangeRequests.Add(req);
        await _db.SaveChangesAsync();
        TempData["SuccessMessage"] = "Đã gửi yêu cầu thay đổi và lưu vào nhật ký xử lý.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.TrainingManager},{AppRoles.FacultyManager}")]
    public async Task<IActionResult> Review(ulong id, string decision, string? reviewerNote)
    {
        var reviewer = await _userManager.GetUserAsync(User);
        var req = await _db.ChangeRequests.FindAsync(id);
        if (req == null || req.Status != "PENDING")
        {
            TempData["ErrorMessage"] = "Yêu cầu không tồn tại hoặc đã được xử lý.";
            return RedirectToAction(nameof(Index));
        }

        req.Status = decision == "APPROVED" ? "APPROVED" : "REJECTED";
        req.ReviewerNote = reviewerNote?.Trim();
        req.ReviewedByUserId = reviewer?.Id;
        req.ReviewedAt = DateTime.UtcNow;

        if (req.Status == "APPROVED")
        {
            if (req.RequestType == "TOPIC" && req.NewTopicId.HasValue)
            {
                var assignment = await _db.TopicStudentAssignments
                    .FirstOrDefaultAsync(x => x.StudentUserId == req.StudentUserId && x.CampaignId == req.CampaignId);
                if (assignment != null)
                {
                    assignment.TopicId = req.NewTopicId.Value;
                    assignment.AdjustmentReason = $"Duyệt đổi đề tài (#{req.Id}): {req.Reason}";
                    assignment.AdjustedBy = reviewer?.Id;
                    assignment.AdjustedAt = DateTime.UtcNow;
                }
                else
                {
                    assignment = new TopicStudentAssignment
                    {
                        CampaignId = req.CampaignId,
                        StudentUserId = req.StudentUserId,
                        TopicId = req.NewTopicId.Value,
                        Status = MatchStatus.Matched,
                        AssignedAt = DateTime.UtcNow,
                        AdjustmentReason = $"Duyệt đổi đề tài (#{req.Id})",
                        AdjustedBy = reviewer?.Id,
                        AdjustedAt = DateTime.UtcNow
                    };
                    _db.TopicStudentAssignments.Add(assignment);
                    await _db.SaveChangesAsync();
                }

                _db.TopicAssignmentHistories.Add(new TopicAssignmentHistory
                {
                    AssignmentId = assignment.Id,
                    TopicId = req.NewTopicId.Value,
                    StudentUserId = req.StudentUserId,
                    Action = "CHANGE_REQUEST_APPROVED",
                    Reason = $"Đổi từ đề tài #{req.OldTopicId} sang #{req.NewTopicId}: {req.Reason}",
                    ChangedBy = reviewer?.Id ?? req.StudentUserId,
                    ChangedAt = DateTime.UtcNow
                });
            }
            else if (req.RequestType == "PLACE" && req.NewPlaceId.HasValue)
            {
                var reg = await _db.InternshipRegistrations
                    .OrderByDescending(x => x.Id)
                    .FirstOrDefaultAsync(x => x.StudentUserId == req.StudentUserId && x.CampaignId == req.CampaignId && x.ApprovalStatus == InternshipRegistrationStatuses.Approved);
                if (reg != null)
                {
                    reg.InternshipPlaceId = req.NewPlaceId.Value;
                    if (!string.IsNullOrWhiteSpace(req.NewPositionTitle))
                        reg.PositionTitle = req.NewPositionTitle;
                    reg.UpdatedAt = DateTime.UtcNow;
                }
                else
                {
                    _db.InternshipRegistrations.Add(new InternshipRegistration
                    {
                        CampaignId = req.CampaignId,
                        StudentUserId = req.StudentUserId,
                        InternshipPlaceId = req.NewPlaceId.Value,
                        PositionTitle = req.NewPositionTitle ?? "Thực tập sinh",
                        ApprovalStatus = InternshipRegistrationStatuses.Approved,
                        ReviewedByUserId = reviewer?.Id,
                        ReviewedAt = DateTime.UtcNow,
                        SubmittedAt = req.CreatedAt
                    });
                }
            }
        }

        await _db.SaveChangesAsync();
        TempData["SuccessMessage"] = req.Status == "APPROVED"
            ? "Đã phê duyệt yêu cầu và cập nhật dữ liệu mới + lưu lịch sử."
            : "Đã từ chối yêu cầu thay đổi.";
        return RedirectToAction(nameof(Index));
    }
}