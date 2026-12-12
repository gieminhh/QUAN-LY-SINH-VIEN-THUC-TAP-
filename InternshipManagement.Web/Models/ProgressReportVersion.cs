namespace InternshipManagement.Web.Models;

public sealed record ProgressReportVersion(
    DateTime UpdatedAt, string Status, ulong? MilestoneId, string Title,
    DateTime PeriodStart, DateTime PeriodEnd, string WorkDone, string? ResultSummary,
    string? Difficulties, string? NextPlan, ulong[] AttachmentIds, string? MentorStatus = null);
