using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;

namespace InternshipManagement.Web.Controllers;

[Authorize]
public class SubmissionsController(
    IProgressReportService reportService,
    IWorkTaskService taskService,
    ApplicationDbContext db) : Controller
{
    private string ActorUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Index(ulong? assignmentId)
    {
        var model = await reportService.GetReportListViewModelAsync(ActorUserId, assignmentId);
        if (model == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy hồ sơ hoặc phân công đồ án / thực tập của bạn.";
            return RedirectToAction("Index", "Home");
        }

        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Create(ulong assignmentId)
    {
        var assignment = await GetOwnedAssignmentAsync(assignmentId);
        if (assignment == null) return NotFound();

        var defaultType = assignment.Campaign?.Kind == CampaignKinds.Internship
            ? ProgressReportTypes.InternshipDiary
            : ProgressReportTypes.ProjectProgress;

        var model = new ProgressReportCreateViewModel
        {
            AssignmentId = assignmentId,
            ReportType = defaultType,
            CampaignKind = assignment.Campaign?.Kind ?? CampaignKinds.Project,
            PeriodStart = Sprint3Values.VietnamNow.Date.AddDays(-7),
            PeriodEnd = Sprint3Values.VietnamNow.Date,
            MilestoneOptions = await GetMilestoneOptionsAsync(assignmentId)
        };

        ViewBag.Assignment = assignment;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(ProgressReportCreateViewModel model)
    {
        var assignment = await GetOwnedAssignmentAsync(model.AssignmentId);
        if (assignment == null) return NotFound();

        if (ModelState.IsValid)
        {
            var result = await reportService.CreateReportAsync(ActorUserId, model);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Index), new { assignmentId = model.AssignmentId });
            }
            ModelState.AddModelError(string.Empty, result.Message);
        }

        ViewBag.Assignment = assignment;
        model.CampaignKind = assignment.Campaign?.Kind ?? CampaignKinds.Project;
        model.MilestoneOptions = await GetMilestoneOptionsAsync(assignment.Id);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Edit(ulong id)
    {
        var model = await reportService.GetReportEditViewModelAsync(ActorUserId, id);
        if (model == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy báo cáo hoặc bạn không có quyền sửa (báo cáo đã được duyệt hoặc không phải của bạn).";
            return RedirectToAction(nameof(Index));
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(ProgressReportEditViewModel model)
    {
        var current = await reportService.GetReportEditViewModelAsync(ActorUserId, model.ReportId);
        if (current == null) return RedirectToAction(nameof(Details), new { id = model.ReportId });

        if (ModelState.IsValid)
        {
            var result = await reportService.UpdateReportAsync(ActorUserId, model);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Details), new { id = model.ReportId });
            }
            ModelState.AddModelError(string.Empty, result.Message);
        }

        model.ExistingAttachments = current.ExistingAttachments;
        model.MilestoneOptions = current.MilestoneOptions;
        model.Status = current.Status;
        model.ReportType = current.ReportType;
        model.AssignmentId = current.AssignmentId;
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(ulong id)
    {
        var model = await reportService.GetReportDetailsAsync(ActorUserId, id);
        if (model == null) return NotFound();

        ViewBag.Messages = await (from message in db.Discussions
            join author in db.Users on message.Author equals author.Id
            where message.ReportId == id orderby message.CreatedAt
            select new Discussion { Author=author.FullName, Version=message.Version, Message=message.Message, CreatedAt=message.CreatedAt }).ToListAsync();
        return View(model);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Discuss(ulong id, long version, string message)
    {
        var model=await reportService.GetReportDetailsAsync(ActorUserId,id);
        if(model==null || model.Report.Status==ProgressReportStatuses.Draft) return NotFound();
        if(model.Report.Assignment?.Campaign?.Status!=CampaignStatuses.Open || string.IsNullOrWhiteSpace(message) || message.Length>3000 ||
            (version!=model.Report.UpdatedAt.Ticks && !model.Versions.Any(v=>v.UpdatedAt.Ticks==version))) return BadRequest();
        db.Discussions.Add(new Discussion{Author=ActorUserId,ReportId=id,Version=version,Message=message.Trim(),CreatedAt=DateTime.UtcNow});
        await db.SaveChangesAsync();
        return RedirectToAction(nameof(Details),new{id});
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = AppRoles.Lecturer)]
    public async Task<IActionResult> Review(ReportReviewSubmitViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Dữ liệu xét duyệt không hợp lệ.";
            return RedirectToAction(nameof(Details), new { id = model.ReportId });
        }

        var result = await reportService.ReviewReportAsync(ActorUserId, model);
        if (result.Success)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Message;
        }

        return RedirectToAction(nameof(Details), new { id = model.ReportId });
    }

    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = AppRoles.Company)]
    public async Task<IActionResult> MentorReview(ReportReviewSubmitViewModel model)
    {
        if (!ModelState.IsValid) return BadRequest("Dữ liệu xác nhận không hợp lệ.");
        var result = await reportService.MentorReviewAsync(ActorUserId, model);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = model.ReportId });
    }

    [HttpGet]
    public async Task<IActionResult> DownloadAttachment(ulong id)
    {
        var result = await reportService.GetAttachmentDownloadAsync(ActorUserId, id);
        if (!result.Success) return NotFound();

        try
        {
            var stream = System.IO.File.OpenRead(result.FilePath!);
            Response.Headers["X-Content-Type-Options"] = "nosniff";
            Response.Headers.CacheControl = "private, no-store";
            return File(stream, result.ContentType!, result.OriginalFileName);
        }
        catch (IOException)
        {
            return NotFound();
        }
        catch (UnauthorizedAccessException)
        {
            return NotFound();
        }
    }

    private async Task<StudentAssignment?> GetOwnedAssignmentAsync(ulong assignmentId)
    {
        if (!User.IsInRole(AppRoles.Student)) return null;
        var assignment = await taskService.GetStudentAssignmentAsync(ActorUserId, assignmentId);
        return assignment?.StudentProfile?.UserId == ActorUserId ? assignment : null;
    }

    private async Task<List<SelectListItem>> GetMilestoneOptionsAsync(ulong assignmentId)
    {
        var milestones = await db.AssignmentMilestones.Where(m => m.AssignmentId == assignmentId)
            .OrderBy(m => m.DueOn).ToListAsync();
        return milestones.Select(m => new SelectListItem { Value = m.Id.ToString(), Text = $"{m.Title} (Hạn: {m.DueOn:dd/MM/yyyy})" })
            .ToList();
    }
}
