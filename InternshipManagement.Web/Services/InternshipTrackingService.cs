using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
namespace InternshipManagement.Web.Services;
public class InternshipTrackingService(ApplicationDbContext db, IWorkTaskService tasks, CampaignRulesService rules)
{
    public static bool IsMissing(AssignmentMilestone plan, IEnumerable<ProgressReport> diaries, DateTime today)
    {
        if (!plan.IsWeeklyPlan || !plan.StartsOn.HasValue || plan.DueOn.Date >= today.Date) return false;
        var submitted = diaries.Where(r => r.ReportType == ProgressReportTypes.InternshipDiary && r.Status != ProgressReportStatuses.Draft).ToList();
        for (var day = plan.StartsOn.Value.Date; day <= plan.DueOn.Date; day = day.AddDays(1))
            if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !submitted.Any(r => r.PeriodStart.Date <= day && r.PeriodEnd.Date >= day)) return true;
        return false;
    }
    private async Task<StudentAssignment?> Assignment(string actor, ulong id) =>
        await (await tasks.GetAccessibleAssignmentsAsync(actor)).Include(a => a.Campaign)
            .Include(a => a.StudentProfile).ThenInclude(s => s!.User).Include(a => a.LecturerProfile)
            .FirstOrDefaultAsync(a => a.Id == id && a.Campaign!.Kind == CampaignKinds.Internship);
    public async Task<List<TrackingRow>> Overview(string actor)
    {
        var assignments = await (await tasks.GetAccessibleAssignmentsAsync(actor)).AsNoTracking()
            .Where(a => a.Campaign!.Kind == CampaignKinds.Internship).Include(a => a.Campaign)
            .Include(a => a.StudentProfile).ThenInclude(s => s!.User).OrderBy(a => a.StudentProfile!.StudentCode).ToListAsync();
        var ids = assignments.Select(a => a.Id).ToArray();
        var plans = await db.AssignmentMilestones.AsNoTracking().Where(p => ids.Contains(p.AssignmentId) && p.IsWeeklyPlan).ToListAsync();
        var reports = await db.ProgressReports.AsNoTracking().Where(r => ids.Contains(r.AssignmentId) &&
            (r.Status != ProgressReportStatuses.Draft || r.SubmittedByUserId == actor)).ToListAsync();
        var work = await db.AssignmentTasks.AsNoTracking().Where(t => ids.Contains(t.AssignmentId)).ToListAsync();
        return assignments.Select(a => {
            var diary = reports.Where(r => r.AssignmentId == a.Id && r.ReportType == ProgressReportTypes.InternshipDiary).ToList();
            var items = work.Where(t => t.AssignmentId == a.Id).ToList();
            return new TrackingRow(a, items.Count == 0 ? 0 : Math.Round(100m * items.Count(t => t.Status == AssignmentTaskStatuses.Completed) / items.Count, 2),
                items.Count(t => t.IsOverdue), diary.Count(r => r.Status == ProgressReportStatuses.Submitted && r.MentorStatus != MentorReviewStatuses.RevisionRequested),
                plans.Count(p => p.AssignmentId == a.Id && IsMissing(p, diary, CampaignRulesService.Now.Date)),
                diary.Select(r => (DateTime?)r.UpdatedAt).Max(), diary.Count(r => r.Status == ProgressReportStatuses.Draft),
                plans.Any(p => p.AssignmentId == a.Id), diary.Count(r => r.Status == ProgressReportStatuses.RevisionRequested || r.MentorStatus == MentorReviewStatuses.RevisionRequested));
        }).ToList();
    }
    public async Task<TrackingDetails?> Details(string actor, ulong id)
    {
        var assignment = await Assignment(actor, id);
        if (assignment == null) return null;
        var owner = assignment.StudentProfile?.UserId == actor;
        var lecturer = assignment.LecturerProfile?.UserId == actor;
        var manager = await db.Users.AnyAsync(u => u.Id == actor && u.IsActive) &&
            await db.UserRoles.AnyAsync(ur => ur.UserId == actor && db.Roles.Any(r => r.Id == ur.RoleId &&
                (r.Name == AppRoles.Admin || r.Name == AppRoles.TrainingManager || r.Name == AppRoles.FacultyManager)));
        var plans = await db.AssignmentMilestones.Where(p => p.AssignmentId == id && p.IsWeeklyPlan).OrderBy(p => p.StartsOn).ToListAsync();
        var diaries = await db.ProgressReports.Where(r => r.AssignmentId == id && r.ReportType == ProgressReportTypes.InternshipDiary && (r.Status != ProgressReportStatuses.Draft || owner)).OrderByDescending(r => r.PeriodEnd).ToListAsync();
        return new TrackingDetails { Assignment = assignment, Plans = plans, Diaries = diaries,
            MissingPlans = plans.Where(p => IsMissing(p, diaries, CampaignRulesService.Now.Date)).Select(p => p.Id).ToHashSet(),
            CanPlan = owner, CanMeet = owner || lecturer,
            Meetings = owner || lecturer || manager ? await db.GuidanceMeetings.Where(m => m.AssignmentId == id).OrderByDescending(m => m.StartsAt).ToListAsync() : [] };
    }
    public async Task<PlanForm?> Plan(string actor, ulong assignmentId, ulong id)
    {
        var a = await Assignment(actor, assignmentId);
        if (a?.StudentProfile?.UserId != actor) return null;
        if (id == 0) return new PlanForm { AssignmentId = assignmentId, StartsOn = a.Campaign!.StartDate > CampaignRulesService.Now.Date ? a.Campaign.StartDate : CampaignRulesService.Now.Date,
            DueOn = (a.Campaign.StartDate > CampaignRulesService.Now.Date ? a.Campaign.StartDate : CampaignRulesService.Now.Date).AddDays(6) };
        var p = await db.AssignmentMilestones.FirstOrDefaultAsync(p => p.Id == id && p.AssignmentId == assignmentId && p.IsWeeklyPlan);
        return p == null ? null : new PlanForm { Id = p.Id, AssignmentId = p.AssignmentId, ExpectedVersion = p.UpdatedAt.Ticks, Title = p.Title,
            Description = p.Description ?? "", ExpectedResult = p.ExpectedResult ?? "", StartsOn = p.StartsOn!.Value, DueOn = p.DueOn };
    }
    public async Task<string?> SavePlan(string actor, PlanForm form)
    {
        var a = await Assignment(actor, form.AssignmentId);
        if (a?.StudentProfile?.UserId != actor) return "Bạn không có quyền sửa kế hoạch này.";
        var error = await rules.CheckWindow(a.CampaignId, actor, "SUBMISSION");
        if (error != null) return error;
        if (!Sprint3Values.ValidDate(form.StartsOn) || !Sprint3Values.ValidDate(form.DueOn) || form.DueOn < form.StartsOn ||
            (form.DueOn.Date - form.StartsOn.Date).Days > 6 || form.StartsOn.Date < a.Campaign!.StartDate.Date || form.DueOn.Date > a.Campaign.EndDate.Date)
            return "Kế hoạch phải từ 1 đến 7 ngày và nằm trong thời gian đợt.";
        if (!Sprint3Values.ValidTitle(form.Title) || string.IsNullOrWhiteSpace(form.Description) || string.IsNullOrWhiteSpace(form.ExpectedResult) ||
            !Sprint3Values.FitsText(form.Description) || !Sprint3Values.FitsText(form.ExpectedResult)) return "Vui lòng nhập mục tiêu, công việc và kết quả dự kiến hợp lệ.";
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.StudentAssignments.FromSqlInterpolated($"SELECT * FROM student_assignments WHERE Id={a.Id} FOR UPDATE").AsNoTracking().ToListAsync();
        var plan = form.Id == 0 ? new AssignmentMilestone { AssignmentId = a.Id, CreatedByUserId = actor, IsWeeklyPlan = true } :
            await db.AssignmentMilestones.FirstOrDefaultAsync(p => p.Id == form.Id && p.AssignmentId == a.Id && p.IsWeeklyPlan);
        if (plan == null || (form.Id != 0 && plan.UpdatedAt.Ticks != form.ExpectedVersion)) return Sprint3Values.ConflictMessage;
        if (form.Id != 0 && await db.ProgressReports.AnyAsync(r => r.AssignmentId == a.Id && r.Status != ProgressReportStatuses.Draft &&
            (r.MilestoneId == plan.Id || (r.PeriodStart <= plan.DueOn && r.PeriodEnd >= plan.StartsOn))))
            return "Kế hoạch đã có nhật ký được gửi; không thể sửa hồi tố.";
        if (await db.AssignmentMilestones.AnyAsync(p => p.AssignmentId == a.Id && p.IsWeeklyPlan && p.Id != form.Id && p.StartsOn <= form.DueOn && p.DueOn >= form.StartsOn))
            return "Khoảng thời gian trùng kế hoạch tuần đã có.";
        plan.Title = form.Title.Trim(); plan.Description = form.Description.Trim(); plan.ExpectedResult = form.ExpectedResult.Trim();
        plan.StartsOn = form.StartsOn.Date; plan.DueOn = form.DueOn.Date; plan.UpdatedAt = Sprint3Values.NextVersion(plan.UpdatedAt);
        if (form.Id == 0) db.AssignmentMilestones.Add(plan);
        try { await db.SaveChangesAsync(); await tx.CommitAsync(); return null; }
        catch (DbUpdateConcurrencyException) { return Sprint3Values.ConflictMessage; }
    }
    public async Task<MeetingForm?> Meeting(string actor, ulong assignmentId, ulong id)
    {
        var a = await Assignment(actor, assignmentId);
        if (a == null || (a.StudentProfile?.UserId != actor && a.LecturerProfile?.UserId != actor)) return null;
        if (id == 0) return new MeetingForm { AssignmentId = assignmentId };
        var m = await db.GuidanceMeetings.FirstOrDefaultAsync(m => m.Id == id && m.AssignmentId == assignmentId && m.ConfirmedAt == null);
        return m == null ? null : new MeetingForm { Id = m.Id, AssignmentId = assignmentId, ExpectedVersion = m.UpdatedAt.Ticks,
            Title = m.Title, StartsAt = m.StartsAt, EndsAt = m.EndsAt, Location = m.Location, Agenda = m.Agenda, Outcome = m.Outcome, NextActions = m.NextActions };
    }
    public async Task<string?> SaveMeeting(string actor, MeetingForm form)
    {
        var a = await Assignment(actor, form.AssignmentId);
        if (a == null || (a.StudentProfile?.UserId != actor && a.LecturerProfile?.UserId != actor)) return "Bạn không có quyền sửa lịch hướng dẫn này.";
        var error = await rules.CheckWindow(a.CampaignId, actor, "SUBMISSION");
        if (error != null) return error;
        if (!Sprint3Values.ValidTitle(form.Title) || string.IsNullOrWhiteSpace(form.Location) || form.Location.Length > 500 ||
            string.IsNullOrWhiteSpace(form.Agenda) || !Sprint3Values.FitsText(form.Agenda) || !Sprint3Values.FitsText(form.Outcome) || !Sprint3Values.FitsText(form.NextActions))
            return "Nội dung lịch hẹn không hợp lệ.";
        if (!Sprint3Values.ValidDate(form.StartsAt) || !Sprint3Values.ValidDate(form.EndsAt) || form.EndsAt <= form.StartsAt ||
            form.StartsAt.Date < a.Campaign!.StartDate.Date || form.EndsAt.Date > a.Campaign.EndDate.Date)
            return "Thời gian lịch hẹn không hợp lệ hoặc ngoài đợt.";
        if (form.Confirm && (a.LecturerProfile?.UserId != actor || form.EndsAt > CampaignRulesService.Now || string.IsNullOrWhiteSpace(form.Outcome)))
            return "Chỉ GV hướng dẫn được xác nhận sau buổi gặp và phải ghi kết quả.";
        await using var tx = await db.Database.BeginTransactionAsync();
        await db.LecturerProfiles.FromSqlInterpolated($"SELECT * FROM lecturer_profiles WHERE id={a.LecturerProfileId} FOR UPDATE").AsNoTracking().ToListAsync();
        var m = form.Id == 0 ? new GuidanceMeeting { AssignmentId = a.Id, CreatedByUserId = actor } :
            await db.GuidanceMeetings.FirstOrDefaultAsync(m => m.Id == form.Id && m.AssignmentId == a.Id);
        if (m == null || m.ConfirmedAt.HasValue || (form.Id != 0 && m.UpdatedAt.Ticks != form.ExpectedVersion)) return Sprint3Values.ConflictMessage;
        if (await db.GuidanceMeetings.AnyAsync(x => x.Id != form.Id && x.Assignment!.LecturerProfileId == a.LecturerProfileId &&
            x.StartsAt < form.EndsAt && x.EndsAt > form.StartsAt)) return "GV đã có lịch hướng dẫn trong khoảng thời gian này.";
        m.Title = form.Title.Trim(); m.StartsAt = form.StartsAt; m.EndsAt = form.EndsAt; m.Location = form.Location.Trim();
        m.Agenda = form.Agenda.Trim(); m.Outcome = form.Outcome?.Trim(); m.NextActions = form.NextActions?.Trim();
        m.UpdatedAt = Sprint3Values.NextVersion(m.UpdatedAt);
        if (form.Confirm) { m.ConfirmedAt = DateTime.UtcNow; m.ConfirmedByUserId = actor; }
        if (form.Id == 0) db.GuidanceMeetings.Add(m);
        try { await db.SaveChangesAsync(); await tx.CommitAsync(); return null; }
        catch (DbUpdateConcurrencyException) { return Sprint3Values.ConflictMessage; }
    }
}
