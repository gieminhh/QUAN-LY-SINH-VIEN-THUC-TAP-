using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels.InternshipChanges;
using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize]
public class InternshipChangesController : Controller
{
    private static readonly string[] AllowedExtensions =
        [".pdf", ".doc", ".docx", ".jpg", ".jpeg", ".png"];

    private const long MaxFileSizeBytes = 10 * 1024 * 1024;
    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUserScopeService _scopeService;
    private readonly IWebHostEnvironment _environment;

    public InternshipChangesController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IUserScopeService scopeService,
        IWebHostEnvironment environment)
    {
        _context = context;
        _userManager = userManager;
        _scopeService = scopeService;
        _environment = environment;
    }

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await GetActiveStudentAsync();
        if (user == null)
            return Forbid();

        var requests = await _context.InternshipChangeRequests
            .AsNoTracking()
            .Include(r => r.Campaign)
            .Include(r => r.ReviewedByUser)
            .Where(r => r.StudentUserId == user.Id)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return View(new InternshipChangeRequestListViewModel { Requests = requests });
    }

    [HttpGet]
    public async Task<IActionResult> Create()
    {
        var user = await GetActiveStudentAsync();
        if (user == null)
            return Forbid();

        var model = new InternshipChangeRequestFormViewModel();
        await PopulateOptionsAsync(model, user.Id);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(InternshipChangeRequestFormViewModel model)
    {
        var user = await GetActiveStudentAsync();
        if (user == null)
            return Forbid();

        await PopulateOptionsAsync(model, user.Id);
        if (!InternshipChangeRequestSource.TryParse(model.Source, out var changeType, out var sourceId)
            || changeType != model.ChangeType)
        {
            ModelState.AddModelError(nameof(model.Source), "Vui lòng chọn đối tượng cần thay đổi.");
        }

        InternshipChangeRequest? request = null;
        if (ModelState.IsValid)
        {
            request = await BuildRequestAsync(user.Id, changeType, sourceId, model.TargetId, model.Reason);
            if (request == null)
                ModelState.AddModelError(string.Empty, "Đối tượng hiện tại hoặc giá trị mới không hợp lệ.");
            else if (await _context.InternshipChangeRequests.AnyAsync(r =>
                r.ChangeType == changeType &&
                r.SourceId == sourceId &&
                r.Status == InternshipChangeStatuses.Pending))
            {
                ModelState.AddModelError(string.Empty, "Đối tượng này đang có yêu cầu thay đổi chờ xét duyệt.");
            }
        }

        UploadedEvidence? evidence = null;
        if (model.EvidenceFile is { Length: > 0 })
        {
            evidence = await SaveEvidenceAsync(model.EvidenceFile);
            if (evidence == null)
                ModelState.AddModelError(nameof(model.EvidenceFile), "Tệp không hợp lệ (PDF, DOC, DOCX, JPG, PNG; tối đa 10MB).");
        }

        if (!ModelState.IsValid || request == null)
        {
            if (evidence?.Path != null && System.IO.File.Exists(evidence.Path))
                System.IO.File.Delete(evidence.Path);
            return View(model);
        }

        request.StudentUserId = user.Id;
        request.ChangeType = changeType;
        request.SourceId = sourceId;
        request.PendingSourceKey = $"{changeType}:{sourceId}";
        request.RequestedValueId = model.TargetId;
        request.Reason = model.Reason.Trim();
        request.OriginalFileName = evidence?.OriginalName;
        request.StoredFileName = evidence?.StoredName;
        request.ContentType = evidence?.ContentType;
        request.FileSize = evidence?.Size;
        request.Status = InternshipChangeStatuses.Pending;
        request.CreatedAt = DateTime.UtcNow;

        _context.InternshipChangeRequests.Add(request);
        try
        {
            await _context.SaveChangesAsync();
        }
        catch (DbUpdateException ex) when (
            ex.InnerException?.Message.Contains("pending_source_key", StringComparison.OrdinalIgnoreCase) == true)
        {
            _context.Entry(request).State = EntityState.Detached;
            if (evidence != null && System.IO.File.Exists(evidence.Path))
                System.IO.File.Delete(evidence.Path);
            ModelState.AddModelError(string.Empty, "Đối tượng này đang có yêu cầu thay đổi chờ xét duyệt.");
            return View(model);
        }

        TempData["SuccessMessage"] = "Đã gửi yêu cầu thay đổi và tài liệu minh chứng (nếu có) để xét duyệt.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Review()
    {
        var user = await GetActiveReviewerAsync();
        if (user == null)
            return Forbid();

        var campaigns = await _scopeService.FilterReviewableCampaignsAsync(
            user.Id,
            _context.Campaigns.AsNoTracking());
        var campaignIds = await campaigns.Select(c => c.Id).ToListAsync();
        var requests = await _context.InternshipChangeRequests
            .AsNoTracking()
            .Include(r => r.Campaign)
            .Include(r => r.StudentUser)
            .Include(r => r.ReviewedByUser)
            .Where(r => campaignIds.Contains(r.CampaignId))
            .OrderBy(r => r.Status == InternshipChangeStatuses.Pending ? 0 : 1)
            .ThenByDescending(r => r.CreatedAt)
            .ToListAsync();

        return View("Index", new InternshipChangeRequestListViewModel
        {
            Requests = requests,
            IsReviewer = true
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Approve(ulong id) => ReviewRequestAsync(id, true, null);

    [HttpPost]
    [ValidateAntiForgeryToken]
    public Task<IActionResult> Reject(ulong id, string? reviewerComment) =>
        ReviewRequestAsync(id, false, reviewerComment);

    [HttpGet]
    public async Task<IActionResult> DownloadEvidence(ulong id)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null || !user.IsActive)
            return Forbid();

        var request = await _context.InternshipChangeRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(r => r.Id == id);
        if (request == null)
            return NotFound();

        if (request.StudentUserId != user.Id
            && (!IsReviewer() || !await _scopeService.CanReviewCampaignAsync(user.Id, request.CampaignId)))
            return Forbid();

        if (string.IsNullOrWhiteSpace(request.StoredFileName)
            || string.IsNullOrWhiteSpace(request.OriginalFileName))
            return NotFound();

        var path = Path.Combine(GetUploadFolder(), Path.GetFileName(request.StoredFileName));
        if (!System.IO.File.Exists(path))
            return NotFound();

        return PhysicalFile(path, "application/octet-stream", Path.GetFileName(request.OriginalFileName));
    }

    private async Task<IActionResult> ReviewRequestAsync(ulong id, bool approve, string? reviewerComment)
    {
        var user = await GetActiveReviewerAsync();
        if (user == null)
            return Forbid();

        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var request = await _context.InternshipChangeRequests
            .FirstOrDefaultAsync(r => r.Id == id);
        if (request == null)
            return NotFound();

        if (!await _scopeService.CanReviewCampaignAsync(user.Id, request.CampaignId))
            return Forbid();

        if (request.Status != InternshipChangeStatuses.Pending)
        {
            TempData["ErrorMessage"] = "Yêu cầu này đã được xử lý.";
            return RedirectToAction(nameof(Review));
        }

        reviewerComment = reviewerComment?.Trim();
        if (reviewerComment?.Length > 2000)
        {
            TempData["ErrorMessage"] = "Ý kiến xét duyệt không được vượt quá 2000 ký tự.";
            return RedirectToAction(nameof(Review));
        }

        if (!approve && string.IsNullOrWhiteSpace(reviewerComment))
        {
            TempData["ErrorMessage"] = "Vui lòng nhập lý do từ chối.";
            return RedirectToAction(nameof(Review));
        }

        var now = DateTime.UtcNow;
        var nextStatus = approve ? InternshipChangeStatuses.Approved : InternshipChangeStatuses.Rejected;
        var claimed = await _context.InternshipChangeRequests
            .Where(r => r.Id == id && r.Status == InternshipChangeStatuses.Pending)
            .ExecuteUpdateAsync(updates => updates
                .SetProperty(r => r.Status, nextStatus)
                .SetProperty(r => r.PendingSourceKey, (string?)null));
        if (claimed == 0)
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Yêu cầu này đã được xử lý.";
            return RedirectToAction(nameof(Review));
        }

        if (approve && !await ApplyChangeAsync(request, user.Id, now))
        {
            await transaction.RollbackAsync();
            TempData["ErrorMessage"] = "Dữ liệu hiện tại đã thay đổi hoặc giá trị mới không còn hợp lệ; yêu cầu chưa được phê duyệt.";
            return RedirectToAction(nameof(Review));
        }

        request.Status = nextStatus;
        request.PendingSourceKey = null;
        request.ReviewerComment = reviewerComment;
        request.ReviewedByUserId = user.Id;
        request.ReviewedAt = now;
        request.EffectiveAt = approve ? now : null;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["SuccessMessage"] = approve
            ? "Đã phê duyệt yêu cầu và áp dụng thay đổi."
            : "Đã từ chối yêu cầu thay đổi.";
        return RedirectToAction(nameof(Review));
    }

    private async Task<bool> ApplyChangeAsync(
        InternshipChangeRequest request,
        string reviewerId,
        DateTime effectiveAt)
    {
        if (request.ChangeType == InternshipChangeTypes.Topic)
        {
            var assignment = await _context.TopicStudentAssignments
                .FirstOrDefaultAsync(a => a.Id == request.SourceId
                    && a.StudentUserId == request.StudentUserId
                    && a.CampaignId == request.CampaignId
                    && a.TopicId == request.OldValueId
                    && a.Status == MatchStatus.Matched);
            var target = await _context.Topics.FirstOrDefaultAsync(t =>
                t.Id == request.RequestedValueId
                && t.CampaignId == request.CampaignId
                && t.ApprovalStatus == TopicApprovalStatuses.Approved);
            if (assignment?.TopicId == null || target == null)
                return false;
            if (target.MaxStudents.HasValue)
            {
                var assignedCount = await _context.TopicStudentAssignments.CountAsync(a =>
                    a.TopicId == target.Id
                    && a.Status == MatchStatus.Matched
                    && a.Id != assignment.Id);
                if (assignedCount >= target.MaxStudents.Value)
                    return false;
            }

            var historyReason = $"Đổi đề tài: {request.OldValueSnapshot} → {request.RequestedValueSnapshot}. {request.Reason}".Trim();
            _context.TopicAssignmentHistories.Add(new TopicAssignmentHistory
            {
                AssignmentId = assignment.Id,
                TopicId = assignment.TopicId.Value,
                StudentUserId = assignment.StudentUserId,
                GroupId = assignment.GroupId,
                Action = "CHANGE_REQUEST_APPROVED",
                Reason = historyReason.Length > 1000 ? historyReason[..1000] : historyReason,
                ChangedBy = reviewerId,
                ChangedAt = effectiveAt
            });
            assignment.TopicId = target.Id;
            assignment.GroupId = null;
            assignment.AdjustmentReason = request.Reason.Length > 1000
                ? request.Reason[..1000]
                : request.Reason;
            assignment.AdjustedBy = reviewerId;
            assignment.AdjustedAt = effectiveAt;
            return true;
        }

        if (request.ChangeType == InternshipChangeTypes.InternshipPlace)
        {
            var registration = await _context.InternshipRegistrations
                .Include(r => r.Reviews)
                .Include(r => r.InternshipPlace)
                .FirstOrDefaultAsync(r => r.Id == request.SourceId
                    && r.StudentUserId == request.StudentUserId
                    && r.CampaignId == request.CampaignId
                    && r.InternshipPlaceId == request.OldValueId
                    && r.ApprovalStatus == InternshipRegistrationStatuses.Approved);
            var target = await _context.InternshipPlaces.FirstOrDefaultAsync(p =>
                p.Id == request.RequestedValueId && p.IsActive);
            if (registration == null || target == null)
                return false;

            var nextAttempt = (registration.Reviews.Any()
                ? registration.Reviews.Max(r => r.AttemptNo)
                : 0) + 1;
            registration.InternshipPlaceId = target.Id;
            registration.ReviewedByUserId = reviewerId;
            registration.ReviewedAt = effectiveAt;
            registration.UpdatedAt = effectiveAt;
            _context.InternshipRegistrationReviews.Add(new InternshipRegistrationReview
            {
                RegistrationId = registration.Id,
                AttemptNo = nextAttempt,
                Action = InternshipReviewActions.ChangeApproved,
                Comment = $"Đã duyệt đổi nơi thực tập: {request.OldValueSnapshot} → {request.RequestedValueSnapshot}.",
                PlaceNameSnapshot = target.Name,
                PositionSnapshot = registration.PositionTitle,
                ActorUserId = reviewerId,
                CreatedAt = effectiveAt
            });
            return true;
        }

        return false;
    }

    private async Task<InternshipChangeRequest?> BuildRequestAsync(
        string studentId,
        string changeType,
        ulong sourceId,
        ulong targetId,
        string reason)
    {
        if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 4000 || targetId == 0)
            return null;

        if (changeType == InternshipChangeTypes.Topic)
        {
            var assignment = await _context.TopicStudentAssignments
                .Include(a => a.Topic)
                .FirstOrDefaultAsync(a => a.Id == sourceId
                    && a.StudentUserId == studentId
                    && a.Status == MatchStatus.Matched
                    && a.TopicId.HasValue);
            var target = assignment == null
                ? null
                : await _context.Topics.FirstOrDefaultAsync(t =>
                    t.Id == targetId
                    && t.CampaignId == assignment.CampaignId
                    && t.ApprovalStatus == TopicApprovalStatuses.Approved);
            if (assignment?.Topic == null || !assignment.TopicId.HasValue || target == null || target.Id == assignment.TopicId)
                return null;

            return new InternshipChangeRequest
            {
                CampaignId = assignment.CampaignId,
                OldValueId = assignment.TopicId.Value,
                OldValueSnapshot = assignment.Topic.Title,
                RequestedValueSnapshot = target.Title
            };
        }

        if (changeType == InternshipChangeTypes.InternshipPlace)
        {
            var registration = await _context.InternshipRegistrations
                .Include(r => r.InternshipPlace)
                .FirstOrDefaultAsync(r => r.Id == sourceId
                    && r.StudentUserId == studentId
                    && r.ApprovalStatus == InternshipRegistrationStatuses.Approved);
            var target = registration == null
                ? null
                : await _context.InternshipPlaces.FirstOrDefaultAsync(p => p.Id == targetId && p.IsActive);
            if (registration?.InternshipPlace == null || target == null || target.Id == registration.InternshipPlaceId)
                return null;

            return new InternshipChangeRequest
            {
                CampaignId = registration.CampaignId,
                OldValueId = registration.InternshipPlaceId,
                OldValueSnapshot = registration.InternshipPlace.Name,
                RequestedValueSnapshot = target.Name
            };
        }

        return null;
    }

    private async Task PopulateOptionsAsync(InternshipChangeRequestFormViewModel model, string studentId)
    {
        var assignments = await _context.TopicStudentAssignments
            .AsNoTracking()
            .Include(a => a.Topic)
            .Include(a => a.Campaign)
            .Where(a => a.StudentUserId == studentId
                && a.Status == MatchStatus.Matched
                && a.TopicId.HasValue
                && a.Campaign != null
                && a.Campaign.Kind == CampaignKinds.Project)
            .ToListAsync();
        var registrations = await _context.InternshipRegistrations
            .AsNoTracking()
            .Include(r => r.InternshipPlace)
            .Include(r => r.Campaign)
            .Where(r => r.StudentUserId == studentId
                && r.ApprovalStatus == InternshipRegistrationStatuses.Approved)
            .ToListAsync();

        model.SourceOptions = assignments
            .Where(a => a.Topic != null)
            .Select(a => new SelectListItem
            {
                Value = $"{InternshipChangeTypes.Topic}:{a.Id}",
                Text = $"Đề tài — {a.Topic!.Title} ({a.Campaign?.Name})"
            })
            .Concat(registrations.Where(r => r.InternshipPlace != null).Select(r => new SelectListItem
            {
                Value = $"{InternshipChangeTypes.InternshipPlace}:{r.Id}",
                Text = $"Nơi thực tập — {r.InternshipPlace!.Name} ({r.Campaign?.Name})"
            }))
            .ToList();

        var campaignIds = assignments.Select(a => a.CampaignId).Distinct().ToList();
        model.TopicOptions = await _context.Topics
            .AsNoTracking()
            .Where(t => campaignIds.Contains(t.CampaignId)
                && t.ApprovalStatus == TopicApprovalStatuses.Approved)
            .OrderBy(t => t.Title)
            .Select(t => new SelectListItem
            {
                Value = t.Id.ToString(),
                Text = t.Title
            })
            .ToListAsync();

        model.PlaceOptions = await _context.InternshipPlaces
            .AsNoTracking()
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .Select(p => new SelectListItem
            {
                Value = p.Id.ToString(),
                Text = p.Name
            })
            .ToListAsync();
    }

    private async Task<ApplicationUser?> GetActiveStudentAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        return user is { IsActive: true } && User.IsInRole(AppRoles.Student) ? user : null;
    }

    private async Task<ApplicationUser?> GetActiveReviewerAsync()
    {
        var user = await _userManager.GetUserAsync(User);
        return user is { IsActive: true } && IsReviewer() ? user : null;
    }

    private bool IsReviewer() =>
        User.IsInRole(AppRoles.Admin)
        || User.IsInRole(AppRoles.TrainingManager)
        || User.IsInRole(AppRoles.FacultyManager);

    private async Task<UploadedEvidence?> SaveEvidenceAsync(IFormFile file)
    {
        var originalName = Path.GetFileName(file.FileName.Replace('\\', '/'));
        var extension = Path.GetExtension(originalName).ToLowerInvariant();
        if (file.Length > MaxFileSizeBytes
            || originalName.Length > 255
            || !AllowedExtensions.Contains(extension))
            return null;

        var storedName = $"{Guid.NewGuid():N}{extension}";
        var path = Path.Combine(GetUploadFolder(), storedName);
        await using var stream = new FileStream(path, FileMode.CreateNew);
        await file.CopyToAsync(stream);
        return new UploadedEvidence(originalName, storedName, file.ContentType, file.Length, path);
    }

    private string GetUploadFolder()
    {
        var folder = Path.Combine(_environment.ContentRootPath, "App_Data", "internship-changes");
        Directory.CreateDirectory(folder);
        return folder;
    }

    private sealed record UploadedEvidence(string OriginalName, string StoredName, string? ContentType, long Size, string Path);
}
