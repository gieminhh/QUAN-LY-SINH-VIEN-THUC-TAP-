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
public class WorkPlanningController(ApplicationDbContext db, WorkPlanningService work) : Controller
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    [HttpGet]
    public async Task<IActionResult> Index(ulong? campaignId, string? studentId)
    {
        var board = await work.Board(Actor, campaignId, studentId);
        return board is null ? NotFound() : View(board);
    }

    [HttpGet, Authorize(Roles = AppRoles.Lecturer)]
    public async Task<IActionResult> Milestone(ulong? id, ulong campaignId, string? studentId, bool weekly = false)
    {
        WorkMilestoneForm form;
        if (id.HasValue)
        {
            var m = await db.Set<WorkMilestone>().AsNoTracking().SingleOrDefaultAsync(m => m.Id == id);
            if (m is null || !await work.CanEdit(Actor, m.CampaignId, m.StudentId)) return NotFound();
            form = new WorkMilestoneForm { Id = m.Id, CampaignId = m.CampaignId, StudentId = m.StudentId, IsWeeklyPlan = m.IsWeeklyPlan,
                Revision = m.Revision, Title = m.Title, Description = m.Description, ExpectedResult = m.ExpectedResult, StartsOn = m.StartsOn, DueOn = m.DueOn };
        }
        else
        {
            if (string.IsNullOrEmpty(studentId) || !await work.CanEdit(Actor, campaignId, studentId)) return NotFound();
            var campaign = await db.Campaigns.AsNoTracking().SingleAsync(c => c.Id == campaignId);
            var anchor = work.Today < campaign.StartDate.Date ? campaign.StartDate.Date : work.Today > campaign.EndDate.Date ? campaign.EndDate.Date : work.Today;
            form = new WorkMilestoneForm { CampaignId = campaignId, StudentId = studentId, IsWeeklyPlan = weekly,
                StartsOn = anchor, DueOn = anchor.AddDays(Math.Min(7, (campaign.EndDate.Date - anchor).Days)) };
        }
        await ProfileLabel(form.CampaignId, form.StudentId);
        return View(form);
    }

    [HttpPost, Authorize(Roles = AppRoles.Lecturer), ValidateAntiForgeryToken]
    public async Task<IActionResult> Milestone(WorkMilestoneForm form)
    {
        if (!await work.CanEdit(Actor, form.CampaignId, form.StudentId)) return NotFound();
        if (ModelState.IsValid)
        {
            var result = await work.SaveMilestone(Actor, form);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Index), new { campaignId = form.CampaignId, studentId = form.StudentId });
            }
            ModelState.AddModelError("", result.Message);
        }
        await ProfileLabel(form.CampaignId, form.StudentId);
        return View(form);
    }

    [HttpGet, Authorize(Roles = AppRoles.Lecturer)]
    public async Task<IActionResult> TaskForm(ulong? id, ulong milestoneId)
    {
        WorkTaskForm form;
        if (id.HasValue)
        {
            var details = await work.TaskDetails(Actor, id.Value);
            if (details is null || !details.CanEdit) return NotFound();
            var t = details.Task;
            form = new WorkTaskForm { Id = t.Id, MilestoneId = t.MilestoneId, Revision = t.Revision, Title = t.Title, Description = t.Description,
                ExpectedResult = t.ExpectedResult, StartsOn = t.StartsOn, DueOn = t.DueOn, Status = t.Status };
        }
        else
        {
            var m = await db.Set<WorkMilestone>().AsNoTracking().SingleOrDefaultAsync(m => m.Id == milestoneId);
            if (m is null || !await work.CanEdit(Actor, m.CampaignId, m.StudentId)) return NotFound();
            var start = work.Today < m.StartsOn ? m.StartsOn : work.Today > m.DueOn ? m.DueOn : work.Today;
            form = new WorkTaskForm { MilestoneId = m.Id, StartsOn = start, DueOn = m.DueOn };
        }
        await PopulateTask(form);
        return View(form);
    }

    [HttpPost, Authorize(Roles = AppRoles.Lecturer), ValidateAntiForgeryToken]
    public async Task<IActionResult> TaskForm(WorkTaskForm form)
    {
        var m = await db.Set<WorkMilestone>().AsNoTracking().SingleOrDefaultAsync(m => m.Id == form.MilestoneId);
        if (m is null || !await work.CanEdit(Actor, m.CampaignId, m.StudentId)) return NotFound();
        if (ModelState.IsValid)
        {
            var result = await work.SaveTask(Actor, form);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Details), new { id = result.Id });
            }
            ModelState.AddModelError("", result.Message);
        }
        await PopulateTask(form);
        return View(form);
    }

    [HttpGet]
    public async Task<IActionResult> Details(ulong id)
    {
        var model = await work.TaskDetails(Actor, id);
        return model is null ? NotFound() : View(model);
    }


    [HttpPost, Authorize(Roles = AppRoles.Student), ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStudentStatus(
        ulong id, int revision, string? reason)
    {
        var result = await work.UpdateStudentStatus(Actor, id, revision, reason);

        if (!result.Success)
            TempData["ErrorMessage"] = result.Message;
        else
            TempData["SuccessMessage"] = result.Message;

        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, Authorize(Roles = AppRoles.Lecturer), ValidateAntiForgeryToken]
    public async Task<IActionResult> ApproveTask(
        ulong id, string? reason)
    {
        var result = await work.ApproveTask(Actor, id, reason);

        if (!result.Success)
            TempData["ErrorMessage"] = result.Message;
        else
            TempData["SuccessMessage"] = result.Message;

        return RedirectToAction(nameof(Details), new { id });
    }


    private async Task ProfileLabel(ulong campaign, string student)
    {
        ViewBag.Profile = (await work.Profiles(Actor)).SingleOrDefault(p => p.CampaignId == campaign && p.StudentId == student);
    }

    private async Task PopulateTask(WorkTaskForm form)
    {
        var milestone = await db.Set<WorkMilestone>().AsNoTracking().SingleAsync(m => m.Id == form.MilestoneId);
        await ProfileLabel(milestone.CampaignId, milestone.StudentId);
        form.Milestones = await db.Set<WorkMilestone>().AsNoTracking().Where(m => m.CampaignId == milestone.CampaignId && m.StudentId == milestone.StudentId)
            .OrderBy(m => m.StartsOn).Select(m => new SelectListItem(m.Title, m.Id.ToString())).ToListAsync();
    }
}
