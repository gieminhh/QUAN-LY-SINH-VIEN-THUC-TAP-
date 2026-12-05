using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.Services;

public static class WorkPlanningRules
{
    public static (DateTime Start, DateTime End) WeekRange(DateTime anchor, DateTime campaignStart, DateTime campaignEnd)
    {
        var monday = anchor.Date.AddDays(-(((int)anchor.DayOfWeek + 6) % 7));
        var sunday = monday.AddDays(6);
        return (monday < campaignStart.Date ? campaignStart.Date : monday, sunday > campaignEnd.Date ? campaignEnd.Date : sunday);
    }

    public static bool Contains(DateTime start, DateTime end, DateTime childStart, DateTime childEnd) =>
        childStart.Date >= start.Date && childEnd.Date <= end.Date && childStart.Date <= childEnd.Date;

    public static bool IsOverdue(WorkTask task, DateTime vietnamToday) =>
        task.Status is not (WorkTaskStatuses.Completed or WorkTaskStatuses.Cancelled) && task.DueOn.Date < vietnamToday.Date;
}
