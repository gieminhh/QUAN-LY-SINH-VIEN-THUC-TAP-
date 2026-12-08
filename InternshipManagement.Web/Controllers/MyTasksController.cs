using System.Security.Claims;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize(Roles = AppRoles.Student)]
public class MyTasksController(ApplicationDbContext db, TimeProvider clock) : Controller
{
    private string StudentId => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    private DateTime VietnamNow => clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).DateTime;

    [HttpGet]
    public async Task<IActionResult> Index(string? filter)
    {
        var selectedFilter = MyTaskRules.NormalizeFilter(filter);
        var now = VietnamNow;
        var tasks = await db.Set<WorkTask>().AsNoTracking()
            .Include(task => task.Milestone)
                .ThenInclude(milestone => milestone!.Campaign)
            .Where(task => task.Milestone != null && task.Milestone.StudentId == StudentId)
            .OrderBy(task => task.DueOn)
            .ThenBy(task => task.Id)
            .ToListAsync();

        var groups = tasks
            .Where(task => MyTaskRules.MatchesFilter(task.DueOn, task.Status, now, selectedFilter))
            .GroupBy(task => task.MilestoneId)
            .Select(group =>
            {
                var milestone = group.First().Milestone!;
                return new MyTasksMilestoneGroup
                {
                    CampaignName = milestone.Campaign?.Name ?? "",
                    MilestoneTitle = milestone.Title,
                    IsWeeklyPlan = milestone.IsWeeklyPlan,
                    StartsOn = milestone.StartsOn,
                    DueOn = milestone.DueOn,
                    Tasks = group.OrderBy(task => task.DueOn).ThenBy(task => task.Id).ToList()
                };
            })
            .OrderBy(group => group.Tasks[0].DueOn)
            .ThenBy(group => group.MilestoneTitle)
            .ToList();

        return View(new MyTasksIndexViewModel { Filter = selectedFilter, Now = now, Groups = groups });
    }

    [HttpGet]
    public async Task<IActionResult> Details(ulong id)
    {
        var task = await db.Set<WorkTask>().AsNoTracking()
            .Include(item => item.Milestone)
                .ThenInclude(milestone => milestone!.Campaign)
            .Where(item => item.Id == id &&
                item.Milestone != null &&
                item.Milestone.StudentId == StudentId)
            .SingleOrDefaultAsync();

        if (task?.Milestone is null ||
            !MyTaskRules.CanAccessTask(task.Milestone.StudentId, StudentId))
            return NotFound();

        return View(new MyTaskDetailsViewModel { Task = task });
    }

    [HttpGet]
    public async Task<IActionResult> Calendar()
    {
        var studentId = StudentId;
        var campaignIds = await db.CampaignParticipants.AsNoTracking()
            .Where(participant => participant.StudentId == studentId)
            .Select(participant => participant.CampaignId)
            .ToListAsync();

        if (campaignIds.Count == 0)
            return View(new MyTasksCalendarViewModel());

        var campaigns = await db.Campaigns.AsNoTracking()
            .Where(campaign => campaignIds.Contains(campaign.Id))
            .OrderBy(campaign => campaign.StartDate)
            .ThenBy(campaign => campaign.Name)
            .ToListAsync();
        var milestones = await db.Set<WorkMilestone>().AsNoTracking()
            .Include(milestone => milestone.Student)
            .Include(milestone => milestone.Tasks)
            .Where(milestone => campaignIds.Contains(milestone.CampaignId))
            .ToListAsync();

        var calendarCampaigns = campaigns.Select(campaign =>
        {
            var events = milestones
                .Where(milestone => milestone.CampaignId == campaign.Id)
                .SelectMany(milestone =>
                {
                    var entries = new List<MyTasksCalendarEvent>
                    {
                        new()
                        {
                            Date = milestone.DueOn,
                            Title = milestone.Title,
                            Kind = milestone.IsWeeklyPlan ? "Hạn kế hoạch tuần" : "Hạn milestone",
                            StudentName = milestone.Student?.FullName ?? ""
                        }
                    };

                    entries.AddRange(milestone.Tasks
                        .Where(task => task.Status != WorkTaskStatuses.Cancelled)
                        .Select(task => new MyTasksCalendarEvent
                        {
                            Date = task.DueOn,
                            Title = task.Title,
                            Kind = "Hạn nhiệm vụ",
                            StudentName = milestone.Student?.FullName ?? "",
                            Status = task.Status,
                            TaskId = task.Id,
                            IsOwnTask = MyTaskRules.CanAccessTask(milestone.StudentId, studentId)
                        }));
                    return entries;
                })
                .ToList();

            var weeks = events
                .GroupBy(entry => WorkPlanningRules.WeekRange(
                    entry.Date,
                    campaign.StartDate,
                    campaign.EndDate))
                .OrderBy(week => week.Key.Start)
                .Select(week => new MyTasksCalendarWeek
                {
                    StartsOn = week.Key.Start,
                    EndsOn = week.Key.End,
                    Events = week.OrderBy(entry => entry.Date).ThenBy(entry => entry.Title).ToList()
                })
                .ToList();

            return new MyTasksCalendarCampaign { Name = campaign.Name, Weeks = weeks };
        }).ToList();

        return View(new MyTasksCalendarViewModel { Campaigns = calendarCampaigns });
    }
}
