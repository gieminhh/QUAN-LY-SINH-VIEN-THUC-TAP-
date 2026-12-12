using System.Text.Json;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.ViewModels;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
namespace InternshipManagement.Web.Services;

public class PlagiarismService(ApplicationDbContext db, IProgressReportService reports, ICopyleaksClient client,
    IOptions<CopyleaksOptions> options, ILogger<PlagiarismService> logger)
{
    public async Task<PlagiarismViewModel?> Details(string actor, ulong attachmentId)
    {
        var file = await db.ReportAttachments.AsNoTracking().FirstOrDefaultAsync(f => f.Id == attachmentId);
        if (file == null) return null;
        var report = await reports.GetReportDetailsAsync(actor, file.ReportId);
        if (report == null) return null;
        var scan = await db.PlagiarismScans.AsNoTracking().FirstOrDefaultAsync(s => s.AttachmentId == attachmentId);
        return new PlagiarismViewModel { Attachment = file, Scan = scan,
            Sources = scan == null ? [] : JsonSerializer.Deserialize<List<SimilaritySource>>(scan.SourcesJson) ?? [],
            CanScan = report.IsStudent || report.CanReview, IsConfigured = options.Value.IsConfigured, Sandbox = options.Value.Sandbox };
    }

    public async Task<(bool Success, string Message)> Start(string actor, ulong attachmentId, bool consent, CancellationToken cancellationToken)
    {
        var model = await Details(actor, attachmentId);
        if (model == null || !model.CanScan) return (false, "Bạn không có quyền gửi tệp này đi kiểm tra.");
        if (!consent) return (false, "Cần đồng ý gửi tệp sang Copyleaks để đối chiếu nguồn Internet.");
        if (!options.Value.IsConfigured) return (false, "Chưa cấu hình Copyleaks. Chưa có tệp nào được gửi.");
        var download = await reports.GetAttachmentDownloadAsync(actor, attachmentId);
        if (!download.Success) return (false, "Không tìm thấy tệp hợp lệ để kiểm tra.");
        // One immutable attachment corresponds to one provider scan ID, including retries.
        var scan = await db.PlagiarismScans.AsNoTracking().FirstOrDefaultAsync(s => s.AttachmentId == attachmentId);
        if (scan == null)
        {
            scan = new PlagiarismScan { AttachmentId = attachmentId, RequestedByUserId = actor, IsSandbox = options.Value.Sandbox };
            db.PlagiarismScans.Add(scan);
            try { await db.SaveChangesAsync(cancellationToken); }
            catch (DbUpdateException ex) when (ex.GetBaseException() is MySql.Data.MySqlClient.MySqlException { Number: 1062 })
            { db.ChangeTracker.Clear(); return (false, "Tệp đã có yêu cầu kiểm tra. Hãy tải lại kết quả."); }
            db.Entry(scan).State = EntityState.Detached;
        }
        else
        {
            if (scan.Status != "FAILED") return (false, "Tệp đã được gửi kiểm tra. Hãy tải lại trang để xem kết quả.");
            // Never silently turn a sandbox result into a live scan or vice versa.
            if (scan.IsSandbox != options.Value.Sandbox) return (false, "Chế độ quét đã thay đổi. Cần quản trị viên đối soát lần quét cũ trước.");
            var reserved = await db.PlagiarismScans.Where(s => s.Id == scan.Id && s.Status == "FAILED")
                .ExecuteUpdateAsync(p => p.SetProperty(s => s.Status, "SUBMITTING").SetProperty(s => s.ErrorMessage, (string?)null)
                    .SetProperty(s => s.UpdatedAt, DateTime.UtcNow), cancellationToken);
            if (reserved != 1) return (false, "Yêu cầu đã được xử lý đồng thời.");
        }
        try
        {
            await client.SubmitAsync(scan.Id, download.FilePath!, "attachment-" + attachmentId + Path.GetExtension(model.Attachment.OriginalFileName).ToLowerInvariant(), cancellationToken);
            await db.PlagiarismScans.Where(s => s.Id == scan.Id && s.Status == "SUBMITTING")
                .ExecuteUpdateAsync(p => p.SetProperty(s => s.Status, "QUEUED").SetProperty(s => s.UpdatedAt, DateTime.UtcNow), CancellationToken.None);
            return (true, "Đã gửi kiểm tra. Kết quả sẽ được cập nhật khi Copyleaks xử lý xong.");
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or IOException or JsonException or InvalidOperationException)
        {
            // After a network timeout a provider may still be processing the scan. Do not send a second paid request.
            var uncertain = ex is CopyleaksDeliveryException;
            var error = uncertain ? "Chưa xác nhận được việc gửi tệp. Hệ thống vẫn chờ kết quả; không tự tạo lần quét mới." :
                "Không thể gửi kiểm tra. Hãy kiểm tra cấu hình, quyền API và hạn mức dịch vụ.";
            logger.LogWarning("Copyleaks submission {ScanId} failed ({ErrorType})", scan.Id, ex.GetType().Name);
            await db.PlagiarismScans.Where(s => s.Id == scan.Id && s.Status == "SUBMITTING")
                .ExecuteUpdateAsync(p => p.SetProperty(s => s.Status, uncertain ? "AWAITING" : "FAILED")
                    .SetProperty(s => s.ErrorMessage, error).SetProperty(s => s.UpdatedAt, DateTime.UtcNow), CancellationToken.None);
            return (false, error);
        }
    }

    public static (decimal Score, List<SimilaritySource> Sources) ParseCompleted(JsonElement body)
    {
        if (!body.TryGetProperty("status", out var status) || status.GetInt32() != 0 ||
            !body.TryGetProperty("results", out var results) || !results.TryGetProperty("score", out var score) ||
            !score.TryGetProperty("aggregatedScore", out var aggregate) || !aggregate.TryGetDecimal(out var percent) || percent < 0 || percent > 100)
            throw new InvalidDataException("Kết quả tương đồng không hợp lệ.");
        var sources = new List<SimilaritySource>();
        foreach (var category in new[] { "internet", "database", "batch", "repositories" })
        {
            if (!results.TryGetProperty(category, out var items) || items.ValueKind != JsonValueKind.Array) continue;
            foreach (var item in items.EnumerateArray().Take(100))
            {
                string Text(string key, int length) => item.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String
                    ? (value.GetString() ?? "")[..Math.Min((value.GetString() ?? "").Length, length)] : "";
                var url = Text("url", 2048);
                var safeUrl = Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https" && string.IsNullOrEmpty(uri.UserInfo) ? uri.AbsoluteUri : null;
                var words = item.TryGetProperty("matchedWords", out var w) && w.TryGetInt32(out var count) ? Math.Max(0, count) : 0;
                sources.Add(new SimilaritySource(Text("title", 500), safeUrl, Text("introduction", 2000), words));
            }
        }
        return (Math.Round(percent, 2), sources);
    }

    public async Task<bool> Receive(string scanId, string status, JsonElement body)
    {
        var scan = await db.PlagiarismScans.AsNoTracking().FirstOrDefaultAsync(s => s.Id == scanId);
        if (scan == null) return false;
        if (scan.Status == "COMPLETED") return true; // Provider retries are idempotent; late errors cannot overwrite success.
        if (status == "completed")
        {
            var parsed = ParseCompleted(body);
            var serialized = JsonSerializer.Serialize(parsed.Sources);
            await db.PlagiarismScans.Where(s => s.Id == scanId && s.Status != "COMPLETED")
                .ExecuteUpdateAsync(p => p.SetProperty(s => s.Status, "COMPLETED")
                    .SetProperty(s => s.SimilarityPercent, parsed.Score).SetProperty(s => s.SourcesJson, serialized)
                    .SetProperty(s => s.ErrorMessage, (string?)null).SetProperty(s => s.UpdatedAt, DateTime.UtcNow));
        }
        else if (status == "error")
        {
            await db.PlagiarismScans.Where(s => s.Id == scanId && s.Status != "COMPLETED")
                .ExecuteUpdateAsync(p => p.SetProperty(s => s.Status, "FAILED")
                    .SetProperty(s => s.ErrorMessage, "Copyleaks không hoàn tất lần quét. Cần kiểm tra tài khoản, hạn mức hoặc định dạng tệp.")
                    .SetProperty(s => s.UpdatedAt, DateTime.UtcNow));
        }
        else return false;
        return true;
    }
}
