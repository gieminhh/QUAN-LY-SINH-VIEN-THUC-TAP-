using System.Data;
using System.Security.Cryptography;
using System.Text.Json;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using MySql.Data.MySqlClient;

namespace InternshipManagement.Web.Services;

public sealed record SimilarityAction(bool Success, string Message, ulong? ReportId = null);

public sealed class ReportSimilarityService(ApplicationDbContext db, IUserScopeService scopes, ICopyleaksClient client,
    IOptions<CopyleaksOptions> options, TimeProvider clock, ILogger<ReportSimilarityService> logger)
{
    private DateTime Now => clock.GetUtcNow().UtcDateTime;
    private Task<bool> HasRole(string actor, string role) => db.Users.AnyAsync(u => u.Id == actor && u.IsActive &&
        db.UserRoles.Any(ur => ur.UserId == actor && db.Roles.Any(r => r.Id == ur.RoleId && r.Name == role)));
    private IQueryable<LecturerCampaignAssignment> SupervisedBy(string actor) => db.LecturerCampaignAssignments.Where(a =>
        a.LecturerUserId == actor && (a.Status == LecturerAssignmentStatuses.Assigned || a.Status == LecturerAssignmentStatuses.ApprovedException));

    public async Task<IQueryable<SimilarityReport>> VisibleTo(string actor)
    {
        var query = db.Set<SimilarityReport>().AsNoTracking();
        if (!await db.Users.AnyAsync(u => u.Id == actor && u.IsActive)) return query.Where(_ => false);
        var admin = await HasRole(actor, AppRoles.Admin);
        var manager = await HasRole(actor, AppRoles.TrainingManager) || await HasRole(actor, AppRoles.FacultyManager);
        var campaigns = db.Campaigns.AsNoTracking().Where(_ => false);
        if (admin) campaigns = db.Campaigns.AsNoTracking();
        else if (manager)
        {
            // A scope left behind after a role is removed must not grant access through another role.
            var currentScopes = db.UserRoleScopes.Where(s => s.UserId == actor && s.Role != null &&
                (s.Role.Name == AppRoles.TrainingManager || s.Role.Name == AppRoles.FacultyManager) &&
                db.UserRoles.Any(ur => ur.UserId == actor && ur.RoleId == s.RoleId));
            campaigns = (await scopes.FilterReviewableCampaignsAsync(actor, db.Campaigns.AsNoTracking())).Where(c => currentScopes.Any(s =>
                s.ScopeType == ScopeTypes.Global || (s.ScopeType == ScopeTypes.Campaign && s.CampaignId == c.Id) ||
                (s.ScopeType == ScopeTypes.Major && s.MajorId == c.MajorId) ||
                (s.ScopeType == ScopeTypes.Faculty && c.Major != null && s.FacultyId == c.Major.FacultyId)));
        }
        var lecturer = await HasRole(actor, AppRoles.Lecturer);
        var supervised = SupervisedBy(actor);
        return query.Where(r => r.OwnerId == actor || campaigns.Any(c => c.Id == r.CampaignId) ||
            (lecturer && supervised.Any(a => a.CampaignId == r.CampaignId && a.StudentUserId == r.OwnerId)));
    }

    public async Task<IQueryable<Campaign>> UploadCampaigns(string actor)
    {
        if (!await HasRole(actor, AppRoles.Student)) return db.Campaigns.Where(_ => false);
        var major = await db.Users.Where(u => u.Id == actor).Select(u => u.MajorId).SingleAsync();
        return db.Campaigns.AsNoTracking().Where(c => c.MajorId == major && c.Status != CampaignStatuses.Draft && c.Status != CampaignStatuses.Archived &&
            (db.CampaignParticipants.Any(p => p.CampaignId == c.Id && p.StudentId == actor) ||
             db.TopicStudentAssignments.Any(a => a.CampaignId == c.Id && a.StudentUserId == actor && a.Status == MatchStatus.Matched) ||
             db.InternshipRegistrations.Any(r => r.CampaignId == c.Id && r.StudentUserId == actor && r.ApprovalStatus == InternshipRegistrationStatuses.Approved)));
    }

    public async Task<ReportSimilarityDetails?> Details(string actor, ulong id)
    {
        var report = await (await VisibleTo(actor)).Include(r => r.Scan).Include(r => r.Campaign).Include(r => r.Owner)
            .Include(r => r.PermissionHistory.OrderByDescending(p => p.Id).Take(20)).SingleOrDefaultAsync(r => r.Id == id);
        if (report is null) return null;
        return new ReportSimilarityDetails { Report = report, IsOwner = report.OwnerId == actor,
            CanScan = report.AllowExternalScan && (report.OwnerId != actor || await HasRole(actor, AppRoles.Student)),
            IsConfigured = options.Value.IsConfigured, IsSandbox = options.Value.Sandbox,
            Sources = report.Scan is null ? [] : JsonSerializer.Deserialize<List<InternetSimilaritySource>>(report.Scan.SourcesJson) ?? [] };
    }

    public async Task<SimilarityAction> Upload(string actor, SimilarityUploadForm form, CancellationToken cancellationToken = default)
    {
        if (!await (await UploadCampaigns(actor)).AnyAsync(c => c.Id == form.CampaignId)) return new(false, "Bạn chưa có quyền nộp báo cáo trong đợt này.");
        if (!form.HasDocumentRights) return new(false, "Cần xác nhận quyền cung cấp và xử lý tài liệu.");
        if (string.IsNullOrWhiteSpace(form.Title) || form.Title.Trim().Length > 250) return new(false, "Tên báo cáo phải từ 1 đến 250 ký tự.");
        if (form.File is null || form.File.Length is <= 0 or > 15 * 1024 * 1024) return new(false, "Chọn tệp PDF hoặc DOCX không rỗng, tối đa 15 MB.");
        byte[] bytes;
        string name, contentType;
        try
        {
            await using var input = form.File.OpenReadStream();
            using var memory = new MemoryStream();
            var buffer = new byte[81920];
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
            {
                if (memory.Length + read > 15 * 1024 * 1024) return new(false, "Tệp vượt quá giới hạn 15 MB.");
                memory.Write(buffer, 0, read);
            }
            if (memory.Length != form.File.Length) return new(false, "Tệp tải lên không đầy đủ.");
            bytes = memory.ToArray();
            memory.Position = 0;
            (name, contentType) = SimilarityReportFiles.Validate(new FormFile(memory, 0, bytes.Length, "File", form.File.FileName));
        }
        catch (Exception ex) when (ex is InvalidDataException or IOException or System.Xml.XmlException or NotSupportedException)
        { return new(false, "Tệp không hợp lệ. Chỉ nhận PDF hoặc DOCX đúng định dạng."); }
        var report = new SimilarityReport { OwnerId = actor, CampaignId = form.CampaignId, Title = form.Title.Trim(), FileName = name,
            ContentType = contentType, Sha256 = Convert.ToHexStringLower(SHA256.HashData(bytes)), SizeBytes = bytes.Length,
            UploadedAt = Now, AllowExternalScan = form.AllowExternalScan, Content = new SimilarityReportContent { Data = bytes } };
        report.PermissionHistory.Add(new SimilarityPermissionAudit { ActorId = actor, Allowed = form.AllowExternalScan, Revision = 0, CreatedAt = Now });
        db.Add(report);
        try { await db.SaveChangesAsync(cancellationToken); }
        catch (DbUpdateException ex) when (ex.InnerException is MySqlException { Number: 1062 })
        { return new(false, "Tệp này đã có trong báo cáo của bạn ở đợt này. Mở báo cáo đã tải lên để kiểm tra."); }
        return new(true, "Đã lưu báo cáo riêng tư. Chưa gửi tài liệu sang Copyleaks.", report.Id);
    }

    public async Task<SimilarityAction> SetPermission(string actor, ulong id, int revision, bool allow)
    {
        if (!await db.Users.AnyAsync(u => u.Id == actor && u.IsActive)) return new(false, "Tài khoản không hợp lệ.");
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted);
        var report = (await db.Set<SimilarityReport>().FromSqlInterpolated($"SELECT * FROM similarity_reports WHERE Id = {id} FOR UPDATE").ToListAsync()).SingleOrDefault();
        if (report is null || report.OwnerId != actor) return new(false, "Chỉ chủ tài liệu được cấp hoặc thu hồi quyền gửi ra ngoài.");
        if (report.PermissionRevision != revision) return new(false, "Quyền đã thay đổi. Vui lòng tải lại trang.");
        report.AllowExternalScan = allow;
        report.PermissionRevision++;
        report.PermissionHistory.Add(new SimilarityPermissionAudit { ActorId = actor, Allowed = allow, Revision = report.PermissionRevision, CreatedAt = Now });
        await db.SaveChangesAsync();
        await transaction.CommitAsync();
        return new(true, allow ? "Đã cấp quyền gửi kiểm tra." : "Đã thu hồi quyền cho các lần gửi mới. Lần đang xử lý hoặc đã gửi không được thu hồi tại Copyleaks bằng thao tác này.", id);
    }

    public async Task<SimilarityAction> Start(string actor, ulong id, bool consent, CancellationToken cancellationToken = default)
    {
        if (!consent) return new(false, "Cần đồng ý gửi toàn bộ tệp sang Copyleaks để đối chiếu nguồn Internet.");
        if (!options.Value.IsConfigured) return new(false, "Copyleaks chưa được cấu hình; tài liệu chưa được gửi ra ngoài.");
        ReportSimilarityScan scan;
        byte[] bytes;
        string extension;
        await using (var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellationToken))
        {
            // Permission changes and concurrent send buttons serialize on this immutable report.
            var report = (await db.Set<SimilarityReport>().FromSqlInterpolated($"SELECT * FROM similarity_reports WHERE Id = {id} FOR UPDATE").ToListAsync(cancellationToken)).SingleOrDefault();
            if (report is null || !await (await VisibleTo(actor)).AnyAsync(r => r.Id == id) || !report.AllowExternalScan ||
                (report.OwnerId == actor && !await HasRole(actor, AppRoles.Student))) return new(false, "Bạn không có quyền gửi tài liệu này ra ngoài hoặc chủ tài liệu chưa cấp quyền.");
            var existing = await db.Set<ReportSimilarityScan>().SingleOrDefaultAsync(s => s.ReportId == id, cancellationToken);
            if (existing is not null && existing.Status != SimilarityScanStatuses.Failed) return new(false, "Tài liệu đã có yêu cầu kiểm tra. Hãy tải lại kết quả; không tạo thêm lần quét.");
            if (existing is not null && existing.IsSandbox != options.Value.Sandbox) return new(false, "Chế độ quét đã thay đổi. Cần quản trị viên đối soát mã quét cũ trước.");
            var content = await db.Set<SimilarityReportContent>().SingleOrDefaultAsync(c => c.ReportId == id, cancellationToken);
            if (content is null || content.Data.LongLength != report.SizeBytes || Convert.ToHexStringLower(SHA256.HashData(content.Data)) != report.Sha256)
                return new(false, "Nội dung tài liệu không còn khớp bản đã tải lên; cần quản trị viên kiểm tra.");
            bytes = content.Data;
            extension = Path.GetExtension(report.FileName).ToLowerInvariant();
            scan = existing ?? new ReportSimilarityScan { ReportId = id, CreatedAt = Now, IsSandbox = options.Value.Sandbox };
            if (existing is null) db.Add(scan);
            scan.RequestedById = actor;
            scan.OwnerPermissionRevision = report.PermissionRevision;
            scan.Status = SimilarityScanStatuses.Submitting;
            scan.UpdatedAt = Now;
            scan.ErrorMessage = null;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            db.Entry(scan).State = EntityState.Detached;
        }
        try
        {
            await client.SubmitAsync(scan.Id, bytes, extension, cancellationToken);
            await db.Set<ReportSimilarityScan>().Where(s => s.Id == scan.Id && s.Status == SimilarityScanStatuses.Submitting)
                .ExecuteUpdateAsync(p => p.SetProperty(s => s.Status, SimilarityScanStatuses.Queued).SetProperty(s => s.UpdatedAt, Now), CancellationToken.None);
            return new(true, "Đã gửi yêu cầu kiểm tra. Kết quả sẽ cập nhật khi Copyleaks xử lý xong.", id);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or InvalidDataException or IOException or JsonException or InvalidOperationException)
        {
            var uncertain = ex is CopyleaksDeliveryException;
            var message = uncertain ? "Chưa xác nhận được việc gửi tệp. Hệ thống chờ kết quả hoặc đối soát; không tự gửi thêm lần quét." :
                "Chưa gửi được yêu cầu. Kiểm tra cấu hình, quyền API và hạn mức dịch vụ trước khi thử lại cùng mã quét.";
            logger.LogWarning("Copyleaks submission {ScanId} failed ({ErrorType})", scan.Id, ex.GetType().Name);
            await db.Set<ReportSimilarityScan>().Where(s => s.Id == scan.Id && s.Status == SimilarityScanStatuses.Submitting)
                .ExecuteUpdateAsync(p => p.SetProperty(s => s.Status, uncertain ? SimilarityScanStatuses.Awaiting : SimilarityScanStatuses.Failed)
                    .SetProperty(s => s.ErrorMessage, message).SetProperty(s => s.UpdatedAt, Now), CancellationToken.None);
            return new(false, message, id);
        }
    }

    public static (decimal Score, List<InternetSimilaritySource> Sources) ParseCompleted(JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object || !body.TryGetProperty("status", out var status) || status.ValueKind != JsonValueKind.Number ||
            !status.TryGetInt32(out var code) || code != 0 || !body.TryGetProperty("results", out var results) || results.ValueKind != JsonValueKind.Object ||
            !results.TryGetProperty("score", out var score) || score.ValueKind != JsonValueKind.Object || !score.TryGetProperty("aggregatedScore", out var aggregate) ||
            aggregate.ValueKind != JsonValueKind.Number || !aggregate.TryGetDecimal(out var percent) || percent < 0 || percent > 100)
            throw new InvalidDataException("Kết quả tương đồng không hợp lệ.");
        var sources = new List<InternetSimilaritySource>();
        if (results.TryGetProperty("internet", out var items) && items.ValueKind == JsonValueKind.Array)
            foreach (var item in items.EnumerateArray().Take(100))
            {
                if (item.ValueKind != JsonValueKind.Object) continue;
                string Text(string key, int length) => item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
                    ? (value.GetString() ?? "")[..Math.Min(value.GetString()!.Length, length)] : "";
                var url = Text("url", 2048);
                var safeUrl = Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && string.IsNullOrEmpty(uri.UserInfo) ? uri.AbsoluteUri : null;
                var words = item.TryGetProperty("matchedWords", out var w) && w.ValueKind == JsonValueKind.Number && w.TryGetInt32(out var count) ? Math.Max(0, count) : 0;
                sources.Add(new(Text("title", 500), safeUrl, Text("introduction", 2000), words));
            }
        return (Math.Round(percent, 2), sources);
    }

    public async Task<bool> Receive(string scanId, string status, JsonElement body)
    {
        if (body.ValueKind != JsonValueKind.Object) throw new InvalidDataException("Callback không hợp lệ.");
        if (body.TryGetProperty("scannedDocument", out var document) && (document.ValueKind != JsonValueKind.Object ||
            !document.TryGetProperty("scanId", out var bodyId) || bodyId.ValueKind != JsonValueKind.String || bodyId.GetString() != scanId))
            throw new InvalidDataException("Callback không khớp mã quét.");
        if (!await db.Set<ReportSimilarityScan>().AnyAsync(s => s.Id == scanId)) return false;
        if (status == "completed")
        {
            if (!body.TryGetProperty("scannedDocument", out _)) throw new InvalidDataException("Callback thiếu mã quét.");
            var parsed = ParseCompleted(body);
            var sources = JsonSerializer.Serialize(parsed.Sources);
            await db.Set<ReportSimilarityScan>().Where(s => s.Id == scanId && s.Status != SimilarityScanStatuses.Completed)
                .ExecuteUpdateAsync(p => p.SetProperty(s => s.Status, SimilarityScanStatuses.Completed).SetProperty(s => s.SimilarityPercent, parsed.Score)
                    .SetProperty(s => s.SourcesJson, sources).SetProperty(s => s.ErrorMessage, (string?)null).SetProperty(s => s.UpdatedAt, Now));
        }
        else if (status == "error")
        {
            if (!body.TryGetProperty("status", out var code) || code.ValueKind != JsonValueKind.Number || !code.TryGetInt32(out var value) || value != 1)
                throw new InvalidDataException("Callback lỗi không hợp lệ.");
            await db.Set<ReportSimilarityScan>().Where(s => s.Id == scanId && s.Status != SimilarityScanStatuses.Completed)
                .ExecuteUpdateAsync(p => p.SetProperty(s => s.Status, SimilarityScanStatuses.ProviderError)
                    .SetProperty(s => s.ErrorMessage, "Copyleaks không hoàn tất lần quét. Cần quản trị viên kiểm tra mã quét, tài khoản và hạn mức; không tự tạo lần quét mới.")
                    .SetProperty(s => s.UpdatedAt, Now));
        }
        else return false;
        return true;
    }
}
