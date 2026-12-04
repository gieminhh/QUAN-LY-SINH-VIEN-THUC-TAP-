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

[Authorize(Roles = $"{AppRoles.Student},{AppRoles.Lecturer},{AppRoles.Admin},{AppRoles.TrainingManager},{AppRoles.FacultyManager}")]
public class AssignmentChangesController(ApplicationDbContext db, AssignmentChangeService changes) : Controller
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    [HttpGet]
    public async Task<IActionResult> Index(string? status, int page = 1)
    {
        var query = await changes.VisibleTo(Actor);
        if (status is AssignmentChangeStatuses.Pending or AssignmentChangeStatuses.Approved or AssignmentChangeStatuses.Rejected or AssignmentChangeStatuses.Cancelled)
            query = query.Where(r => r.Status == status);
        else status = null;
        var total = await query.CountAsync();
        page = Math.Clamp(page, 1, Math.Max(1, (total + 19) / 20));
        ViewBag.Status = status;
        ViewBag.Page = page;
        ViewBag.TotalPages = Math.Max(1, (total + 19) / 20);
        return View(await query.Include(r => r.Campaign).Include(r => r.Student)
            .OrderByDescending(r => r.SubmittedAt).ThenByDescending(r => r.Id).Skip((page - 1) * 20).Take(20).ToListAsync());
    }

    [HttpGet]
    [Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Create(string kind = AssignmentChangeKinds.Topic, ulong sourceId = 0)
    {
        if (!await db.Users.AnyAsync(u => u.Id == Actor && u.IsActive)) return Forbid();
        var form = new AssignmentChangeForm { Kind = kind, SourceId = sourceId };
        await PopulateOptions(form);
        return View(form);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Student)]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(11 * 1024 * 1024)]
    [RequestFormLimits(MultipartBodyLengthLimit = 11 * 1024 * 1024)]
    public async Task<IActionResult> Create(AssignmentChangeForm form)
    {
        if (ModelState.IsValid)
        {
            var result = await changes.Submit(Actor, form);
            if (result.Success)
            {
                TempData["SuccessMessage"] = "Đã gửi yêu cầu. Phân công hiện tại được giữ nguyên cho đến khi yêu cầu được duyệt.";
                return RedirectToAction(nameof(Details), new { id = result.Id });
            }
            ModelState.AddModelError("", result.Error!);
        }
        await PopulateOptions(form);
        return View(form);
    }

    [HttpGet]
    public async Task<IActionResult> Details(ulong id)
    {
        var request = await (await changes.VisibleTo(Actor)).Include(r => r.Campaign).Include(r => r.Student)
            .Include(r => r.ReviewedBy).Include(r => r.Events).SingleOrDefaultAsync(r => r.Id == id);
        if (request is null) return NotFound();
        return View(new AssignmentChangeDetails
        {
            Request = request,
            CanReview = request.Status == AssignmentChangeStatuses.Pending && await changes.CanReview(Actor, request),
            CanCancel = request.Status == AssignmentChangeStatuses.Pending && request.StudentId == Actor && User.IsInRole(AppRoles.Student),
            DocumentName = await db.Set<AssignmentChangeDocument>().Where(d => d.RequestId == id).Select(d => d.FileName).SingleOrDefaultAsync()
        });
    }

    [HttpGet]
    public async Task<IActionResult> Download(ulong id)
    {
        if (!await (await changes.VisibleTo(Actor)).AnyAsync(r => r.Id == id)) return NotFound();
        var document = await db.Set<AssignmentChangeDocument>().SingleOrDefaultAsync(d => d.RequestId == id);
        if (document is null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        return File(document.Data, document.ContentType, document.FileName);
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Lecturer},{AppRoles.Admin},{AppRoles.TrainingManager},{AppRoles.FacultyManager}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Review(ulong id, int revision, string decision, string? comment)
    {
        if (!ModelState.IsValid || decision is not ("APPROVE" or "REJECT")) return BadRequest();
        var result = await changes.Review(Actor, id, revision, decision == "APPROVE", comment);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Success
            ? decision == "APPROVE" ? "Đã duyệt và áp dụng thay đổi. Lịch sử đã được lưu." : "Đã từ chối yêu cầu; phân công được giữ nguyên."
            : result.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Student)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(ulong id, int revision)
    {
        if (!ModelState.IsValid) return BadRequest();
        var result = await changes.Cancel(Actor, id, revision);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Success ? "Đã hủy yêu cầu." : result.Error;
        return RedirectToAction(nameof(Details), new { id });
    }

    private async Task PopulateOptions(AssignmentChangeForm form)
    {
        if (form.Kind == AssignmentChangeKinds.Topic)
        {
            var sources = await db.TopicStudentAssignments.AsNoTracking().Include(a => a.Topic).Include(a => a.Campaign)
                .Where(a => a.StudentUserId == Actor && a.Status == MatchStatus.Matched && a.TopicId.HasValue).ToListAsync();
            form.Sources = sources.Select(a => new SelectListItem($"{a.Campaign?.Name} — {a.Topic?.Title}", a.Id.ToString())).ToList();
            if (form.SourceId == 0) form.SourceId = sources.FirstOrDefault()?.Id ?? 0;
            var source = sources.SingleOrDefault(a => a.Id == form.SourceId);
            if (source is null) return;
            var topics = await db.Topics.AsNoTracking().Where(t => t.CampaignId == source.CampaignId && t.Id != source.TopicId &&
                t.MajorId == source.Campaign!.MajorId && t.ApprovalStatus == TopicApprovalStatuses.Approved && t.Status != TopicStatuses.Hidden && t.Status != TopicStatuses.Closed)
                .OrderBy(t => t.Title).ToListAsync();
            form.Targets = topics.Select(t => new SelectListItem($"{t.Title} ({(t.TopicType == TopicTypes.Group ? "Theo nhóm" : "Cá nhân")})", t.Id.ToString())).ToList();
            var topicIds = topics.Select(t => t.Id).ToList();
            form.Groups = await db.TopicAssignmentGroups.AsNoTracking().Where(g => topicIds.Contains(g.TopicId) && !g.IsLocked)
                .OrderBy(g => g.GroupName).Select(g => new SelectListItem(g.Topic!.Title + " — " + g.GroupName, g.Id.ToString())).ToListAsync();
        }
        else if (form.Kind == AssignmentChangeKinds.InternshipPlace)
        {
            var sources = await db.InternshipRegistrations.AsNoTracking().Include(r => r.Campaign).Include(r => r.InternshipPlace)
                .Where(r => r.StudentUserId == Actor && r.ApprovalStatus == InternshipRegistrationStatuses.Approved).ToListAsync();
            form.Sources = sources.Select(r => new SelectListItem($"{r.Campaign?.Name} — {r.InternshipPlace?.Name}", r.Id.ToString())).ToList();
            if (form.SourceId == 0) form.SourceId = sources.FirstOrDefault()?.Id ?? 0;
            var source = sources.SingleOrDefault(r => r.Id == form.SourceId);
            if (source is null) return;
            form.Targets = await db.InternshipPlaces.AsNoTracking().Where(p => p.Id != source.InternshipPlaceId && p.IsActive &&
                p.CooperationStatus == BusinessCooperationStatuses.ActivePartner && db.InternshipPositions.Any(pos => pos.InternshipPlaceId == p.Id &&
                pos.CampaignId == source.CampaignId && pos.ApprovalStatus == InternshipPositionApprovalStatuses.Approved))
                .OrderBy(p => p.Name).Select(p => new SelectListItem(p.Name, p.Id.ToString())).ToListAsync();
        }
    }
}
