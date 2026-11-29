using System.Data;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services.Matching;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Services;

public sealed class SupervisionService(ApplicationDbContext db, IUserScopeService scopes, TimeProvider clock)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private Task<bool> HasRole(string id, string role) => db.Users.AnyAsync(u => u.Id == id && u.IsActive &&
        db.UserRoles.Any(ur => ur.UserId == id && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)));
    public async Task<bool> CanManage(string actor, ulong campaignId) =>
        (await HasRole(actor, AppRoles.Admin) || await HasRole(actor, AppRoles.TrainingManager) || await HasRole(actor, AppRoles.FacultyManager)) &&
        await scopes.CanReviewCampaignAsync(actor, campaignId);
    private IQueryable<LecturerCampaignAssignment> Active => db.LecturerCampaignAssignments.Where(a =>
        a.Status == LecturerAssignmentStatuses.Assigned || a.Status == LecturerAssignmentStatuses.PendingException || a.Status == LecturerAssignmentStatuses.ApprovedException);
    private Task<int> LoadCount(ulong termId, string lecturer) => db.LecturerCampaignAssignments.CountAsync(a =>
        a.LecturerUserId == lecturer && a.Campaign!.TermId == termId &&
        (a.Status == LecturerAssignmentStatuses.Assigned || a.Status == LecturerAssignmentStatuses.ApprovedException));

    // Every supervision/quota writer uses the same term lock, including legacy profile endpoints.
    private async Task<string?> Change(string actor, ulong campaignId, Func<Campaign, Task<string?>> action)
    {
        if (!await CanManage(actor, campaignId)) return "Bạn không có quyền quản lý phân công của đợt.";
        var term = await db.Campaigns.Where(c => c.Id == campaignId).Select(c => (ulong?)c.TermId).SingleOrDefaultAsync();
        if (!term.HasValue) return "Không tìm thấy đợt.";
        var termId = term.Value;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        await db.Terms.FromSqlInterpolated($"SELECT * FROM terms WHERE id = {termId} FOR UPDATE").AsNoTracking().ToListAsync();
        var campaign = await db.Campaigns.AsNoTracking().SingleAsync(c => c.Id == campaignId);
        if (campaign.TermId != termId) return "Học kỳ của đợt đã thay đổi. Vui lòng tải lại.";
        if (campaign.Status == CampaignStatuses.Archived) return "Đợt đã lưu trữ, không thể sửa phân công.";
        if (!await CanManage(actor, campaignId)) return "Quyền quản lý đã thay đổi.";
        var error = await action(campaign);
        if (error is not null) return error;
        await db.SaveChangesAsync();
        await tx.CommitAsync();
        return null;
    }

    public Task<string?> SetQuota(string actor, ulong campaignId, string lecturer, int capacity) => Change(actor, campaignId, async campaign =>
    {
        if (capacity is < 0 or > 1000 || !await HasRole(lecturer, AppRoles.Lecturer)) return "Quota phải từ 0 đến 1000 cho giảng viên đang hoạt động.";
        if (capacity < await LoadCount(campaign.TermId, lecturer)) return "Không thể giảm quota dưới số sinh viên đang hướng dẫn trong toàn học kỳ.";
        var quota = await db.LecturerTermQuotas.SingleOrDefaultAsync(q => q.TermId == campaign.TermId && q.LecturerUserId == lecturer);
        if (quota is null) { quota = new LecturerTermQuota { TermId = campaign.TermId, LecturerUserId = lecturer }; db.Add(quota); }
        quota.Capacity = capacity;
        quota.UpdatedAt = Now;
        return null;
    });

    public Task<string?> SavePolicy(string actor, ulong campaignId, bool preferAuthor, bool requireSpecialty, int revision) => Change(actor, campaignId, async _ =>
    {
        var policy = await db.Set<SupervisionPolicy>().SingleOrDefaultAsync(p => p.CampaignId == campaignId);
        if ((policy?.Revision ?? -1) != revision) return "Chính sách đã thay đổi. Vui lòng tải lại.";
        if (policy is null) { policy = new SupervisionPolicy { CampaignId = campaignId }; db.Add(policy); }
        policy.PreferTopicAuthor = preferAuthor;
        policy.RequireSpecialtyMatch = requireSpecialty;
        policy.Revision++;
        return null;
    });

    private async Task<string?> ValidateStudent(Campaign campaign, string student)
    {
        if (!await HasRole(student, AppRoles.Student) || !await db.Users.AnyAsync(u => u.Id == student && u.MajorId == campaign.MajorId))
            return "Chỉ phân công sinh viên đang hoạt động thuộc ngành của đợt.";
        var matches = await db.TopicStudentAssignments.AsNoTracking().Include(a => a.Topic)
            .Where(a => a.CampaignId == campaign.Id && a.StudentUserId == student && a.Status == MatchStatus.Matched).ToListAsync();
        if (matches.Count > 1 || matches.Any(m => m.Topic is null || m.Topic.CampaignId != campaign.Id || m.Topic.ApprovalStatus != TopicApprovalStatuses.Approved))
            return "Kết quả ghép đề tài bị trùng hoặc không hợp lệ. Cần xử lý trước khi phân công GV.";
        return null;
    }

    private async Task<string?> CheckSpecialty(Campaign campaign, string student, string lecturer, string? reason)
    {
        var policy = await db.Set<SupervisionPolicy>().AsNoTracking().SingleOrDefaultAsync(p => p.CampaignId == campaign.Id);
        if (policy?.RequireSpecialtyMatch == false) return null;
        var topic = await db.TopicStudentAssignments.AsNoTracking().Include(a => a.Topic)
            .Where(a => a.CampaignId == campaign.Id && a.StudentUserId == student && a.Status == MatchStatus.Matched).Select(a => a.Topic).FirstOrDefaultAsync();
        if (topic is null) return null; // Preserve US-04's manual assignment before topic matching.
        var specialty = await db.Users.Where(u => u.Id == lecturer).Select(u => u.LecturerSpecialty).SingleAsync();
        return !SupervisionPlanner.SpecialtyMatches(topic.Specialty, specialty) && string.IsNullOrWhiteSpace(reason)
            ? "Chuyên môn chưa khớp hoặc chưa cập nhật. Nhập lý do để cán bộ gán thủ công." : null;
    }

    public Task<string?> Assign(string actor, ulong campaignId, string student, string lecturer, string? reason) => Change(actor, campaignId, async campaign =>
    {
        var error = await ValidateStudent(campaign, student);
        if (error is not null) return error;
        if (!await HasRole(lecturer, AppRoles.Lecturer)) return "Giảng viên không hợp lệ hoặc đã ngừng hoạt động.";
        if (reason?.Length > 1000) return "Lý do tối đa 1000 ký tự.";
        if (await Active.AnyAsync(a => a.CampaignId == campaignId && a.StudentUserId == student)) return "Sinh viên đã được phân công hoặc đang chờ duyệt ngoại lệ trong đợt.";
        error = await CheckSpecialty(campaign, student, lecturer, reason);
        if (error is not null) return error;
        var quota = await db.LecturerTermQuotas.SingleOrDefaultAsync(q => q.TermId == campaign.TermId && q.LecturerUserId == lecturer);
        if (quota is null) return "Giảng viên chưa có quota trong học kỳ.";
        var over = await LoadCount(campaign.TermId, lecturer) >= quota.Capacity;
        if (over && string.IsNullOrWhiteSpace(reason)) return "GV đã đủ quota học kỳ. Nhập lý do để gửi yêu cầu ngoại lệ chờ duyệt.";
        var assignment = new LecturerCampaignAssignment { CampaignId = campaignId, StudentUserId = student, LecturerUserId = lecturer,
            Status = over ? LecturerAssignmentStatuses.PendingException : LecturerAssignmentStatuses.Assigned, ExceptionReason = over ? reason!.Trim() : null, CreatedAt = Now };
        db.Add(assignment);
        await db.SaveChangesAsync();
        Audit(assignment, actor, null, "ASSIGN", string.IsNullOrWhiteSpace(reason) ? "Cán bộ phân công thủ công." : reason.Trim());
        return null;
    });

    public async Task<string?> Adjust(string actor, ulong assignmentId, int revision, string? lecturer, string reason, bool cancel)
    {
        var info = await db.LecturerCampaignAssignments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == assignmentId);
        if (info is null) return "Không tìm thấy phân công.";
        return await Change(actor, info.CampaignId, async campaign =>
        {
            var assignment = await db.LecturerCampaignAssignments.SingleAsync(a => a.Id == assignmentId);
            if (assignment.Revision != revision || !LecturerAssignmentStatuses.IsActive(assignment.Status)) return "Phân công đã thay đổi. Vui lòng tải lại.";
            if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 1000) return "Nhập lý do điều chỉnh từ 1 đến 1000 ký tự.";
            var previous = assignment.LecturerUserId;
            if (cancel)
            {
                assignment.Status = LecturerAssignmentStatuses.Cancelled;
                assignment.ReviewedAt = Now;
                assignment.ReviewedByUserId = actor;
            }
            else
            {
                var error = await ValidateStudent(campaign, assignment.StudentUserId);
                if (error is not null) return error;
                if (lecturer == previous) return "Hãy chọn giảng viên khác để điều chỉnh.";
                if (lecturer is null || !await HasRole(lecturer, AppRoles.Lecturer)) return "Giảng viên thay thế không hợp lệ.";
                var quota = await db.LecturerTermQuotas.SingleOrDefaultAsync(q => q.TermId == campaign.TermId && q.LecturerUserId == lecturer);
                if (quota is null) return "Giảng viên thay thế chưa có quota học kỳ.";
                var over = await LoadCount(campaign.TermId, lecturer) >= quota.Capacity;
                assignment.LecturerUserId = lecturer;
                assignment.Status = over ? LecturerAssignmentStatuses.PendingException : LecturerAssignmentStatuses.Assigned;
                assignment.ExceptionReason = over ? reason.Trim() : null;
                assignment.ReviewedAt = null;
                assignment.ReviewedByUserId = null;
            }
            assignment.Revision++;
            Audit(assignment, actor, previous, cancel ? "CANCEL" : "REASSIGN", reason.Trim());
            return null;
        });
    }

    public async Task<string?> ReviewException(string actor, ulong assignmentId, int revision, bool approve)
    {
        var info = await db.LecturerCampaignAssignments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == assignmentId);
        if (info is null) return "Không tìm thấy phân công.";
        return await Change(actor, info.CampaignId, async campaign =>
        {
            var assignment = await db.LecturerCampaignAssignments.SingleAsync(a => a.Id == assignmentId);
            if (assignment.Revision != revision || assignment.Status != LecturerAssignmentStatuses.PendingException)
                return "Ngoại lệ đã được xử lý hoặc phân công đã thay đổi.";
            if (approve)
            {
                var error = await ValidateStudent(campaign, assignment.StudentUserId);
                if (error is not null) return error;
                if (!await HasRole(assignment.LecturerUserId, AppRoles.Lecturer) || !await db.LecturerTermQuotas.AnyAsync(q => q.TermId == campaign.TermId && q.LecturerUserId == assignment.LecturerUserId))
                    return "Giảng viên không còn hoạt động hoặc chưa có quota học kỳ.";
                if (string.IsNullOrWhiteSpace(assignment.ExceptionReason)) return "Ngoại lệ chưa có lý do để duyệt.";
            }
            assignment.Status = approve ? LecturerAssignmentStatuses.ApprovedException : LecturerAssignmentStatuses.RejectedException;
            assignment.ReviewedByUserId = actor;
            assignment.ReviewedAt = Now;
            assignment.Revision++;
            Audit(assignment, actor, assignment.LecturerUserId, approve ? "APPROVE_EXCEPTION" : "REJECT_EXCEPTION", assignment.ExceptionReason ?? "Từ chối yêu cầu ngoại lệ thiếu lý do.");
            return null;
        });
    }

    public async Task<SupervisionPlan?> Preview(ulong campaignId)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.RepeatableRead);
        var input = await Load(campaignId);
        await tx.CommitAsync();
        return input is null ? null : SupervisionPlanner.Build(input);
    }

    public Task<string?> Apply(string actor, ulong campaignId, string fingerprint) => Change(actor, campaignId, async _ =>
    {
        var input = (await Load(campaignId))!;
        if (input.Fingerprint != fingerprint) return "Dữ liệu, chuyên môn hoặc tải GV đã thay đổi. Vui lòng xem lại gợi ý.";
        var plan = SupervisionPlanner.Build(input);
        if (!plan.CanApply) return plan.Errors.FirstOrDefault() ?? "Không có gợi ý hợp lệ để áp dụng.";
        var added = plan.Rows.Where(r => r.LecturerId != null).Select(r => (Row: r, Assignment: new LecturerCampaignAssignment
        { CampaignId = campaignId, StudentUserId = r.StudentId, LecturerUserId = r.LecturerId!, Status = LecturerAssignmentStatuses.Assigned, CreatedAt = Now })).ToList();
        db.AddRange(added.Select(x => x.Assignment));
        await db.SaveChangesAsync();
        foreach (var item in added) Audit(item.Assignment, actor, null, "AUTO_ASSIGN", item.Row.Reason);
        return null;
    });

    private void Audit(LecturerCampaignAssignment assignment, string actor, string? previous, string action, string reason) =>
        db.Add(new SupervisionAssignmentAudit { AssignmentId = assignment.Id, ActorId = actor, PreviousLecturerId = previous,
            LecturerId = assignment.LecturerUserId, Action = action, Reason = reason, CreatedAt = Now });

    private async Task<SupervisionInput?> Load(ulong campaignId)
    {
        var campaign = await db.Campaigns.AsNoTracking().SingleOrDefaultAsync(c => c.Id == campaignId);
        if (campaign is null) return null;
        var policy = await db.Set<SupervisionPolicy>().AsNoTracking().SingleOrDefaultAsync(p => p.CampaignId == campaignId);
        var assignments = await db.LecturerCampaignAssignments.AsNoTracking().Where(a => a.Campaign!.TermId == campaign.TermId)
            .OrderBy(a => a.Id).Select(a => new SupervisionExisting(a.Id, a.CampaignId, a.StudentUserId, a.LecturerUserId, a.Status, a.Revision)).ToListAsync();
        var teachers = await db.Users.AsNoTracking().Where(u => u.IsActive && db.UserRoles.Any(ur => ur.UserId == u.Id &&
            db.Roles.Any(r => r.Id == ur.RoleId && r.Name == AppRoles.Lecturer))).OrderBy(u => u.Id).ToListAsync();
        var quotas = await db.LecturerTermQuotas.AsNoTracking().Where(q => q.TermId == campaign.TermId).OrderBy(q => q.LecturerUserId).ToListAsync();
        var lecturers = quotas.Where(q => teachers.Any(t => t.Id == q.LecturerUserId)).Select(q =>
        {
            var teacher = teachers.Single(t => t.Id == q.LecturerUserId);
            return new SupervisionLecturer(teacher.Id, teacher.FullName, teacher.LecturerSpecialty, q.Capacity,
                assignments.Count(a => a.LecturerId == teacher.Id && LecturerAssignmentStatuses.CountsTowardQuota(a.Status)));
        }).ToList();
        var matches = await db.TopicStudentAssignments.AsNoTracking().Include(a => a.Topic).Include(a => a.StudentUser)
            .Where(a => a.CampaignId == campaignId && a.Status == MatchStatus.Matched).OrderBy(a => a.StudentUserId).ThenBy(a => a.Id).ToListAsync();
        var students = new List<SupervisionCandidate>();
        var errors = new List<string>();
        var topicLecturers = await db.TopicLecturers.AsNoTracking().Where(t => t.Topic!.CampaignId == campaignId && t.IsPrimary).OrderBy(t => t.LecturerUserId).ToListAsync();
        foreach (var match in matches)
        {
            if (match.Topic is null || match.Topic.CampaignId != campaignId || match.Topic.ApprovalStatus != TopicApprovalStatuses.Approved ||
                match.StudentUser?.MajorId != campaign.MajorId || !await HasRole(match.StudentUserId, AppRoles.Student))
            { errors.Add("Có kết quả ghép đề tài/sinh viên không hợp lệ. Cần kiểm tra trước khi gợi ý phân công."); continue; }
            students.Add(new(match.StudentUserId, match.StudentUser!.FullName, match.Topic.Id, match.Topic.Title, match.Topic.Specialty,
                match.Topic.CreatedByUserId, topicLecturers.Where(t => t.TopicId == match.TopicId).Select(t => t.LecturerUserId).ToList()));
        }
        return new(campaignId, campaign.TermId, campaign.Status, policy?.PreferTopicAuthor ?? false, policy?.RequireSpecialtyMatch ?? true,
            policy?.Revision ?? -1, students, lecturers, assignments, errors.Distinct().ToList());
    }
}
