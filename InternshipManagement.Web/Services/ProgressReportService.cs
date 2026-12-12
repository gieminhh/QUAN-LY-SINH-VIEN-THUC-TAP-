using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.ViewModels;

namespace InternshipManagement.Web.Services;

public class ProgressReportService(
    ApplicationDbContext db,
    UserManager<ApplicationUser> userManager,
    IFileStorageService fileStorage,
    IWorkTaskService taskService,
    ILogger<ProgressReportService> logger,
    CampaignRulesService rules) : IProgressReportService
{
    public async Task<ProgressReportListViewModel?> GetReportListViewModelAsync(string actorUserId, ulong? assignmentId = null)
    {
        var user = await userManager.FindByIdAsync(actorUserId);
        if (user == null) return null;

        var roles = await userManager.GetRolesAsync(user);
        var isStudent = roles.Contains(AppRoles.Student);
        var isLecturer = roles.Contains(AppRoles.Lecturer);
        var assignment = await taskService.GetStudentAssignmentAsync(actorUserId, assignmentId);
        if (assignment == null && assignmentId.HasValue) return null;
        if (assignment == null)
            return new ProgressReportListViewModel { IsStudent = isStudent, IsLecturer = isLecturer };

        var accessible = await taskService.GetAccessibleAssignmentsAsync(actorUserId);
        var lecturerAssignments = await accessible
            .Include(a => a.Campaign)
            .Include(a => a.StudentProfile).ThenInclude(s => s!.User)
            .OrderBy(a => a.StudentProfile!.StudentCode).ThenByDescending(a => a.Id)
            .ToListAsync();

        var reports = await db.ProgressReports
            .Include(r => r.Milestone)
            .Include(r => r.Attachments)
            .Include(r => r.Reviews).ThenInclude(rv => rv.ReviewerUser)
            .Where(r => r.AssignmentId == assignment.Id &&
                (r.Status != ProgressReportStatuses.Draft || (isStudent && assignment.StudentProfile!.UserId == actorUserId)))
            .OrderByDescending(r => r.PeriodEnd)
            .ToListAsync();

        return new ProgressReportListViewModel
        {
            Assignment = assignment,
            Progress = await taskService.GetAssignmentProgressAsync(actorUserId, assignment.Id),
            Reports = reports,
            IsStudent = isStudent && assignment.StudentProfile?.UserId == actorUserId,
            IsLecturer = isLecturer,
            CanSubmitReport = assignment.Campaign?.Status == CampaignStatuses.Open && isStudent && assignment.StudentProfile?.UserId == actorUserId,
            LecturerAssignments = lecturerAssignments,
            SelectedAssignmentId = assignment.Id
        };
    }

    public async Task<ProgressReportDetailsViewModel?> GetReportDetailsAsync(string actorUserId, ulong reportId)
    {
        var report = await db.ProgressReports
            .Include(r => r.Milestone)
            .Include(r => r.Attachments).ThenInclude(a => a.UploadedByUser)
            .Include(r => r.Reviews).ThenInclude(rv => rv.ReviewerUser)
            .Include(r => r.Assignment).ThenInclude(a => a!.Campaign)
            .Include(r => r.Assignment).ThenInclude(a => a!.StudentProfile).ThenInclude(s => s!.User)
            .Include(r => r.Assignment).ThenInclude(a => a!.LecturerProfile).ThenInclude(l => l!.User)
            .FirstOrDefaultAsync(r => r.Id == reportId);

        if (report == null) return null;

        var user = await userManager.FindByIdAsync(actorUserId);
        if (user == null) return null;

        var roles = await userManager.GetRolesAsync(user);
        var isStudent = roles.Contains(AppRoles.Student) && report.Assignment?.StudentProfile?.UserId == actorUserId;
        var isLecturer = roles.Contains(AppRoles.Lecturer) && report.Assignment?.LecturerProfile?.UserId == actorUserId;
        var accessible = await taskService.GetAccessibleAssignmentsAsync(actorUserId);
        if (!await accessible.AnyAsync(a => a.Id == report.AssignmentId) ||
            (report.Status == ProgressReportStatuses.Draft && !isStudent)) return null;

        report.Reviews = report.Reviews.OrderByDescending(rv => rv.ReviewedAt).ThenByDescending(rv => rv.Id).ToList();
        return new ProgressReportDetailsViewModel
        {
            Report = report,
            CanEdit = isStudent && IsEditable(report),
            CanReview = isLecturer && report.Status != ProgressReportStatuses.Draft,
            CanMentorReview = report.ReportType == ProgressReportTypes.InternshipDiary &&
                report.Status == ProgressReportStatuses.Submitted && await IsMentorAsync(actorUserId, report.AssignmentId),
            Versions = (await ReportFiles.ReadVersionsAsync(fileStorage, report))
                .Where(v => isStudent || v.Status != ProgressReportStatuses.Draft).ToList(),
            IsStudent = isStudent
        };
    }

    public async Task<(bool Success, string Message, ulong? ReportId)> CreateReportAsync(string actorUserId, ProgressReportCreateViewModel model)
    {
        var assignment = await taskService.GetStudentAssignmentAsync(actorUserId, model.AssignmentId);
        if (assignment == null || !await IsOwnerAsync(actorUserId, assignment))
            return (false, "Chỉ sinh viên được phân công mới được nộp báo cáo.", null);

        var expectedType = assignment.Campaign?.Kind switch
        {
            CampaignKinds.Project => ProgressReportTypes.ProjectProgress,
            CampaignKinds.Internship => ProgressReportTypes.InternshipDiary,
            _ => null
        };
        if (model.ReportType == ProgressReportTypes.Final ||
            (assignment.Campaign?.Kind == CampaignKinds.Internship && model.ReportType == ProgressReportTypes.InternshipProgress))
            expectedType = model.ReportType;
        if (expectedType == null || model.ReportType != expectedType)
            return (false, "Loại báo cáo không phù hợp với đợt phân công.", null);

        var error = await ValidateReportAsync(model.AssignmentId, model.MilestoneId, model.Title, model.PeriodStart,
            model.PeriodEnd, model.WorkDone, model.ResultSummary, model.Difficulties, model.NextPlan);
        if (error != null) return (false, error, null);

        if (await CheckSubmission(assignment, actorUserId, model.ReportType, model.MilestoneId, model.ResultSummary, model.Attachment != null) is string invalid)
            return (false, invalid, null);
        var draft = model.SaveAsDraft && expectedType == ProgressReportTypes.InternshipDiary;
        if (model.SaveAsDraft && !draft) return (false, "Chỉ nhật ký thực tập hỗ trợ lưu nháp.", null);
        if (expectedType == ProgressReportTypes.InternshipDiary)
        {
            error = await CheckDiaryAsync(assignment, actorUserId, model.PeriodStart, model.PeriodEnd, draft);
            if (error != null) return (false, error, null);
        }

        var report = new ProgressReport
        {
            AssignmentId = model.AssignmentId,
            ReportType = model.ReportType,
            Status = draft ? ProgressReportStatuses.Draft : ProgressReportStatuses.Submitted,
            SubmittedByUserId = actorUserId,
            SubmittedAt = DateTime.UtcNow
        };
        ApplyContent(report, model.MilestoneId, model.Title, model.PeriodStart, model.PeriodEnd,
            model.WorkDone, model.ResultSummary, model.Difficulties, model.NextPlan);
        var result = await SaveReportAsync(report, actorUserId, model.Attachment, isNew: true);
        return (result.Success, result.Message, result.Success ? report.Id : null);
    }

    public async Task<ProgressReportEditViewModel?> GetReportEditViewModelAsync(string actorUserId, ulong reportId)
    {
        var report = await db.ProgressReports
            .Include(r => r.Attachments)
            .Include(r => r.Assignment).ThenInclude(a => a!.StudentProfile)
            .Include(r => r.Assignment).ThenInclude(a => a!.Campaign)
            .FirstOrDefaultAsync(r => r.Id == reportId);

        if (report == null) return null;

        if (!IsEditable(report) || !await IsOwnerAsync(actorUserId, report.Assignment)) return null;

        var milestones = await db.AssignmentMilestones
            .Where(m => m.AssignmentId == report.AssignmentId)
            .OrderBy(m => m.DueOn)
            .ToListAsync();

        return new ProgressReportEditViewModel
        {
            ReportId = report.Id,
            ExpectedVersion = report.UpdatedAt.Ticks,
            AssignmentId = report.AssignmentId,
            MilestoneId = report.MilestoneId,
            ReportType = report.ReportType,
            Title = report.Title,
            PeriodStart = report.PeriodStart,
            PeriodEnd = report.PeriodEnd,
            WorkDone = report.WorkDone,
            ResultSummary = report.ResultSummary,
            Difficulties = report.Difficulties,
            NextPlan = report.NextPlan,
            Status = report.Status,
            SaveAsDraft = report.Status == ProgressReportStatuses.Draft,
            ExistingAttachments = report.Attachments.ToList(),
            MilestoneOptions = milestones.Select(m => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
            {
                Value = m.Id.ToString(),
                Text = $"{m.Title} (Hạn: {m.DueOn:dd/MM/yyyy})"
            }).ToList()
        };
    }

    public async Task<(bool Success, string Message)> UpdateReportAsync(string actorUserId, ProgressReportEditViewModel model)
    {
        var report = await db.ProgressReports
            .Include(r => r.Attachments)
            .Include(r => r.Assignment).ThenInclude(a => a!.StudentProfile)
            .Include(r => r.Assignment).ThenInclude(a => a!.Campaign)
            .FirstOrDefaultAsync(r => r.Id == model.ReportId);
        if (report == null || !await IsOwnerAsync(actorUserId, report.Assignment))
            return (false, "Bạn không có quyền chỉnh sửa báo cáo này.");
        if (report.UpdatedAt.Ticks != model.ExpectedVersion) return (false, Sprint3Values.ConflictMessage);
        if (!IsEditable(report)) return (false, "Báo cáo đã được phê duyệt và đã khóa chỉnh sửa.");

        var error = await ValidateReportAsync(report.AssignmentId, model.MilestoneId, model.Title, model.PeriodStart,
            model.PeriodEnd, model.WorkDone, model.ResultSummary, model.Difficulties, model.NextPlan);
        if (error != null) return (false, error);

        if (await CheckSubmission(report.Assignment!, actorUserId, report.ReportType, model.MilestoneId, model.ResultSummary,
            model.NewAttachment != null || report.Attachments.Count > 0) is string invalid) return (false, invalid);
        var draft = model.SaveAsDraft && report.ReportType == ProgressReportTypes.InternshipDiary;
        if (model.SaveAsDraft && (report.ReportType != ProgressReportTypes.InternshipDiary || report.Status != ProgressReportStatuses.Draft))
            return (false, "Chỉ nhật ký chưa gửi mới được lưu nháp.");
        if (report.ReportType == ProgressReportTypes.InternshipDiary)
        {
            error = await CheckDiaryAsync(report.Assignment!, actorUserId, model.PeriodStart, model.PeriodEnd, draft);
            if (error != null) return (false, error);
        }

        try
        {
            if (model.NewAttachment != null) ReportFiles.Validate(model.NewAttachment);
            if (report.Status != ProgressReportStatuses.Draft) await ReportFiles.ArchiveAsync(fileStorage, report);
        }
        catch (InvalidDataException ex)
        {
            return (false, ex.Message);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Could not archive report {ReportId}", report.Id);
            return (false, "Không thể lưu lịch sử báo cáo. Nội dung hiện tại chưa thay đổi.");
        }

        ApplyContent(report, model.MilestoneId, model.Title, model.PeriodStart, model.PeriodEnd,
            model.WorkDone, model.ResultSummary, model.Difficulties, model.NextPlan);
        report.Status = draft ? ProgressReportStatuses.Draft : ProgressReportStatuses.Submitted;
        report.MentorStatus = MentorReviewStatuses.Pending;
        if (!draft) report.SubmittedAt = DateTime.UtcNow;
        return await SaveReportAsync(report, actorUserId, model.NewAttachment, isNew: false);
    }

    public async Task<(bool Success, string Message)> ReviewReportAsync(string reviewerUserId, ReportReviewSubmitViewModel model)
    {
        var report = await db.ProgressReports
            .Include(r => r.Attachments)
            .Include(r => r.Assignment).ThenInclude(a => a!.LecturerProfile)
            .Include(r => r.Assignment).ThenInclude(a => a!.Campaign)
            .FirstOrDefaultAsync(r => r.Id == model.ReportId);
        var user = await userManager.FindByIdAsync(reviewerUserId);
        if (report == null || user == null || !user.IsActive ||
            report.Assignment?.LecturerProfile?.UserId != reviewerUserId ||
            !await userManager.IsInRoleAsync(user, AppRoles.Lecturer))
            return (false, "Chỉ giảng viên hướng dẫn của sinh viên này mới có quyền xét duyệt báo cáo.");

        if (report.Assignment?.Campaign?.Status != CampaignStatuses.Open) return (false, "Đợt không mở.");
        if (report.Status == ProgressReportStatuses.Draft) return (false, "Nhật ký chưa được gửi.");
        if (report.ReportType == ProgressReportTypes.InternshipDiary)
        {
            var windowError = await rules.CheckWindow(report.Assignment!.CampaignId, reviewerUserId, "ASSESSMENT");
            if (windowError != null) return (false, windowError);
            if (model.Action == ReportReviewActions.Approve && report.Assignment.CompanyMentorId.HasValue &&
                report.MentorStatus != MentorReviewStatuses.Confirmed)
                return (false, "Cần người hướng dẫn doanh nghiệp xác nhận nhật ký trước khi phê duyệt.");
        }

        if (report.UpdatedAt.Ticks != model.ExpectedVersion) return (false, Sprint3Values.ConflictMessage);
        if (!ReportReviewActions.All.Contains(model.Action))
            return (false, "Hành động xét duyệt không hợp lệ.");

        var comment = model.CommentText?.Trim();
        if (!Sprint3Values.FitsText(comment))
            return (false, "Nội dung nhận xét vượt dung lượng cho phép.");
        if (model.Action != ReportReviewActions.Approve && string.IsNullOrWhiteSpace(comment))
            return (false, "Vui lòng nhập nội dung nhận xét hoặc lý do yêu cầu sửa.");
        if (model.Action != ReportReviewActions.Comment && report.Status != ProgressReportStatuses.Submitted)
            return (false, "Chỉ báo cáo đang chờ duyệt mới có thể được duyệt hoặc yêu cầu sửa.");

        // A version becomes historical whenever either the student or the reviewer advances it.
        // Load attachments in the same query as the report so both writers snapshot the same version.
        try
        {
            await ReportFiles.ArchiveAsync(fileStorage, report);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Could not archive report {ReportId} before review", report.Id);
            return (false, "Không thể lưu lịch sử báo cáo. Báo cáo chưa được xét duyệt.");
        }

        if (model.Action == ReportReviewActions.Approve) report.Status = ProgressReportStatuses.Approved;
        if (model.Action == ReportReviewActions.RequestRevision) report.Status = ProgressReportStatuses.RevisionRequested;
        report.UpdatedAt = Sprint3Values.NextVersion(report.UpdatedAt);
        db.ReportReviews.Add(new ReportReview
        {
            ReportId = report.Id,
            ReviewerUserId = reviewerUserId,
            Action = model.Action,
            CommentText = string.IsNullOrEmpty(comment) ? null : comment,
            ReviewedAt = report.UpdatedAt
        });

        try
        {
            await db.SaveChangesAsync();
            return (true, $"Đã thực hiện thành công: {ReportReviewActions.GetDisplayName(model.Action)} báo cáo.");
        }
        catch (DbUpdateConcurrencyException)
        {
            return (false, Sprint3Values.ConflictMessage);
        }
        catch (DbUpdateException ex)
        {
            logger.LogError(ex, "Could not review report {ReportId}", report.Id);
            return (false, "Không thể lưu kết quả xét duyệt báo cáo.");
        }
    }

    public async Task<(bool Success, string? FilePath, string? ContentType, string? OriginalFileName, string? ErrorMessage)> GetAttachmentDownloadAsync(string actorUserId, ulong attachmentId)
    {
        var assignments = await taskService.GetAccessibleAssignmentsAsync(actorUserId);
        var attachment = await db.ReportAttachments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == attachmentId &&
            assignments.Any(assignment => assignment.Id == a.Report!.AssignmentId) &&
            (a.Report!.Status != ProgressReportStatuses.Draft || a.Report.SubmittedByUserId == actorUserId));
        if (attachment != null)
        {
            var path = ReportFiles.GetDownloadPath(fileStorage, attachment);
            if (path != null) return (true, path, attachment.ContentType, attachment.OriginalFileName, null);
        }
        return (false, null, null, null, "Không tìm thấy tệp đính kèm.");
    }

    private async Task<bool> IsOwnerAsync(string actorUserId, StudentAssignment? assignment)
    {
        if (assignment?.Campaign?.Status != CampaignStatuses.Open || assignment.StudentProfile?.UserId != actorUserId) return false;
        var user = await userManager.FindByIdAsync(actorUserId);
        return user != null && user.IsActive && await userManager.IsInRoleAsync(user, AppRoles.Student);
    }

    private static bool IsEditable(ProgressReport report) =>
        report.Status == ProgressReportStatuses.Draft || report.Status == ProgressReportStatuses.RevisionRequested ||
        (report.Status == ProgressReportStatuses.Submitted && report.MentorStatus != MentorReviewStatuses.Confirmed);

    private async Task<string?> CheckSubmission(StudentAssignment assignment, string actor, string type, ulong? milestone, string? link, bool file)
    {
        if (assignment.Campaign?.Status != CampaignStatuses.Open) return "Đợt chưa mở hoặc đã đóng.";
        if (assignment.Campaign.Kind == CampaignKinds.Internship && assignment.CompanyMentorId==null &&
            await db.PlacementChanges.AnyAsync(x=>x.AssignmentId==assignment.Id && x.NewMentor==null))
            return "Đã rút khỏi đơn vị thực tập. Cần phân công lại trước khi nộp.";
        if (type == ProgressReportTypes.InternshipProgress && milestone == null) return "Chọn giai đoạn báo cáo thực tập.";
        if (type == ProgressReportTypes.Final && (!file || !Uri.TryCreate(link, UriKind.Absolute, out var url)
            || url.Scheme != "https" || string.IsNullOrEmpty(url.Host) || url.UserInfo != ""))
            return "Báo cáo cuối kỳ cần tệp và đường dẫn HTTPS tới minh chứng hoặc mã nguồn.";
        return type is ProgressReportTypes.Final or ProgressReportTypes.InternshipProgress
            ? await rules.CheckWindow(assignment.CampaignId, actor, "SUBMISSION") : null;
    }

    private async Task<string?> CheckDiaryAsync(StudentAssignment assignment, string actor, DateTime start, DateTime end, bool draft)
    {
        if (assignment.Campaign == null || start.Date < assignment.Campaign.StartDate.Date || end.Date > assignment.Campaign.EndDate.Date)
            return "Kỳ nhật ký phải nằm trong thời gian đợt thực tập.";
        if (!draft && end.Date > CampaignRulesService.Now.Date) return "Không thể gửi nhật ký cho ngày chưa diễn ra.";
        return await rules.CheckWindow(assignment.CampaignId, actor, "SUBMISSION");
    }

    private async Task<bool> IsMentorAsync(string actor, ulong assignmentId)
    {
        var user = await userManager.FindByIdAsync(actor);
        return user != null && user.IsActive && await userManager.IsInRoleAsync(user, AppRoles.Company) &&
            await db.StudentAssignments.AnyAsync(a => a.Id == assignmentId && a.Campaign!.Kind == CampaignKinds.Internship &&
                db.PlacementMentors.Any(m => m.Id == a.CompanyMentorId && m.UserId == actor &&
                    db.Companies.Any(c => c.Id == m.CompanyId && c.Status == "APPROVED" && c.MajorId == a.Campaign!.MajorId)));
    }

    public async Task<(bool Success, string Message)> MentorReviewAsync(string actor, ReportReviewSubmitViewModel model)
    {
        var report = await db.ProgressReports.Include(r => r.Attachments).Include(r => r.Assignment)
            .FirstOrDefaultAsync(r => r.Id == model.ReportId);
        if (report == null || report.ReportType != ProgressReportTypes.InternshipDiary ||
            !await IsMentorAsync(actor, report.AssignmentId)) return (false, "Bạn không có quyền xác nhận nhật ký này.");
        if (report.Status != ProgressReportStatuses.Submitted) return (false, "Chỉ xử lý nhật ký đã gửi và chưa được GV phê duyệt.");
        if (report.UpdatedAt.Ticks != model.ExpectedVersion) return (false, Sprint3Values.ConflictMessage);
        var error = await rules.CheckWindow(report.Assignment!.CampaignId, actor, "ASSESSMENT");
        if (error != null) return (false, error);
        if (!ReportReviewActions.All.Contains(model.Action) || !Sprint3Values.FitsText(model.CommentText) ||
            (model.Action != ReportReviewActions.Approve && string.IsNullOrWhiteSpace(model.CommentText)))
            return (false, "Hành động hoặc nhận xét không hợp lệ. Yêu cầu sửa cần nêu lý do.");
        if (model.Action != ReportReviewActions.Comment && report.MentorStatus != MentorReviewStatuses.Pending)
            return (false, "Nhật ký đã được DN xử lý. Hãy chờ SV nộp phiên bản mới.");
        try
        {
            await ReportFiles.ArchiveAsync(fileStorage, report);
            if (model.Action == ReportReviewActions.Approve) report.MentorStatus = MentorReviewStatuses.Confirmed;
            if (model.Action == ReportReviewActions.RequestRevision) report.MentorStatus = MentorReviewStatuses.RevisionRequested;
            report.UpdatedAt = Sprint3Values.NextVersion(report.UpdatedAt);
            db.ReportReviews.Add(new ReportReview { ReportId = report.Id, ReviewerUserId = actor, ReviewerRole = "COMPANY",
                Action = model.Action, CommentText = model.CommentText?.Trim(), ReviewedAt = report.UpdatedAt });
            await db.SaveChangesAsync();
            return (true, "Đã lưu phản hồi của người hướng dẫn doanh nghiệp.");
        }
        catch (DbUpdateConcurrencyException) { return (false, Sprint3Values.ConflictMessage); }
        catch (Exception ex) when (ex is DbUpdateException or IOException or UnauthorizedAccessException)
        {
            logger.LogError(ex, "Could not save mentor review for {ReportId}", report.Id);
            return (false, "Không thể lưu xác nhận nhật ký.");
        }
    }

    private async Task<string?> ValidateReportAsync(ulong assignmentId, ulong? milestoneId, string title,
        DateTime start, DateTime end, string workDone, params string?[] otherFields)
    {
        if (!Sprint3Values.ValidDate(start) || !Sprint3Values.ValidDate(end) || end.Date < start.Date)
            return "Ngày kết thúc kỳ báo cáo phải sau hoặc bằng ngày bắt đầu.";
        if (!Sprint3Values.ValidTitle(title) || string.IsNullOrWhiteSpace(workDone) ||
            !Sprint3Values.FitsText(workDone) || !otherFields.All(Sprint3Values.FitsText))
            return "Tiêu đề hoặc nội dung báo cáo không hợp lệ.";
        if (milestoneId.HasValue && !await db.AssignmentMilestones.AnyAsync(m => m.Id == milestoneId && m.AssignmentId == assignmentId))
            return "Mốc công việc được chọn không thuộc phân công này.";
        return null;
    }

    private static void ApplyContent(ProgressReport report, ulong? milestoneId, string title, DateTime start,
        DateTime end, string work, string? result, string? difficulties, string? nextPlan)
    {
        report.MilestoneId = milestoneId;
        report.Title = title.Trim();
        report.PeriodStart = start.Date;
        report.PeriodEnd = end.Date;
        report.WorkDone = work.Trim();
        report.ResultSummary = result?.Trim();
        report.Difficulties = difficulties?.Trim();
        report.NextPlan = nextPlan?.Trim();
        report.UpdatedAt = Sprint3Values.NextVersion(report.UpdatedAt);
    }

    private async Task<(bool Success, string Message)> SaveReportAsync(ProgressReport report, string actorUserId,
        IFormFile? file, bool isNew)
    {
        string? newKey = null;
        try
        {
            if (file != null)
            {
                var (name, contentType) = ReportFiles.Validate(file);
                newKey = await ReportFiles.SaveAsync(fileStorage, file, contentType);
                db.ReportAttachments.Add(new ReportAttachment
                {
                    Report = report,
                    OriginalFileName = name,
                    StorageKey = newKey,
                    ContentType = contentType,
                    SizeBytes = (ulong)file.Length,
                    UploadedByUserId = actorUserId,
                    UploadedAt = report.UpdatedAt
                });
            }
            if (isNew) db.ProgressReports.Add(report);
            await db.SaveChangesAsync();
            return (true, report.Status == ProgressReportStatuses.Draft ? "Đã lưu bản nháp nhật ký." :
                isNew ? "Đã nộp báo cáo tiến độ thành công." : "Đã cập nhật báo cáo tiến độ thành công.");
        }
        catch (InvalidDataException ex)
        {
            return (false, ex.Message);
        }
        catch (DbUpdateConcurrencyException)
        {
            if (newKey != null) fileStorage.DeleteFile(newKey);
            return (false, Sprint3Values.ConflictMessage);
        }
        catch (Exception ex) when (ex is DbUpdateException or IOException or UnauthorizedAccessException)
        {
            if (newKey != null)
            {
                // Check from the database before removing a file if commit acknowledgement was lost.
                try
                {
                    if (!await db.ReportAttachments.AsNoTracking().AnyAsync(a => a.StorageKey == newKey))
                        fileStorage.DeleteFile(newKey);
                }
                catch (Exception cleanupError)
                {
                    logger.LogWarning(cleanupError, "Could not verify ownership of report upload {StorageKey}", newKey);
                }
            }
            logger.LogError(ex, "Could not save report {ReportId}", report.Id);
            return (false, "Không thể lưu báo cáo hoặc tệp đính kèm.");
        }
    }
}
