using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.ViewModels;

namespace InternshipManagement.Web.Services;

public class WorkTaskService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    IUserScopeService userScope,
    DomainSync sync,
    ILogger<WorkTaskService> logger) : IWorkTaskService
{
    public async Task<IQueryable<StudentAssignment>> GetAccessibleAssignmentsAsync(string userId)
    {
        await sync.RunAsync();
        var user = await userManager.FindByIdAsync(userId);
        var assignments = db.StudentAssignments.AsQueryable();
        if (user == null || !user.IsActive) return assignments.Where(a => false);

        var roles = await userManager.GetRolesAsync(user);
        var isStudent = roles.Contains(AppRoles.Student);
        var isLecturer = roles.Contains(AppRoles.Lecturer);
        var isCompany = roles.Contains(AppRoles.Company);
        var campaigns = await userScope.FilterAccessibleCampaignsAsync(userId, db.Campaigns);
        return assignments.Where(a =>
            (isStudent && a.StudentProfile!.UserId == userId) ||
            (isLecturer && a.LecturerProfile!.UserId == userId) ||
            campaigns.Any(c => c.Id == a.CampaignId) ||
            (isCompany && a.Campaign!.Kind == CampaignKinds.Internship &&
             db.PlacementMentors.Any(m => m.Id == a.CompanyMentorId && m.UserId == userId &&
                 db.Companies.Any(c => c.Id == m.CompanyId && c.Status == "APPROVED" && c.MajorId == a.Campaign!.MajorId))));
    }

    public async Task<StudentAssignment?> GetStudentAssignmentAsync(string userId, ulong? assignmentId = null, ulong? campaignId = null)
    {
        var query = (await GetAccessibleAssignmentsAsync(userId))
            .Include(a => a.Campaign)
            .Include(a => a.StudentProfile).ThenInclude(s => s!.User)
            .Include(a => a.LecturerProfile).ThenInclude(l => l!.User)
            .Include(a => a.PlacementMentor)
            .AsQueryable();
        if (assignmentId.HasValue) query = query.Where(a => a.Id == assignmentId.Value);
        if (campaignId.HasValue) query = query.Where(a => a.CampaignId == campaignId.Value);
        return await query.OrderByDescending(a => a.Id).FirstOrDefaultAsync();
    }

    private async Task<AssignmentProgressView?> ReadProgressAsync(ulong assignmentId)
    {
        return await db.AssignmentProgressViews
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.AssignmentId == assignmentId);
    }

    public async Task<AssignmentProgressView?> GetAssignmentProgressAsync(string actorUserId, ulong assignmentId)
    {
        var assignments = await GetAccessibleAssignmentsAsync(actorUserId);
        return await assignments.AnyAsync(a => a.Id == assignmentId)
            ? await ReadProgressAsync(assignmentId)
            : null;
    }

    public async Task<WorkTaskListViewModel?> GetTaskListViewModelAsync(string actorUserId, ulong? assignmentId = null)
    {
        var user = await userManager.FindByIdAsync(actorUserId);
        if (user == null) return null;

        var roles = await userManager.GetRolesAsync(user);
        var isStudent = roles.Contains(AppRoles.Student);
        var isLecturer = roles.Contains(AppRoles.Lecturer);
        var isAdmin = roles.Contains(AppRoles.Admin);
        var isManager = isAdmin || roles.Contains(AppRoles.TrainingManager) || roles.Contains(AppRoles.FacultyManager);

        var assignment = await GetStudentAssignmentAsync(actorUserId, assignmentId);
        if (assignment == null && assignmentId.HasValue) return null;
        var accessible = await GetAccessibleAssignmentsAsync(actorUserId);
        var lecturerAssignments = await accessible
            .Include(a => a.Campaign)
            .Include(a => a.StudentProfile).ThenInclude(s => s!.User)
            .OrderBy(a => a.StudentProfile!.StudentCode).ThenByDescending(a => a.Id)
            .ToListAsync();
        if (assignment == null)
        {
            return new WorkTaskListViewModel { IsStudent = isStudent, IsLecturer = isLecturer };
        }

        // Fetch progress from view
        var progress = await ReadProgressAsync(assignment.Id);

        // Fetch milestones and their tasks
        var milestones = await db.AssignmentMilestones
            .Include(m => m.Tasks).ThenInclude(t => t.CreatedByUser)
            .Where(m => m.AssignmentId == assignment.Id)
            .OrderBy(m => m.DueOn)
            .ToListAsync();

        // Fetch tasks without milestone
        var unassignedTasks = await db.AssignmentTasks
            .Include(t => t.CreatedByUser)
            .Where(t => t.AssignmentId == assignment.Id && t.MilestoneId == null)
            .OrderBy(t => t.DueAt)
            .ToListAsync();

        return new WorkTaskListViewModel
        {
            Assignment = assignment,
            Progress = progress,
            Milestones = milestones,
            UnassignedTasks = unassignedTasks,
            IsStudent = isStudent,
            IsLecturer = isLecturer,
            CanManageTasks = (isStudent && assignment.StudentProfile?.UserId == actorUserId) ||
                (isLecturer && assignment.LecturerProfile?.UserId == actorUserId) || isManager,
            CanManageMilestones = (isLecturer && assignment.LecturerProfile?.UserId == actorUserId) ||
                (isManager && await userScope.CanManageCampaignAsync(actorUserId, assignment.CampaignId)),
            LecturerAssignments = lecturerAssignments,
            SelectedAssignmentId = assignment.Id
        };
    }

    public async Task<(bool Success, string Message, ulong? MilestoneId)> CreateMilestoneAsync(string actorUserId, WorkMilestoneCreateViewModel model)
    {
        var assignment = await db.StudentAssignments.Include(a=>a.Campaign)
            .Include(a => a.LecturerProfile)
            .FirstOrDefaultAsync(a => a.Id == model.AssignmentId);

        if (assignment == null)
        {
            return (false, "Không tìm thấy thông tin phân công.", null);
        }
        if (assignment.Campaign?.Status != CampaignStatuses.Open) return (false, "Đợt đã khóa.", null);

        var user = await userManager.FindByIdAsync(actorUserId);
        if (user == null || !user.IsActive) return (false, "Người dùng không hợp lệ.", null);

        var roles = await userManager.GetRolesAsync(user);
        var isAuthorized = await userScope.CanManageCampaignAsync(actorUserId, assignment.CampaignId) ||
                           (roles.Contains(AppRoles.Lecturer) && assignment.LecturerProfile?.UserId == actorUserId);

        if (!isAuthorized)
        {
            return (false, "Chỉ giảng viên hướng dẫn hoặc cán bộ quản trị mới được tạo mốc công việc.", null);
        }

        if (!Sprint3Values.ValidDate(model.DueOn) ||
            (model.StartsOn.HasValue && (!Sprint3Values.ValidDate(model.StartsOn.Value) || model.DueOn.Date < model.StartsOn.Value.Date)))
        {
            return (false, "Hạn hoàn thành mốc (DueOn) phải sau hoặc bằng ngày bắt đầu (StartsOn).", null);
        }

        if (!Sprint3Values.ValidTitle(model.Title) || !Sprint3Values.FitsText(model.Description))
            return (false, "Tiêu đề hoặc mô tả mốc công việc không hợp lệ.", null);

        var milestone = new AssignmentMilestone
        {
            AssignmentId = model.AssignmentId,
            Title = model.Title.Trim(),
            Description = model.Description?.Trim(),
            StartsOn = model.StartsOn?.Date,
            DueOn = model.DueOn.Date,
            CreatedByUserId = actorUserId,
            CreatedAt = DateTime.UtcNow,
            UpdatedAt = DateTime.UtcNow
        };

        db.AssignmentMilestones.Add(milestone);
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Could not save milestone for assignment {AssignmentId}", model.AssignmentId);
            return (false, "Không thể lưu mốc công việc.", null);
        }

        return (true, "Đã tạo mốc công việc thành công.", milestone.Id);
    }

    public async Task<(bool Success, string Message, ulong? TaskId)> CreateTaskAsync(string actorUserId, WorkTaskCreateViewModel model)
    {
        var assignment = await db.StudentAssignments.Include(a=>a.Campaign)
            .Include(a => a.StudentProfile)
            .Include(a => a.LecturerProfile)
            .FirstOrDefaultAsync(a => a.Id == model.AssignmentId);

        if (assignment == null)
        {
            return (false, "Không tìm thấy thông tin phân công.", null);
        }
        if (assignment.Campaign?.Status != CampaignStatuses.Open) return (false, "Đợt đã khóa.", null);

        var user = await userManager.FindByIdAsync(actorUserId);
        if (user == null || !user.IsActive) return (false, "Người dùng không hợp lệ.", null);

        var roles = await userManager.GetRolesAsync(user);
        var isStudent = roles.Contains(AppRoles.Student) && assignment.StudentProfile?.UserId == actorUserId;
        var isLecturer = roles.Contains(AppRoles.Lecturer) && assignment.LecturerProfile?.UserId == actorUserId;
        var isManager = await userScope.CanManageCampaignAsync(actorUserId, assignment.CampaignId);

        if (!isStudent && !isLecturer && !isManager)
        {
            return (false, "Bạn không có quyền giao hoặc tạo nhiệm vụ cho phân công này.", null);
        }

        if (!Sprint3Values.ValidTitle(model.Title) || !Sprint3Values.ValidDate(model.DueAt) ||
            !Sprint3Values.FitsText(model.Description) || !Sprint3Values.FitsText(model.ExpectedResult))
            return (false, "Tiêu đề, nội dung hoặc hạn nhiệm vụ không hợp lệ.", null);

        if (model.MilestoneId.HasValue)
        {
            var milestoneExists = await db.AssignmentMilestones
                .AnyAsync(m => m.Id == model.MilestoneId.Value && m.AssignmentId == model.AssignmentId);
            if (!milestoneExists)
            {
                return (false, "Mốc công việc được chọn không thuộc phân công này.", null);
            }
        }

        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            var task = new AssignmentTask
            {
                AssignmentId = model.AssignmentId,
                MilestoneId = model.MilestoneId,
                Title = model.Title.Trim(),
                Description = model.Description?.Trim(),
                ExpectedResult = model.ExpectedResult?.Trim(),
                DueAt = model.DueAt,
                Status = AssignmentTaskStatuses.Todo,
                CompletedAt = null,
                CreatedByUserId = actorUserId,
                CreatedAt = DateTime.UtcNow,
                UpdatedAt = DateTime.UtcNow
            };

            db.AssignmentTasks.Add(task);
            await db.SaveChangesAsync();

            var history = new TaskStatusHistory
            {
                TaskId = task.Id,
                FromStatus = null,
                ToStatus = AssignmentTaskStatuses.Todo,
                ChangedByUserId = actorUserId,
                Note = "Khởi tạo nhiệm vụ mới",
                ChangedAt = DateTime.UtcNow
            };

            db.TaskStatusHistories.Add(history);
            await db.SaveChangesAsync();

            await tx.CommitAsync();
            return (true, "Đã tạo nhiệm vụ thành công.", task.Id);
        }
        catch (Exception ex)
        {
            await tx.RollbackAsync();
            logger.LogError(ex, "Could not save task for assignment {AssignmentId}", model.AssignmentId);
            return (false, "Không thể lưu nhiệm vụ.", null);
        }
    }

    public async Task<(bool Success, string Message)> UpdateTaskStatusAsync(string actorUserId, ulong taskId, string newStatus, string? note, long expectedVersion)
    {
        var task = await db.AssignmentTasks
            .Include(t => t.Assignment).ThenInclude(a => a!.Campaign)
            .Include(t => t.Assignment).ThenInclude(a => a!.StudentProfile)
            .Include(t => t.Assignment).ThenInclude(a => a!.LecturerProfile)
            .FirstOrDefaultAsync(t => t.Id == taskId);

        if (task == null)
        {
            return (false, "Không tìm thấy nhiệm vụ.");
        }
        if (task.Assignment?.Campaign?.Status != CampaignStatuses.Open) return (false, "Đợt đã khóa.");

        var user = await userManager.FindByIdAsync(actorUserId);
        if (user == null || !user.IsActive) return (false, "Người dùng không hợp lệ.");

        var roles = await userManager.GetRolesAsync(user);
        var isStudent = roles.Contains(AppRoles.Student) && task.Assignment?.StudentProfile?.UserId == actorUserId;
        var isLecturer = roles.Contains(AppRoles.Lecturer) && task.Assignment?.LecturerProfile?.UserId == actorUserId;
        if (!isStudent && !isLecturer)
            return (false, "Bạn không có quyền thực hiện chuyển trạng thái này.");
        if (task.UpdatedAt.Ticks != expectedVersion)
            return (false, Sprint3Values.ConflictMessage);
        if (!AllowedStatuses(task.Status, isStudent, isLecturer).Contains(newStatus))
            return (false, "Bạn không có quyền thực hiện chuyển trạng thái này.");

        if (note?.Trim().Length > 1000)
            return (false, "Ghi chú tối đa 1000 ký tự.");

        await using var tx = await db.Database.BeginTransactionAsync();
        try
        {
            var oldStatus = task.Status;
            task.Status = newStatus;
            task.UpdatedAt = Sprint3Values.NextVersion(task.UpdatedAt);

            // Enforce DB CHECK: completed_at NOT NULL when COMPLETED, NULL otherwise
            if (newStatus == AssignmentTaskStatuses.Completed)
            {
                task.CompletedAt = task.UpdatedAt;
            }
            else
            {
                task.CompletedAt = null;
            }

            var history = new TaskStatusHistory
            {
                TaskId = task.Id,
                FromStatus = oldStatus,
                ToStatus = newStatus,
                ChangedByUserId = actorUserId,
                Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
                ChangedAt = task.UpdatedAt
            };

            db.TaskStatusHistories.Add(history);
            await db.SaveChangesAsync();

            await tx.CommitAsync();
            return (true, $"Đã cập nhật trạng thái nhiệm vụ sang: {AssignmentTaskStatuses.GetDisplayName(newStatus)}");
        }
        catch (DbUpdateConcurrencyException)
        {
            return (false, Sprint3Values.ConflictMessage);
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Could not update task {TaskId}", taskId);
            return (false, "Không thể cập nhật trạng thái nhiệm vụ.");
        }
    }

    public async Task<WorkTaskDetailsViewModel?> GetTaskDetailsAsync(string actorUserId, ulong taskId)
    {
        var task = await db.AssignmentTasks
            .Include(t => t.Milestone)
            .Include(t => t.CreatedByUser)
            .Include(t => t.Assignment).ThenInclude(a => a!.Campaign)
            .Include(t => t.Assignment).ThenInclude(a => a!.StudentProfile).ThenInclude(s => s!.User)
            .Include(t => t.Assignment).ThenInclude(a => a!.LecturerProfile).ThenInclude(l => l!.User)
            .Include(t => t.StatusHistories).ThenInclude(h => h.ChangedByUser)
            .FirstOrDefaultAsync(t => t.Id == taskId);

        if (task == null) return null;

        var user = await userManager.FindByIdAsync(actorUserId);
        if (user == null) return null;

        var roles = await userManager.GetRolesAsync(user);
        var isStudent = roles.Contains(AppRoles.Student) && task.Assignment?.StudentProfile?.UserId == actorUserId;
        var isLecturer = roles.Contains(AppRoles.Lecturer) && task.Assignment?.LecturerProfile?.UserId == actorUserId;
        var assignments = await GetAccessibleAssignmentsAsync(actorUserId);
        if (!await assignments.AnyAsync(a => a.Id == task.AssignmentId)) return null;

        var allowedStatuses = AllowedStatuses(task.Status, isStudent, isLecturer);

        // Order history descending
        task.StatusHistories = task.StatusHistories.OrderByDescending(h => h.ChangedAt).ThenByDescending(h => h.Id).ToList();

        return new WorkTaskDetailsViewModel
        {
            Task = task,
            AllowedStatuses = allowedStatuses
        };
    }

    private static List<string> AllowedStatuses(string current, bool isStudent, bool isLecturer) => current switch
    {
        AssignmentTaskStatuses.Todo when isStudent || isLecturer => [AssignmentTaskStatuses.InProgress],
        AssignmentTaskStatuses.InProgress when isStudent || isLecturer => [AssignmentTaskStatuses.PendingReview],
        AssignmentTaskStatuses.PendingReview when isLecturer => [AssignmentTaskStatuses.Completed, AssignmentTaskStatuses.InProgress],
        AssignmentTaskStatuses.Completed when isLecturer => [AssignmentTaskStatuses.InProgress],
        _ => []
    };
}
