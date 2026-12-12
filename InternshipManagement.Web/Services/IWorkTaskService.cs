using InternshipManagement.Web.Models;
using InternshipManagement.Web.ViewModels;

namespace InternshipManagement.Web.Services;

public interface IWorkTaskService
{
    Task<StudentAssignment?> GetStudentAssignmentAsync(string userId, ulong? assignmentId = null, ulong? campaignId = null);
    Task<IQueryable<StudentAssignment>> GetAccessibleAssignmentsAsync(string userId);
    Task<AssignmentProgressView?> GetAssignmentProgressAsync(string actorUserId, ulong assignmentId);
    Task<WorkTaskListViewModel?> GetTaskListViewModelAsync(string actorUserId, ulong? assignmentId = null);
    Task<(bool Success, string Message, ulong? MilestoneId)> CreateMilestoneAsync(string actorUserId, WorkMilestoneCreateViewModel model);
    Task<(bool Success, string Message, ulong? TaskId)> CreateTaskAsync(string actorUserId, WorkTaskCreateViewModel model);
    Task<(bool Success, string Message)> UpdateTaskStatusAsync(string actorUserId, ulong taskId, string newStatus, string? note, long expectedVersion);
    Task<WorkTaskDetailsViewModel?> GetTaskDetailsAsync(string actorUserId, ulong taskId);
}
