using InternshipManagement.Web.Models;
using InternshipManagement.Web.ViewModels;

namespace InternshipManagement.Web.Services;

public interface IProgressReportService
{
    Task<ProgressReportListViewModel?> GetReportListViewModelAsync(string actorUserId, ulong? assignmentId = null);
    Task<ProgressReportDetailsViewModel?> GetReportDetailsAsync(string actorUserId, ulong reportId);
    Task<(bool Success, string Message, ulong? ReportId)> CreateReportAsync(string actorUserId, ProgressReportCreateViewModel model);
    Task<ProgressReportEditViewModel?> GetReportEditViewModelAsync(string actorUserId, ulong reportId);
    Task<(bool Success, string Message)> UpdateReportAsync(string actorUserId, ProgressReportEditViewModel model);
    Task<(bool Success, string Message)> MentorReviewAsync(string actor, ReportReviewSubmitViewModel model);
    Task<(bool Success, string Message)> ReviewReportAsync(string reviewerUserId, ReportReviewSubmitViewModel model);
    Task<(bool Success, string? FilePath, string? ContentType, string? OriginalFileName, string? ErrorMessage)> GetAttachmentDownloadAsync(string actorUserId, ulong attachmentId);
}
