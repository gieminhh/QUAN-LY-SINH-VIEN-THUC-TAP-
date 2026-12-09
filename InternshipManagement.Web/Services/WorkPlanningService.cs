using System.Data;
using System.Text.Json;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace InternshipManagement.Web.Services;

public record WorkPlanningResult(bool Success, string Message, ulong? Id = null);

public sealed class WorkPlanningService(ApplicationDbContext db, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    public DateTime Today => clock.GetUtcNow().ToOffset(TimeSpan.FromHours(7)).Date;
    private Task<bool> HasRole(string actor, string role) => db.Users.AnyAsync(u => u.Id == actor && u.IsActive &&
        db.UserRoles.Any(ur => ur.UserId == actor && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)));

    private async Task<IQueryable<LecturerCampaignAssignment>> VisibleAssignments(string actor)
    {
        var query = db.LecturerCampaignAssignments.AsNoTracking();
        if (!await db.Users.AnyAsync(u => u.Id == actor && u.IsActive)) return query.Where(_ => false);
        if (await HasRole(actor, AppRoles.Admin)) return query;
        var student = await HasRole(actor, AppRoles.Student);
        var lecturer = await HasRole(actor, AppRoles.Lecturer);
        var currentScopes = db.UserRoleScopes.Where(s => s.UserId == actor && s.Role != null &&
            (s.Role.Name == AppRoles.TrainingManager || s.Role.Name == AppRoles.FacultyManager) &&
            db.UserRoles.Any(ur => ur.UserId == actor && ur.RoleId == s.RoleId));
        return query.Where(a => (student && a.StudentUserId == actor) ||
            (lecturer && a.LecturerUserId == actor && (a.Status == LecturerAssignmentStatuses.Assigned || a.Status == LecturerAssignmentStatuses.ApprovedException)) ||
            currentScopes.Any(s => s.ScopeType == ScopeTypes.Global || (s.ScopeType == ScopeTypes.Campaign && s.CampaignId == a.CampaignId) ||
                (s.ScopeType == ScopeTypes.Major && s.MajorId == a.Campaign!.MajorId) ||
                (s.ScopeType == ScopeTypes.Faculty && a.Campaign!.Major != null && s.FacultyId == a.Campaign.Major.FacultyId)));
    }

    public async Task<bool> CanRead(string actor, ulong campaign, string student) =>
        await (await VisibleAssignments(actor)).AnyAsync(a => a.CampaignId == campaign && a.StudentUserId == student);

    
    public async Task<bool> CanEdit(string actor, ulong campaign, string student)
    {
        // Không cho sinh viên tự tạo hoặc chỉnh sửa kế hoạch.
        if (string.IsNullOrWhiteSpace(actor) ||
            string.IsNullOrWhiteSpace(student) ||
            actor == student)
        {
            return false;
        }

        // Người thao tác phải có tài khoản hoạt động và vai trò Lecturer.
        if (!await HasRole(actor, AppRoles.Lecturer))
        {
            return false;
        }

        // Kiểm tra phân công, đợt thực tập và sinh viên bằng JOIN.
        var assignment = await (
            from a in db.LecturerCampaignAssignments.AsNoTracking()
            join c in db.Campaigns.AsNoTracking()
                on a.CampaignId equals c.Id
            join s in db.Users.AsNoTracking()
                on a.StudentUserId equals s.Id
            where a.CampaignId == campaign
                && a.StudentUserId == student
                && a.LecturerUserId == actor
            select new
            {
                a.Status,
                CampaignStatus = c.Status,
                StudentActive = s.IsActive,
                StudentMajorId = s.MajorId,
                CampaignMajorId = c.MajorId
            }
        ).FirstOrDefaultAsync();

        if (assignment == null)
        {
            return false;
        }

        // Chỉ chấp nhận phân công chính thức hoặc ngoại lệ đã duyệt.
        if (assignment.Status != LecturerAssignmentStatuses.Assigned &&
            assignment.Status != LecturerAssignmentStatuses.ApprovedException)
        {
            return false;
        }

        // Không cho tạo kế hoạch trong đợt nháp hoặc đã lưu trữ.
        if (assignment.CampaignStatus == CampaignStatuses.Draft ||
            assignment.CampaignStatus == CampaignStatuses.Archived)
        {
            return false;
        }

        // Sinh viên phải đang hoạt động.
        if (!assignment.StudentActive)
        {
            return false;
        }

        // Sinh viên phải thuộc đúng chuyên ngành của đợt.
        if (assignment.StudentMajorId != assignment.CampaignMajorId)
        {
            return false;
        }

        // Sinh viên phải có vai trò Student.
        var isStudent = await HasRole(student, AppRoles.Student);

        return isStudent;
    }


    public async Task<List<WorkProfile>> Profiles(string actor) => await (await VisibleAssignments(actor))
        .Select(a => new { a.CampaignId, StudentId = a.StudentUserId, CampaignName = a.Campaign!.Name, StudentName = a.Student!.FullName }).Distinct()
        .OrderBy(a => a.CampaignName).ThenBy(a => a.StudentName)
        .Select(a => new WorkProfile(a.CampaignId, a.StudentId, a.CampaignName, a.StudentName)).ToListAsync();

    public async Task<WorkPlanningBoard?> Board(string actor, ulong? campaign, string? student)
    {
        var profiles = await Profiles(actor);
        var profile = campaign.HasValue && !string.IsNullOrEmpty(student)
            ? profiles.FirstOrDefault(p => p.CampaignId == campaign && p.StudentId == student)
            : profiles.FirstOrDefault(p => !campaign.HasValue || p.CampaignId == campaign);
        if (profile is null && (campaign.HasValue || !string.IsNullOrEmpty(student))) return null;
        var board = new WorkPlanningBoard { Profiles = profiles, Profile = profile, Today = Today };
        if (profile is null) return board;
        board.CanEdit = await CanEdit(actor, profile.CampaignId, profile.StudentId);
        board.Milestones = await db.Set<WorkMilestone>().AsNoTracking().Include(m => m.Tasks)
            .Where(m => m.CampaignId == profile.CampaignId && m.StudentId == profile.StudentId).OrderBy(m => m.StartsOn).ThenBy(m => m.Id).ToListAsync();
        board.History = await db.Set<WorkChangeAudit>().AsNoTracking().Where(a => a.CampaignId == profile.CampaignId && a.StudentId == profile.StudentId)
            .OrderByDescending(a => a.Id).Take(50).ToListAsync();
        return board;
    }

    
    public async Task<WorkTaskDetail?> TaskDetails(string actor, ulong id)
    {
        var task = await db.Set<WorkTask>().AsNoTracking()
            .Include(t => t.Milestone).ThenInclude(m => m!.Student)
            .Include(t => t.Milestone).ThenInclude(m => m!.Campaign)
            .SingleOrDefaultAsync(t => t.Id == id);

        if (task?.Milestone is null ||
            !await CanRead(actor, task.Milestone.CampaignId, task.Milestone.StudentId))
            return null;

        var isStudent = await HasRole(actor, AppRoles.Student);
        var canEdit = await CanEdit(
            actor,
            task.Milestone.CampaignId,
            task.Milestone.StudentId);

        return new WorkTaskDetail
        {
            Task = task,
            CanEdit = canEdit,

            // Sinh viên chỉ được chuyển TODO hoặc IN_PROGRESS.
            CanStudentUpdate = isStudent &&
                actor == task.Milestone.StudentId &&
                (task.Status == WorkTaskStatuses.Todo ||
                task.Status == WorkTaskStatuses.InProgress),

            // Chỉ giảng viên phụ trách mới được duyệt.
            CanApprove = canEdit &&
                task.Status == WorkTaskStatuses.PendingReview,

            IsOverdue = WorkPlanningRules.IsOverdue(task, Today),

            History = await db.Set<WorkChangeAudit>().AsNoTracking()
                .Where(a =>
                    a.EntityKind == "TASK" &&
                    a.EntityId == id &&
                    a.CampaignId == task.Milestone.CampaignId &&
                    a.StudentId == task.Milestone.StudentId)
                .OrderByDescending(a => a.Id)
                .Take(50)
                .ToListAsync()
        };
    }


    private async Task<WorkPlanningResult> Change(string actor, ulong campaignId, string student, Func<Campaign, Task<WorkPlanningResult>> action)
    {
        var termId = await db.Campaigns.AsNoTracking().Where(c => c.Id == campaignId).Select(c => (ulong?)c.TermId).SingleOrDefaultAsync();
        if (!termId.HasValue || !await CanEdit(actor, campaignId, student)) return new(false, "Bạn không có quyền giao hoặc sửa công việc cho hồ sơ này.");
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
            // Same lock as SupervisionService: removing/changing the supervisor cannot race a write.
            await db.Terms.FromSqlInterpolated($"SELECT * FROM terms WHERE id = {termId.Value} FOR UPDATE").AsNoTracking().ToListAsync();
            var campaign = await db.Campaigns.AsNoTracking().SingleAsync(c => c.Id == campaignId);
            if (campaign.TermId != termId || !await CanEdit(actor, campaignId, student)) return new(false, "Phân công hoặc quyền đã thay đổi. Vui lòng tải lại.");
            var result = await action(campaign);
            if (!result.Success) return result;
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return result;
        }
        catch (DbUpdateConcurrencyException) { return new(false, "Dữ liệu đã được sửa đồng thời. Vui lòng tải lại."); }
        catch (Exception ex) when (ex is MySqlException { Number: 1062 or 1205 or 1213 } ||
            ex is DbUpdateException { InnerException: MySqlException { Number: 1062 or 1205 or 1213 } })
        { return new(false, "Kế hoạch tuần đã tồn tại hoặc có thao tác đồng thời. Vui lòng tải lại."); }
    }

    private static string? ValidateText(string title, string expected, string? description, string? reason, bool edit)
    {
        if (string.IsNullOrWhiteSpace(title) || title.Trim().Length > 250) return "Tiêu đề phải từ 1 đến 250 ký tự.";
        if (string.IsNullOrWhiteSpace(expected) || expected.Trim().Length > 2000) return "Kết quả cần đạt phải từ 1 đến 2000 ký tự.";
        if (description?.Length > 4000) return "Mô tả tối đa 4000 ký tự.";
        if ((edit && string.IsNullOrWhiteSpace(reason)) || reason?.Trim().Length > 1000) return "Khi điều chỉnh cần nhập lý do, tối đa 1000 ký tự.";
        return null;
    }

    public Task<WorkPlanningResult> SaveMilestone(string actor, WorkMilestoneForm form) => Change(actor, form.CampaignId, form.StudentId, async campaign =>
    {
        var error = ValidateText(form.Title, form.ExpectedResult, form.Description, form.Reason, form.Id.HasValue);
        if (error is not null) return new(false, error);
        var start = form.StartsOn.Date; var due = form.DueOn.Date;
        if (form.IsWeeklyPlan)
        {
            if (start < campaign.StartDate.Date || start > campaign.EndDate.Date) return new(false, "Chọn một ngày trong đợt để lập kế hoạch tuần.");
            (start, due) = WorkPlanningRules.WeekRange(start, campaign.StartDate, campaign.EndDate);
        }
        if (!WorkPlanningRules.Contains(campaign.StartDate, campaign.EndDate, start, due)) return new(false, "Khoảng ngày phải hợp lệ và nằm trong thời gian của đợt.");
        var milestone = form.Id.HasValue ? await db.Set<WorkMilestone>().SingleOrDefaultAsync(m => m.Id == form.Id) : null;
        if (form.Id.HasValue && (milestone is null || milestone.CampaignId != form.CampaignId || milestone.StudentId != form.StudentId ||
            milestone.IsWeeklyPlan != form.IsWeeklyPlan)) return new(false, "Không tìm thấy mốc thuộc hồ sơ này hoặc loại mốc đã bị thay đổi.");
        if (milestone is not null && milestone.Revision != form.Revision) return new(false, "Biểu mẫu đã cũ. Vui lòng tải lại mốc công việc.");
        if (form.IsWeeklyPlan && await db.Set<WorkMilestone>().AnyAsync(m => m.CampaignId == form.CampaignId && m.StudentId == form.StudentId &&
            m.IsWeeklyPlan && m.StartsOn == start && (!form.Id.HasValue || m.Id != form.Id))) return new(false, "Hồ sơ đã có kế hoạch cho tuần này. Hãy sửa kế hoạch hiện có.");
        if (milestone is not null && await db.Set<WorkTask>().AnyAsync(t => t.MilestoneId == milestone.Id && (t.StartsOn < start || t.DueOn > due)))
            return new(false, "Khoảng ngày mới nằm ngoài lịch của nhiệm vụ hiện có. Điều chỉnh nhiệm vụ trước khi thu hẹp mốc.");
        var before = milestone is null ? null : Snapshot(milestone);
        var oldTitle = milestone?.Title; var oldDue = milestone?.DueOn;
        var created = milestone is null;
        milestone ??= new WorkMilestone { CampaignId = form.CampaignId, StudentId = form.StudentId, IsWeeklyPlan = form.IsWeeklyPlan, CreatedById = actor, CreatedAt = Now };
        if (created) db.Add(milestone);
        milestone.Title = form.Title.Trim(); milestone.Description = form.Description?.Trim(); milestone.ExpectedResult = form.ExpectedResult.Trim();
        milestone.StartsOn = start; milestone.DueOn = due; milestone.UpdatedById = actor; milestone.UpdatedAt = Now;
        if (!created) milestone.Revision++;
        await db.SaveChangesAsync();
        await Audit(actor, milestone.CampaignId, milestone.StudentId, "MILESTONE", milestone.Id, before, Snapshot(milestone),
            created ? $"Tạo {(milestone.IsWeeklyPlan ? "kế hoạch tuần" : "milestone")}: {milestone.Title}" : $"Sửa mốc: {oldTitle} → {milestone.Title}; hạn {oldDue:dd/MM/yyyy} → {due:dd/MM/yyyy}",
            created ? "Tạo mới" : form.Reason!.Trim());
        return new(true, "Đã lưu mốc công việc và lịch sử.", milestone.Id);
    });

    
    public async Task<WorkPlanningResult> SaveTask(string actor, WorkTaskForm form)
    {
        var target = await db.Set<WorkMilestone>().AsNoTracking()
            .SingleOrDefaultAsync(m => m.Id == form.MilestoneId);

        if (target is null)
            return new(false, "Không tìm thấy mốc công việc.");

        var existing = form.Id.HasValue
            ? await db.Set<WorkTask>().AsNoTracking()
                .Include(t => t.Milestone)
                .SingleOrDefaultAsync(t => t.Id == form.Id)
            : null;

        if (form.Id.HasValue &&
            (existing?.Milestone is null ||
            existing.Milestone.CampaignId != target.CampaignId ||
            existing.Milestone.StudentId != target.StudentId))
            return new(false, "Không được chuyển nhiệm vụ sang hồ sơ/đợt khác.");

        return await Change(actor, target.CampaignId, target.StudentId, async campaign =>
        {
            var milestone = await db.Set<WorkMilestone>()
                .SingleAsync(m => m.Id == target.Id);

            var error = ValidateText(
                form.Title, form.ExpectedResult, form.Description,
                form.Reason, form.Id.HasValue);

            if (error is not null)
                return new(false, error);

            if (!WorkPlanningRules.Contains(
                    milestone.StartsOn, milestone.DueOn,
                    form.StartsOn, form.DueOn))
                return new(false, "Lịch nhiệm vụ phải nằm trong mốc/kế hoạch đã chọn và hạn không trước ngày bắt đầu.");

            if (!WorkPlanningRules.Contains(
                    campaign.StartDate, campaign.EndDate,
                    form.StartsOn, form.DueOn))
                return new(false, "Lịch nhiệm vụ phải nằm trong thời gian hiện tại của đợt.");

            var task = form.Id.HasValue
                ? await db.Set<WorkTask>().Include(t => t.Milestone)
                    .SingleOrDefaultAsync(t => t.Id == form.Id)
                : null;

            if (form.Id.HasValue &&
                (task?.Milestone is null ||
                task.Milestone.CampaignId != milestone.CampaignId ||
                task.Milestone.StudentId != milestone.StudentId))
                return new(false, "Nhiệm vụ đã thay đổi hồ sơ. Vui lòng tải lại.");

            if (task is not null && task.Revision != form.Revision)
                return new(false, "Biểu mẫu đã cũ. Vui lòng tải lại nhiệm vụ.");

            var created = task is null;
            var before = task is null ? null : Snapshot(task);
            var oldStatus = task?.Status;
            var oldDue = task?.DueOn;

            task ??= new WorkTask
            {
                CreatedById = actor,
                CreatedAt = Now,
                Status = WorkTaskStatuses.Todo
            };

            if (created)
                db.Add(task);

            task.MilestoneId = milestone.Id;
            task.Milestone = milestone;
            task.Title = form.Title.Trim();
            task.Description = form.Description?.Trim();
            task.ExpectedResult = form.ExpectedResult.Trim();
            task.StartsOn = form.StartsOn.Date;
            task.DueOn = form.DueOn.Date;

            // Không nhận trạng thái từ form khi sửa nhiệm vụ.
            // Trạng thái chỉ được thay đổi qua luồng cập nhật riêng.
            task.UpdatedById = actor;
            task.UpdatedAt = Now;

            if (!created)
                task.Revision++;

            await db.SaveChangesAsync();

            await Audit(
                actor,
                milestone.CampaignId,
                milestone.StudentId,
                "TASK",
                task.Id,
                before,
                Snapshot(task),
                created
                    ? $"Giao nhiệm vụ: {task.Title}"
                    : $"Sửa nhiệm vụ: {task.Title}; hạn {oldDue:dd/MM/yyyy} → {task.DueOn:dd/MM/yyyy}; trạng thái giữ nguyên: {WorkTaskStatuses.Label(oldStatus!)}",
                created ? "Giao việc mới" : form.Reason!.Trim());

            return new(true, "Đã lưu nhiệm vụ và lịch sử.", task.Id);
        });
    }

    public async Task<WorkPlanningResult> UpdateStudentStatus(
    string actor, ulong taskId, int revision, string? reason)
    {
        if (!await HasRole(actor, AppRoles.Student))
            return new(false, "Chỉ sinh viên mới được cập nhật trạng thái nhiệm vụ.");

        var task = await db.Set<WorkTask>()
            .Include(t => t.Milestone)
            .SingleOrDefaultAsync(t => t.Id == taskId);

        if (task?.Milestone is null ||
            task.Milestone.StudentId != actor ||
            !await CanRead(actor, task.Milestone.CampaignId, task.Milestone.StudentId))
            return new(false, "Bạn không có quyền cập nhật nhiệm vụ này.");
        if (task.Revision != revision)
            return new(false, "Nhiệm vụ đã được cập nhật. Vui lòng tải lại trang.");
        if (reason?.Trim().Length > 1000)
            return new(false, "Nhận xét tối đa 1000 ký tự.");

        var nextStatus = task.Status switch
        {
            WorkTaskStatuses.Todo => WorkTaskStatuses.InProgress,
            WorkTaskStatuses.InProgress => WorkTaskStatuses.PendingReview,
            _ => null
        };

        if (nextStatus is null)
            return new(false, "Trạng thái hiện tại không cho phép sinh viên chuyển tiếp.");

        var before = Snapshot(task);
        var oldStatus = task.Status;

        task.Status = nextStatus;
        task.CompletedAt = null;
        task.Revision++;
        task.UpdatedById = actor;
        task.UpdatedAt = Now;

        var summary = $"Sinh viên chuyển trạng thái: {WorkTaskStatuses.Label(oldStatus)} → {WorkTaskStatuses.Label(nextStatus)}";

        await Audit(
            actor,
            task.Milestone.CampaignId,
            task.Milestone.StudentId,
            "TASK",
            task.Id,
            before,
            Snapshot(task),
            summary,
            string.IsNullOrWhiteSpace(reason) ? "Sinh viên cập nhật trạng thái" : reason.Trim());

        try
        {
            await db.SaveChangesAsync();
            return new(true, "Đã cập nhật trạng thái nhiệm vụ.", task.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(false, "Nhiệm vụ vừa được cập nhật bởi người khác. Vui lòng tải lại.");
        }
    }

    public async Task<WorkPlanningResult> ApproveTask(
        string actor, ulong taskId, string? reason)
    {
        if (!await HasRole(actor, AppRoles.Lecturer))
            return new(false, "Chỉ giảng viên mới được xác nhận hoàn thành.");

        var task = await db.Set<WorkTask>()
            .Include(t => t.Milestone)
            .SingleOrDefaultAsync(t => t.Id == taskId);

        if (task?.Milestone is null ||
            !await CanEdit(actor, task.Milestone.CampaignId, task.Milestone.StudentId))
            return new(false, "Bạn không phải giảng viên phụ trách nhiệm vụ này.");

        if (task.Status != WorkTaskStatuses.PendingReview)
            return new(false, "Chỉ nhiệm vụ đang chờ duyệt mới được xác nhận hoàn thành.");

        if (reason?.Trim().Length > 1000)
            return new(false, "Nhận xét tối đa 1000 ký tự.");

        var before = Snapshot(task);
        var oldStatus = task.Status;

        task.Status = WorkTaskStatuses.Completed;
        task.CompletedAt = Now;
        task.Revision++;
        task.UpdatedById = actor;
        task.UpdatedAt = Now;

        await Audit(
            actor,
            task.Milestone.CampaignId,
            task.Milestone.StudentId,
            "TASK",
            task.Id,
            before,
            Snapshot(task),
            $"Giảng viên xác nhận: {WorkTaskStatuses.Label(oldStatus)} → {WorkTaskStatuses.Label(WorkTaskStatuses.Completed)}",
            string.IsNullOrWhiteSpace(reason) ? "Giảng viên xác nhận hoàn thành" : reason.Trim());

        try
        {
            await db.SaveChangesAsync();
            return new(true, "Đã xác nhận nhiệm vụ hoàn thành.", task.Id);
        }
        catch (DbUpdateConcurrencyException)
        {
            return new(false, "Nhiệm vụ vừa được cập nhật bởi người khác. Vui lòng tải lại.");
        }
    }


    private async Task Audit(string actor, ulong campaign, string student, string kind, ulong id, string? before, string after, string summary, string reason)
    {
        db.Add(new WorkChangeAudit { CampaignId = campaign, StudentId = student, EntityKind = kind, EntityId = id,
            ActorId = actor, ActorName = await db.Users.Where(u => u.Id == actor).Select(u => u.FullName).SingleAsync(),
            BeforeJson = before, AfterJson = after, Summary = summary, Reason = reason, CreatedAt = Now });
    }

    private static string Snapshot(WorkMilestone m) => JsonSerializer.Serialize(new { m.Id, m.CampaignId, m.StudentId, m.IsWeeklyPlan, m.Title, m.Description, m.ExpectedResult, m.StartsOn, m.DueOn, m.Revision });
    private static string Snapshot(WorkTask t) => JsonSerializer.Serialize(new { t.Id, t.MilestoneId, t.Title, t.Description, t.ExpectedResult, t.StartsOn, t.DueOn, t.Status, t.CompletedAt, t.Revision });
}
