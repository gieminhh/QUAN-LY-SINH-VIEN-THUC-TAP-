using System.Data;
using System.Text.Json;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;

namespace InternshipManagement.Web.Services;

public record AssignmentChangeResult(bool Success, string? Error = null, ulong? Id = null);

public sealed class AssignmentChangeService(ApplicationDbContext db, IUserScopeService scopes, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private Task<bool> HasRole(string actor, string role) => db.Users.AnyAsync(u => u.Id == actor && u.IsActive &&
        db.UserRoles.Any(ur => ur.UserId == actor && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)));

    private IQueryable<LecturerCampaignAssignment> SupervisedBy(string actor) => db.LecturerCampaignAssignments.Where(a =>
        a.LecturerUserId == actor && (a.Status == LecturerAssignmentStatuses.Assigned || a.Status == LecturerAssignmentStatuses.ApprovedException));

    public async Task<IQueryable<AssignmentChangeRequest>> VisibleTo(string actor)
    {
        var query = db.Set<AssignmentChangeRequest>().AsNoTracking();
        if (!await db.Users.AnyAsync(u => u.Id == actor && u.IsActive)) return query.Where(_ => false);
        var manager = await HasRole(actor, AppRoles.Admin) || await HasRole(actor, AppRoles.TrainingManager) || await HasRole(actor, AppRoles.FacultyManager);
        var campaigns = manager
            ? await scopes.FilterReviewableCampaignsAsync(actor, db.Campaigns.AsNoTracking())
            : db.Campaigns.Where(_ => false);
        var lecturer = await HasRole(actor, AppRoles.Lecturer);
        var supervised = SupervisedBy(actor);
        return query.Where(r => r.StudentId == actor || campaigns.Any(c => c.Id == r.CampaignId) ||
            (lecturer && supervised.Any(a => a.CampaignId == r.CampaignId && a.StudentUserId == r.StudentId)));
    }

    public async Task<bool> CanReview(string actor, AssignmentChangeRequest request)
    {
        if (actor == request.StudentId) return false;
        if ((await HasRole(actor, AppRoles.Admin) || await HasRole(actor, AppRoles.TrainingManager) || await HasRole(actor, AppRoles.FacultyManager)) &&
            await scopes.CanReviewCampaignAsync(actor, request.CampaignId)) return true;
        return await HasRole(actor, AppRoles.Lecturer) && await SupervisedBy(actor).AnyAsync(a =>
            a.CampaignId == request.CampaignId && a.StudentUserId == request.StudentId);
    }

    private sealed record Source(ulong CampaignId, string StudentId, ulong ValueId, string Label, string Snapshot,
        TopicStudentAssignment? TopicAssignment = null, InternshipRegistration? Registration = null);

    private static string Snapshot(TopicStudentAssignment a) => JsonSerializer.Serialize(new
    {
        a.Id, a.CampaignId, a.StudentUserId, a.TopicId, Topic = a.Topic?.Title,
        a.GroupId, Group = a.Group?.GroupName, a.Status, a.IsLocked, a.AssignedAt, a.AdjustedAt
    });
    private static string Snapshot(InternshipRegistration r) => JsonSerializer.Serialize(new
    {
        r.Id, r.CampaignId, r.StudentUserId, r.InternshipPlaceId, Place = r.InternshipPlace?.Name,
        r.PositionTitle, r.StartDate, r.EndDate, r.ApprovalStatus, r.UpdatedAt
    });

    private async Task<Source?> GetSource(string kind, ulong id, bool lockRow)
    {
        if (kind == AssignmentChangeKinds.Topic)
        {
            if (lockRow) await db.TopicStudentAssignments.FromSqlInterpolated($"SELECT * FROM topic_student_assignments WHERE id = {id} FOR UPDATE").ToListAsync();
            var a = await db.TopicStudentAssignments.Include(a => a.Topic).Include(a => a.Group).SingleOrDefaultAsync(a => a.Id == id);
            return a?.Topic is null ? null : new(a.CampaignId, a.StudentUserId, a.Topic.Id, a.Topic.Title, Snapshot(a), a);
        }
        if (kind == AssignmentChangeKinds.InternshipPlace)
        {
            if (lockRow) await db.InternshipRegistrations.FromSqlInterpolated($"SELECT * FROM internship_registrations WHERE id = {id} FOR UPDATE").ToListAsync();
            var r = await db.InternshipRegistrations.Include(r => r.InternshipPlace).SingleOrDefaultAsync(r => r.Id == id);
            return r?.InternshipPlace is null ? null : new(r.CampaignId, r.StudentUserId, r.InternshipPlace.Id, r.InternshipPlace.Name, Snapshot(r), Registration: r);
        }
        return null;
    }

    private async Task<Campaign?> LockCampaign(ulong id)
    {
        return (await db.Campaigns.FromSqlInterpolated($"SELECT * FROM campaigns WHERE id = {id} FOR UPDATE").AsNoTracking().ToListAsync()).SingleOrDefault();
    }

    private static string? ValidateSource(Source source, Campaign campaign)
    {
        if (campaign.Status is CampaignStatuses.Archived or CampaignStatuses.Draft) return "Đợt chưa mở hoặc đã lưu trữ, không thể xin đổi.";
        if (source.TopicAssignment is { } a)
        {
            if (a.Status != MatchStatus.Matched || a.Topic?.CampaignId != campaign.Id) return "Phân công đề tài không còn hiệu lực.";
            if (a.IsLocked || a.Group?.IsLocked == true) return "Phân công hoặc nhóm đã khóa. Cần cán bộ mở khóa trước khi xin đổi.";
        }
        if (source.Registration is { } r && (campaign.Kind != CampaignKinds.Internship || r.ApprovalStatus != InternshipRegistrationStatuses.Approved))
            return "Chỉ xin đổi đơn vị của hồ sơ thực tập đã được duyệt.";
        return null;
    }

    private async Task<(string? Error, Topic? Topic, InternshipPlace? Place)> ValidateTarget(Source source, Campaign campaign, ulong target, ulong? groupId)
    {
        if (source.ValueId == target) return ("Vui lòng chọn đề tài/đơn vị khác hiện tại.", null, null);
        if (source.TopicAssignment is not null)
        {
            var topic = (await db.Topics.FromSqlInterpolated($"SELECT * FROM topics WHERE id = {target} FOR UPDATE").ToListAsync()).SingleOrDefault();
            if (topic is null || topic.CampaignId != campaign.Id || topic.MajorId != campaign.MajorId ||
                topic.ApprovalStatus != TopicApprovalStatuses.Approved || topic.Status is TopicStatuses.Hidden or TopicStatuses.Closed)
                return ("Đề tài mới phải được duyệt, còn tiếp nhận và cùng đợt/ngành.", null, null);
            var count = await db.TopicStudentAssignments.CountAsync(a => a.TopicId == target && a.Status == MatchStatus.Matched);
            if (topic.MaxStudents.HasValue && count >= topic.MaxStudents.Value) return ("Đề tài mới đã đủ chỉ tiêu sinh viên.", null, null);
            if (topic.TopicType == TopicTypes.Group)
            {
                if (groupId.HasValue) await db.TopicAssignmentGroups.FromSqlInterpolated($"SELECT * FROM topic_assignment_groups WHERE id = {groupId.Value} FOR UPDATE").ToListAsync();
                if (!groupId.HasValue || !await db.TopicAssignmentGroups.AnyAsync(g => g.Id == groupId && g.TopicId == target && !g.IsLocked))
                    return ("Chọn nhóm đang mở thuộc đề tài mới. Cán bộ có thể tạo nhóm trước khi gửi lại.", null, null);
            }
            else if (topic.TopicType != TopicTypes.Individual || groupId.HasValue)
                return ("Đề tài cá nhân không sử dụng nhóm hoặc loại đề tài không hợp lệ.", null, null);
            return (null, topic, null);
        }
        if (groupId.HasValue) return ("Đổi đơn vị thực tập không sử dụng nhóm.", null, null);
        var place = (await db.InternshipPlaces.FromSqlInterpolated($"SELECT * FROM internship_places WHERE id = {target} FOR UPDATE").ToListAsync()).SingleOrDefault();
        if (place is null || !place.IsActive || place.CooperationStatus != BusinessCooperationStatuses.ActivePartner)
            return ("Đơn vị mới phải đang hoạt động và đang hợp tác.", null, null);
        var quota = await db.InternshipPositions.Where(p => p.CampaignId == campaign.Id && p.InternshipPlaceId == target &&
            p.ApprovalStatus == InternshipPositionApprovalStatuses.Approved).SumAsync(p => (int?)p.Slots) ?? 0;
        var allocated = await db.InternshipRegistrations.CountAsync(r => r.CampaignId == campaign.Id && r.InternshipPlaceId == target &&
            r.ApprovalStatus != InternshipRegistrationStatuses.Rejected);
        if (allocated >= quota) return ("Đơn vị mới chưa có chỉ tiêu được duyệt hoặc đã hết chỗ.", null, null);
        return (null, null, place);
    }

    private async Task<AssignmentChangeResult> InTransaction(Func<Task<AssignmentChangeResult>> action)
    {
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
            var result = await action();
            if (!result.Success) return result;
            await db.SaveChangesAsync();
            await transaction.CommitAsync();
            return result;
        }
        catch (DbUpdateConcurrencyException) { return new(false, "Dữ liệu vừa thay đổi. Vui lòng tải lại yêu cầu."); }
        catch (Exception ex) when (ex is MySqlException { Number: 1205 or 1213 or 1062 } ||
            ex is DbUpdateException { InnerException: MySqlException { Number: 1205 or 1213 or 1062 } })
        { return new(false, "Có thao tác đồng thời hoặc yêu cầu chờ duyệt đã tồn tại. Vui lòng tải lại."); }
    }

    public async Task<AssignmentChangeResult> Submit(string student, AssignmentChangeForm form)
    {
        if (!await HasRole(student, AppRoles.Student)) return new(false, "Chỉ sinh viên đang hoạt động được gửi yêu cầu.");
        if (string.IsNullOrWhiteSpace(form.Reason) || form.Reason.Trim().Length > 2000) return new(false, "Nhập lý do từ 1 đến 2000 ký tự.");
        var source = await GetSource(form.Kind, form.SourceId, false);
        if (source is null || source.StudentId != student) return new(false, "Không tìm thấy phân công/hồ sơ của bạn.");
        var (document, fileError) = await AssignmentChangeFiles.Read(form.Document);
        if (fileError is not null) return new(false, fileError);
        // GetSource's first read is only for locating the campaign. Reload after taking its lock.
        db.ChangeTracker.Clear();
        return await InTransaction(async () =>
        {
            var campaign = await LockCampaign(source.CampaignId);
            var current = await GetSource(form.Kind, form.SourceId, true);
            if (campaign is null || current is null || current.StudentId != student || current.CampaignId != campaign.Id)
                return new(false, "Phân công/hồ sơ đã thay đổi. Vui lòng tải lại.");
            var error = ValidateSource(current, campaign);
            if (error is not null) return new(false, error);
            if (!await HasRole(student, AppRoles.Student) || !await db.Users.AnyAsync(u => u.Id == student && u.MajorId == campaign.MajorId))
                return new(false, "Sinh viên phải đang hoạt động và thuộc ngành của đợt.");
            if (await db.Set<AssignmentChangeRequest>().AnyAsync(r => r.CampaignId == campaign.Id && r.StudentId == student &&
                r.Kind == form.Kind && r.Status == AssignmentChangeStatuses.Pending)) return new(false, "Bạn đã có yêu cầu cùng loại đang chờ duyệt trong đợt.");
            var target = await ValidateTarget(current, campaign, form.TargetValueId, form.TargetGroupId);
            if (target.Error is not null) return new(false, target.Error);
            var request = new AssignmentChangeRequest
            {
                CampaignId = campaign.Id, StudentId = student, Kind = form.Kind, SourceId = form.SourceId,
                PreviousValueId = current.ValueId, TargetValueId = form.TargetValueId, TargetGroupId = form.TargetGroupId,
                PreviousLabel = current.Label, TargetLabel = target.Topic?.Title ?? target.Place!.Name,
                BeforeSnapshot = current.Snapshot, Reason = form.Reason.Trim(), SubmittedAt = Now, Document = document
            };
            db.Add(request);
            await Audit(request, student, "SUBMITTED", request.Reason);
            await db.SaveChangesAsync();
            return new(true, Id: request.Id);
        });
    }

    public async Task<AssignmentChangeResult> Review(string actor, ulong id, int revision, bool approve, string? comment)
    {
        var info = await db.Set<AssignmentChangeRequest>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == id);
        if (info is null || !await CanReview(actor, info)) return new(false, "Bạn không có quyền duyệt yêu cầu này.");
        if ((!approve && string.IsNullOrWhiteSpace(comment)) || comment?.Trim().Length > 2000) return new(false, "Khi từ chối cần nhập lý do; nhận xét tối đa 2000 ký tự.");
        return await InTransaction(async () =>
        {
            var campaign = await LockCampaign(info.CampaignId);
            var request = (await db.Set<AssignmentChangeRequest>().FromSqlInterpolated($"SELECT * FROM assignment_change_requests WHERE Id = {id} FOR UPDATE").ToListAsync()).Single();
            if (request.Status != AssignmentChangeStatuses.Pending || request.Revision != revision) return new(false, "Yêu cầu đã được xử lý hoặc biểu mẫu đã cũ. Vui lòng tải lại.");
            if (!await CanReview(actor, request)) return new(false, "Quyền duyệt đã thay đổi.");
            if (approve)
            {
                var source = await GetSource(request.Kind, request.SourceId, true);
                if (campaign is null || source is null || source.StudentId != request.StudentId || source.CampaignId != request.CampaignId || source.Snapshot != request.BeforeSnapshot)
                    return new(false, "Dữ liệu gốc đã thay đổi. Hãy từ chối yêu cầu này và yêu cầu sinh viên gửi lại.");
                var error = ValidateSource(source, campaign);
                if (error is not null) return new(false, error);
                if (!await HasRole(request.StudentId, AppRoles.Student) || !await db.Users.AnyAsync(u => u.Id == request.StudentId && u.MajorId == campaign.MajorId))
                    return new(false, "Sinh viên không còn đủ điều kiện trong đợt.");
                var target = await ValidateTarget(source, campaign, request.TargetValueId, request.TargetGroupId);
                if (target.Error is not null) return new(false, target.Error);
                if (source.TopicAssignment is { } a)
                {
                    a.TopicId = target.Topic!.Id;
                    a.Topic = target.Topic;
                    a.GroupId = request.TargetGroupId;
                    a.Group = request.TargetGroupId.HasValue ? await db.TopicAssignmentGroups.SingleAsync(g => g.Id == request.TargetGroupId) : null;
                    a.AdjustedBy = actor;
                    a.AdjustedAt = Now;
                    var adjustmentReason = $"Yêu cầu #{request.Id}: {request.Reason}";
                    a.AdjustmentReason = adjustmentReason[..Math.Min(1000, adjustmentReason.Length)];
                    request.AfterSnapshot = Snapshot(a);
                    db.TopicAssignmentHistories.Add(new TopicAssignmentHistory { AssignmentId = a.Id, TopicId = target.Topic.Id,
                        StudentUserId = a.StudentUserId, GroupId = a.GroupId, Action = "CHANGE_REQUEST_APPROVED", Reason = a.AdjustmentReason, ChangedBy = actor, ChangedAt = Now });
                }
                else if (source.Registration is { } r)
                {
                    r.InternshipPlaceId = target.Place!.Id;
                    r.InternshipPlace = target.Place;
                    r.PositionTitle = target.Place.DefaultPosition;
                    r.UpdatedAt = Now;
                    r.ReviewedByUserId = actor;
                    r.ReviewedAt = Now;
                    request.AfterSnapshot = Snapshot(r);
                    db.InternshipRegistrationReviews.Add(new InternshipRegistrationReview { RegistrationId = r.Id,
                        AttemptNo = Math.Max(1, await db.InternshipRegistrationReviews.Where(v => v.RegistrationId == r.Id).MaxAsync(v => (int?)v.AttemptNo) ?? 1),
                        Action = "PLACE_CHANGED", Comment = $"Yêu cầu #{request.Id}: {request.PreviousLabel} → {request.TargetLabel}. {request.Reason}",
                        PlaceNameSnapshot = target.Place.Name, PositionSnapshot = r.PositionTitle, ActorUserId = actor, CreatedAt = Now });
                }
                request.EffectiveAt = Now;
            }
            request.Status = approve ? AssignmentChangeStatuses.Approved : AssignmentChangeStatuses.Rejected;
            request.ReviewedById = actor;
            request.ReviewedAt = Now;
            request.ReviewComment = comment?.Trim();
            request.Revision++;
            await Audit(request, actor, request.Status, comment?.Trim() ?? "");
            return new(true, Id: id);
        });
    }

    public async Task<AssignmentChangeResult> Cancel(string student, ulong id, int revision)
    {
        var info = await db.Set<AssignmentChangeRequest>().AsNoTracking().SingleOrDefaultAsync(r => r.Id == id);
        if (info is null || info.StudentId != student || !await HasRole(student, AppRoles.Student)) return new(false, "Không tìm thấy yêu cầu của bạn.");
        return await InTransaction(async () =>
        {
            await LockCampaign(info.CampaignId);
            var request = (await db.Set<AssignmentChangeRequest>().FromSqlInterpolated($"SELECT * FROM assignment_change_requests WHERE Id = {id} FOR UPDATE").ToListAsync()).Single();
            if (request.Status != AssignmentChangeStatuses.Pending || request.Revision != revision) return new(false, "Chỉ hủy được yêu cầu còn chờ duyệt. Vui lòng tải lại.");
            request.Status = AssignmentChangeStatuses.Cancelled;
            request.Revision++;
            await Audit(request, student, request.Status, "Sinh viên hủy yêu cầu.");
            return new(true, Id: id);
        });
    }

    private async Task Audit(AssignmentChangeRequest request, string actor, string action, string comment)
    {
        var name = await db.Users.Where(u => u.Id == actor).Select(u => u.FullName).SingleAsync();
        request.Events.Add(new AssignmentChangeEvent { ActorId = actor, ActorName = name, Action = action, Comment = comment, CreatedAt = Now });
    }
}
