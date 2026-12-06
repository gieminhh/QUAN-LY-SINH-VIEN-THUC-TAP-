using System.Security.Claims;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.ViewModels.Planning;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize(Roles = AppRoles.Lecturer)]
public sealed class PlanningController(ApplicationDbContext db) : Controller
{
    private string? ActorId => User.FindFirstValue(ClaimTypes.NameIdentifier);

    [HttpGet]
    public async Task<IActionResult> Index(ulong? assignmentId)
    {
        var lecturerId = ActorId;
        if (lecturerId is null || !await IsActiveLecturer(lecturerId))
            return Forbid();

        var assignments = await ManagedAssignments(lecturerId)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        if (assignmentId.HasValue && assignments.All(a => a.Id != assignmentId))
            return NotFound();

        var selected = assignments.FirstOrDefault(a => a.Id == assignmentId)
            ?? assignments.FirstOrDefault();
        return View(await BuildViewModel(assignments, selected));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveMilestone(MilestoneForm form)
    {
        var lecturerId = ActorId;
        if (lecturerId is null || !await IsActiveLecturer(lecturerId))
            return Forbid();

        var assignment = await EditableAssignment(form.AssignmentId, lecturerId);
        if (assignment is null)
            return NotFound();

        if (!ModelState.IsValid)
        {
            var assignments = await ManagedAssignments(lecturerId).ToListAsync();
            return View("Index", await BuildViewModel(assignments, assignment));
        }

        ProjectMilestone milestone;
        if (form.Id.HasValue)
        {
            var existing = await db.Set<ProjectMilestone>().FirstOrDefaultAsync(m =>
                m.Id == form.Id.Value && m.AssignmentId == assignment.Id);
            if (existing is null)
                return NotFound();

            var hasOutOfRangeTasks = await db.Set<ProjectTask>().AnyAsync(t =>
                t.MilestoneId == existing.Id &&
                (t.DueDate < form.StartDate!.Value.Date ||
                 t.DueDate > form.DueDate!.Value.Date));
            if (hasOutOfRangeTasks)
            {
                ModelState.AddModelError(nameof(form.DueDate),
                    "Không thể đổi thời gian vì milestone đang có task với hạn nằm ngoài khoảng mới.");
                var assignments = await ManagedAssignments(lecturerId).ToListAsync();
                return View("Index", await BuildViewModel(assignments, assignment));
            }

            milestone = existing;
        }
        else
        {
            milestone = new ProjectMilestone
            {
                AssignmentId = assignment.Id,
                CreatedAt = DateTime.UtcNow
            };
            db.Add(milestone);
        }

        milestone.Title = form.Title.Trim();
        milestone.Description = NormalizeOptionalText(form.Description);
        milestone.StartDate = form.StartDate!.Value.Date;
        milestone.DueDate = form.DueDate!.Value.Date;
        milestone.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã lưu milestone.";
        return RedirectToAction(nameof(Index), new { assignmentId = assignment.Id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveTask(ProjectTaskForm form)
    {
        var lecturerId = ActorId;
        if (lecturerId is null || !await IsActiveLecturer(lecturerId))
            return Forbid();

        var milestone = await db.Set<ProjectMilestone>()
            .Include(m => m.Assignment)
            .FirstOrDefaultAsync(m => m.Id == form.MilestoneId);

        if (milestone?.Assignment is null)
            return NotFound();

        if (await EditableAssignment(milestone.AssignmentId, lecturerId) is null)
            return NotFound();

        if (form.DueDate.HasValue &&
            (form.DueDate.Value.Date < milestone.StartDate.Date ||
             form.DueDate.Value.Date > milestone.DueDate.Date))
        {
            ModelState.AddModelError(nameof(form.DueDate),
                "Hạn task phải nằm trong khoảng thời gian của milestone.");
        }

        if (!ModelState.IsValid)
        {
            var assignments = await ManagedAssignments(lecturerId).ToListAsync();
            var assignment = assignments.FirstOrDefault(a => a.Id == milestone.AssignmentId);
            if (assignment is null)
                return NotFound();
            return View("Index", await BuildViewModel(assignments, assignment));
        }

        ProjectTask task;
        if (form.Id.HasValue)
        {
            var existing = await db.Set<ProjectTask>().FirstOrDefaultAsync(t =>
                t.Id == form.Id.Value && t.MilestoneId == milestone.Id);
            if (existing is null)
                return NotFound();
            task = existing;
        }
        else
        {
            task = new ProjectTask
            {
                MilestoneId = milestone.Id,
                AssignedToUserId = milestone.Assignment.StudentUserId,
                CreatedAt = DateTime.UtcNow
            };
            db.Add(task);
        }

        task.Title = form.Title.Trim();
        task.ExpectedResult = form.ExpectedResult.Trim();
        task.DueDate = form.DueDate!.Value.Date;
        task.Status = form.Status;
        task.AssignedToUserId = milestone.Assignment.StudentUserId;
        task.UpdatedAt = DateTime.UtcNow;
        await db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã lưu task và giao cho sinh viên thuộc hồ sơ.";
        return RedirectToAction(nameof(Index), new { assignmentId = milestone.AssignmentId });
    }

    private IQueryable<LecturerCampaignAssignment> ManagedAssignments(string lecturerId) =>
        db.LecturerCampaignAssignments
            .AsNoTracking()
            .Include(a => a.Campaign)
            .Include(a => a.Student)
            .Where(a => a.LecturerUserId == lecturerId &&
                (a.Status == LecturerAssignmentStatuses.Assigned ||
                 a.Status == LecturerAssignmentStatuses.ApprovedException));

    private async Task<LecturerCampaignAssignment?> EditableAssignment(
        ulong assignmentId,
        string lecturerId)
    {
        return await db.LecturerCampaignAssignments
            .Include(a => a.Campaign)
            .FirstOrDefaultAsync(a => a.Id == assignmentId &&
                a.LecturerUserId == lecturerId &&
                a.Campaign != null &&
                a.Campaign.Status != CampaignStatuses.Archived &&
                (a.Status == LecturerAssignmentStatuses.Assigned ||
                 a.Status == LecturerAssignmentStatuses.ApprovedException));
    }

    private Task<bool> IsActiveLecturer(string lecturerId) =>
        db.Users.AnyAsync(u => u.Id == lecturerId && u.IsActive &&
            db.UserRoles.Any(ur => ur.UserId == lecturerId &&
                db.Roles.Any(r => r.Id == ur.RoleId && r.Name == AppRoles.Lecturer)));

    private async Task<PlanningViewModel> BuildViewModel(
        List<LecturerCampaignAssignment> assignments,
        LecturerCampaignAssignment? selected)
    {
        var model = new PlanningViewModel
        {
            AssignmentId = selected?.Id,
            StudentName = selected?.Student?.FullName ?? string.Empty,
            CampaignName = selected?.Campaign?.Name ?? string.Empty,
            CanEdit = selected is not null && selected.Campaign?.Status != CampaignStatuses.Archived,
            AssignmentOptions = assignments.Select(a => new SelectListItem
            {
                Value = a.Id.ToString(),
                Text = $"{a.Campaign?.Name} — {a.Student?.FullName}"
            }).ToList()
        };

        if (selected is not null)
        {
            model.Milestones = await db.Set<ProjectMilestone>()
                .AsNoTracking()
                .Include(m => m.Tasks)
                    .ThenInclude(t => t.AssignedToUser)
                .Where(m => m.AssignmentId == selected.Id)
                .OrderBy(m => m.StartDate)
                .ThenBy(m => m.Id)
                .ToListAsync();
        }

        return model;
    }

    private static string? NormalizeOptionalText(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
