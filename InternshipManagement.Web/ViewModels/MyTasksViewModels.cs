using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.ViewModels;

public sealed class MyTasksIndexViewModel
{
    public string Filter { get; init; } = "all";
    public DateTime Now { get; init; }
    public List<MyTasksMilestoneGroup> Groups { get; init; } = [];
}

public sealed class MyTasksMilestoneGroup
{
    public string CampaignName { get; init; } = "";
    public string MilestoneTitle { get; init; } = "";
    public bool IsWeeklyPlan { get; init; }
    public DateTime StartsOn { get; init; }
    public DateTime DueOn { get; init; }
    public List<WorkTask> Tasks { get; init; } = [];
}

public sealed class MyTaskDetailsViewModel
{
    public WorkTask Task { get; init; } = null!;
}

public sealed class MyTasksCalendarViewModel
{
    public List<MyTasksCalendarCampaign> Campaigns { get; init; } = [];
}

public sealed class MyTasksCalendarCampaign
{
    public string Name { get; init; } = "";
    public List<MyTasksCalendarWeek> Weeks { get; init; } = [];
}

public sealed class MyTasksCalendarWeek
{
    public DateTime StartsOn { get; init; }
    public DateTime EndsOn { get; init; }
    public List<MyTasksCalendarEvent> Events { get; init; } = [];
}

public sealed class MyTasksCalendarEvent
{
    public DateTime Date { get; init; }
    public string Title { get; init; } = "";
    public string Kind { get; init; } = "";
    public string StudentName { get; init; } = "";
    public string? Status { get; init; }
    public ulong? TaskId { get; init; }
    public bool IsOwnTask { get; init; }
}
