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
public class WorkTasksController(
    IWorkTaskService taskService,
    ApplicationDbContext db, IUserScopeService userScope) : Controller
{
    private string ActorUserId => User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpGet]
    public async Task<IActionResult> Index(ulong? assignmentId)
    {
        var model = await taskService.GetTaskListViewModelAsync(ActorUserId, assignmentId);
        if (model == null)
        {
            TempData["ErrorMessage"] = "Không tìm thấy hồ sơ hoặc phân công đồ án / thực tập của bạn.";
            return RedirectToAction("Index", "Home");
        }

        return View(model);
    }

    [HttpGet]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.TrainingManager},{AppRoles.FacultyManager},{AppRoles.Lecturer}")]
    public async Task<IActionResult> CreateMilestone(ulong assignmentId)
    {
        var assignment = await taskService.GetStudentAssignmentAsync(ActorUserId, assignmentId);

        if (!await CanCreateMilestoneAsync(assignment)) return NotFound();

        var model = new WorkMilestoneCreateViewModel
        {
            AssignmentId = assignmentId,
            StartsOn = Sprint3Values.VietnamNow.Date,
            DueOn = Sprint3Values.VietnamNow.Date.AddDays(14)
        };

        ViewBag.Assignment = assignment;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.TrainingManager},{AppRoles.FacultyManager},{AppRoles.Lecturer}")]
    public async Task<IActionResult> CreateMilestone(WorkMilestoneCreateViewModel model)
    {
        var assignment = await taskService.GetStudentAssignmentAsync(ActorUserId, model.AssignmentId);
        if (!await CanCreateMilestoneAsync(assignment)) return NotFound();
        ViewBag.Assignment = assignment;

        if (!ModelState.IsValid) return View(model);
        var result = await taskService.CreateMilestoneAsync(ActorUserId, model);
        if (!result.Success)
        {
            ModelState.AddModelError(string.Empty, result.Message);
            return View(model);
        }

        TempData["SuccessMessage"] = result.Message;
        return RedirectToAction(nameof(Index), new { assignmentId = model.AssignmentId });
    }

    [HttpGet]
    public async Task<IActionResult> CreateTask(ulong assignmentId, ulong? milestoneId)
    {
        var assignment = await taskService.GetStudentAssignmentAsync(ActorUserId, assignmentId);

        if (assignment == null) return NotFound();

        var model = new WorkTaskCreateViewModel
        {
            AssignmentId = assignmentId,
            MilestoneId = milestoneId,
            DueAt = Sprint3Values.VietnamNow.AddDays(7),
            MilestoneOptions = await GetMilestoneOptionsAsync(assignmentId)
        };

        ViewBag.Assignment = assignment;
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateTask(WorkTaskCreateViewModel model)
    {
        var assignment = await taskService.GetStudentAssignmentAsync(ActorUserId, model.AssignmentId);
        if (assignment == null) return NotFound();
        ViewBag.Assignment = assignment;

        if (ModelState.IsValid)
        {
            var result = await taskService.CreateTaskAsync(ActorUserId, model);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Index), new { assignmentId = model.AssignmentId });
            }
            ModelState.AddModelError(string.Empty, result.Message);
        }

        model.MilestoneOptions = await GetMilestoneOptionsAsync(model.AssignmentId);
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(ulong id)
    {
        var model = await taskService.GetTaskDetailsAsync(ActorUserId, id);
        if (model == null) return NotFound();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(WorkTaskChangeStatusViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Dữ liệu cập nhật trạng thái không hợp lệ.";
            return RedirectToAction(nameof(Details), new { id = model.TaskId });
        }

        var result = await taskService.UpdateTaskStatusAsync(ActorUserId, model.TaskId,
            model.NewStatus, model.Note, model.ExpectedVersion);
        if (result.Success)
        {
            TempData["SuccessMessage"] = result.Message;
        }
        else
        {
            TempData["ErrorMessage"] = result.Message;
        }

        return RedirectToAction(nameof(Details), new { id = model.TaskId });
    }

    [HttpGet]
    public async Task<IActionResult> GetProgress(ulong assignmentId)
    {
        var progress = await taskService.GetAssignmentProgressAsync(ActorUserId, assignmentId);
        if (progress == null)
        {
            return NotFound();
        }

        return Json(new
        {
            totalTasks = progress.TotalTasks,
            completedTasks = progress.CompletedTasksCount,
            progressPercent = progress.ProgressPercentage
        });
    }

    private async Task<bool> CanCreateMilestoneAsync(StudentAssignment? assignment) =>
        assignment != null && ((User.IsInRole(AppRoles.Lecturer) && assignment.LecturerProfile?.UserId == ActorUserId) ||
            await userScope.CanManageCampaignAsync(ActorUserId, assignment.CampaignId));

    private async Task<List<SelectListItem>> GetMilestoneOptionsAsync(ulong assignmentId)
    {
        var milestones = await db.AssignmentMilestones.Where(m => m.AssignmentId == assignmentId)
            .OrderBy(m => m.DueOn).ToListAsync();
        return milestones.Select(m => new SelectListItem { Value = m.Id.ToString(), Text = $" {m.Title} (Hạn: {m.DueOn:dd/MM/yyyy})" })
            .ToList();
    }
}
