using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.Services.Matching;

public record SupervisionCandidate(string StudentId, string StudentName, ulong TopicId, string TopicTitle,
    string? Specialty, string AuthorId, List<string> PrimaryLecturerIds);
public record SupervisionLecturer(string Id, string Name, string? Specialty, int Capacity, int Load);
public record SupervisionExisting(ulong Id, ulong CampaignId, string StudentId, string LecturerId, string Status, int Revision);
public record SupervisionInput(ulong CampaignId, ulong TermId, string CampaignStatus, bool PreferAuthor, bool RequireSpecialty,
    int PolicyRevision, List<SupervisionCandidate> Students, List<SupervisionLecturer> Lecturers, List<SupervisionExisting> Existing,
    List<string> SourceErrors)
{
    public string Fingerprint => Convert.ToHexString(SHA256.HashData(JsonSerializer.SerializeToUtf8Bytes(this,
        new JsonSerializerOptions { IgnoreReadOnlyProperties = true })));
}
public record SupervisionProposal(string StudentId, string StudentName, string TopicTitle, string? LecturerId, string? LecturerName, string Reason);
public record SupervisionPlan(SupervisionInput Input, List<SupervisionProposal> Rows, List<string> Errors)
{
    public bool CanApply => Input.CampaignStatus != CampaignStatuses.Archived && Errors.Count == 0 && Rows.Any(r => r.LecturerId != null);
}

public static class SupervisionPlanner
{
    // Explicit text tags, not semantic/AI classification. Avoid substring matches such as AI in Blockchain.
    public static bool SpecialtyMatches(string? topic, string? lecturer)
    {
        static string Normalize(string value)
        {
            var chars = value.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray();
            return Regex.Replace(new string(chars), @"[^\p{L}\p{N}]+", " ").Trim();
        }
        static string[] Tags(string? value) => (value ?? "").Split([',', ';', '|', '/', '\n'], StringSplitOptions.RemoveEmptyEntries)
            .Select(Normalize).Where(s => s.Length > 0).ToArray();
        return Tags(topic).Any(t => Tags(lecturer).Any(l => (" " + l + " ").Contains(" " + t + " ", StringComparison.Ordinal)));
    }

    public static SupervisionPlan Build(SupervisionInput input)
    {
        var errors = new List<string>(input.SourceErrors);
        if (input.Students.GroupBy(s => s.StudentId).Any(g => g.Count() > 1))
            errors.Add("Có sinh viên được ghép nhiều đề tài. Cần xử lý trước khi phân công tự động.");
        if (input.Existing.Where(a => a.CampaignId == input.CampaignId && LecturerAssignmentStatuses.IsActive(a.Status))
            .GroupBy(a => a.StudentId).Any(g => g.Count() > 1))
            errors.Add("Có phân công trùng sinh viên trong đợt. Cần xử lý trước.");
        var loads = input.Lecturers.ToDictionary(l => l.Id, l => l.Load);
        var rows = new List<SupervisionProposal>();
        foreach (var student in input.Students.OrderBy(s => s.StudentId, StringComparer.Ordinal))
        {
            if (input.Existing.Any(a => a.CampaignId == input.CampaignId && a.StudentId == student.StudentId && LecturerAssignmentStatuses.IsActive(a.Status)))
            {
                rows.Add(new(student.StudentId, student.StudentName, student.TopicTitle, null, null, "Giữ phân công / yêu cầu ngoại lệ hiện có."));
                continue;
            }
            if (student.PrimaryLecturerIds.Distinct().Count() > 1)
            {
                rows.Add(new(student.StudentId, student.StudentName, student.TopicTitle, null, null, "Đề tài có nhiều GV chính. Cán bộ cần kiểm tra và gán thủ công."));
                continue;
            }
            var choices = input.Lecturers.Where(l => loads[l.Id] < l.Capacity &&
                (!input.RequireSpecialty || SpecialtyMatches(student.Specialty, l.Specialty)))
                .OrderBy(l => input.PreferAuthor && l.Id == student.AuthorId ? 0 : student.PrimaryLecturerIds.Contains(l.Id) ? 1 : 2)
                .ThenBy(l => l.Capacity == 0 ? 1m : (decimal)loads[l.Id] / l.Capacity)
                .ThenBy(l => l.Id, StringComparer.Ordinal).ToList();
            var selected = choices.FirstOrDefault();
            if (selected is null)
            {
                rows.Add(new(student.StudentId, student.StudentName, student.TopicTitle, null, null,
                    "Không có GV đáp ứng chuyên môn và quota còn trống. Cần cán bộ xử lý."));
                continue;
            }
            loads[selected.Id]++;
            var reason = input.PreferAuthor && selected.Id == student.AuthorId ? "Ưu tiên GV đăng đề tài theo chính sách." :
                student.PrimaryLecturerIds.Contains(selected.Id) ? "GV chính của đề tài, còn quota." : "GV phù hợp chuyên môn, còn quota và tải thấp hơn.";
            if (!input.RequireSpecialty && !SpecialtyMatches(student.Specialty, selected.Specialty))
                reason += " Chính sách cho phép chưa khớp chuyên môn; cán bộ cần kiểm tra.";
            rows.Add(new(student.StudentId, student.StudentName, student.TopicTitle, selected.Id, selected.Name, reason));
        }
        return new(input, rows, errors);
    }
}
