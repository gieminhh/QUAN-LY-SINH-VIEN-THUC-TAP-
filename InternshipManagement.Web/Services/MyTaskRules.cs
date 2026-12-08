namespace InternshipManagement.Web.Services;

public enum MyTaskDeadlineState
{
    Normal,
    DueSoon,
    Overdue
}

public static class MyTaskRules
{
    public const int DueSoonDays = 3;

    public static MyTaskDeadlineState ClassifyDeadline(DateTime? dueOn, string? status, DateTime now)
    {
        if (!dueOn.HasValue ||
            status is Models.WorkTaskStatuses.Completed or Models.WorkTaskStatuses.Cancelled)
            return MyTaskDeadlineState.Normal;

        var dueDate = dueOn.Value.Date;
        if (dueDate < now.Date)
            return MyTaskDeadlineState.Overdue;

        if (dueDate <= now.Date.AddDays(DueSoonDays))
            return MyTaskDeadlineState.DueSoon;

        return MyTaskDeadlineState.Normal;
    }

    public static bool MatchesFilter(DateTime? dueOn, string? status, DateTime now, string filter) =>
        filter switch
        {
            "dueSoon" => ClassifyDeadline(dueOn, status, now) == MyTaskDeadlineState.DueSoon,
            "overdue" => ClassifyDeadline(dueOn, status, now) == MyTaskDeadlineState.Overdue,
            _ => true
        };

    public static string NormalizeFilter(string? filter) =>
        filter is "dueSoon" or "overdue" ? filter : "all";

    public static bool CanAccessTask(string? assignedStudentId, string authenticatedStudentId) =>
        !string.IsNullOrEmpty(assignedStudentId) &&
        assignedStudentId == authenticatedStudentId;
}
