using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace InternshipManagement.Web.Services.Matching;

public record TopicFitCriterion(string Name, int Weight, decimal? Score, string Explanation);
public record TopicFitResult(List<TopicFitCriterion> Criteria)
{
    public int EvidenceCount => Criteria.Count(c => c.Score.HasValue);
    public decimal? Score => EvidenceCount == 0 ? null : decimal.Round(
        Criteria.Where(c => c.Score.HasValue).Sum(c => c.Score!.Value * c.Weight) /
        Criteria.Where(c => c.Score.HasValue).Sum(c => c.Weight), 1);
}

public static class TopicFitScorer
{
    public static List<string> Tags(string? text) => (text ?? "").Split([',', ';', '|', '/', '\n'], StringSplitOptions.RemoveEmptyEntries)
        .Select(s =>
        {
            var chars = s.ToLowerInvariant().Replace('đ', 'd').Normalize(NormalizationForm.FormD)
                .Where(c => CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark).ToArray();
            return Regex.Replace(new string(chars), @"[^\p{L}\p{N}#+.]+", " ").Trim();
        }).Where(s => s.Length > 0).Distinct(StringComparer.Ordinal).ToList();

    private static TopicFitCriterion Match(string name, int weight, string? profile, string? target)
    {
        var have = Tags(profile); var required = Tags(target);
        if (have.Count == 0 || required.Count == 0)
            return new(name, weight, null, "Chưa đủ dữ liệu hồ sơ hoặc đề tài; tiêu chí này chưa được tính.");
        var matched = required.Where(t => have.Any(h => (" " + h + " ").Contains(" " + t + " ", StringComparison.Ordinal))).ToList();
        return new(name, weight, decimal.Round(100m * matched.Count / required.Count, 1),
            $"Khớp {matched.Count}/{required.Count} nhãn. " + (matched.Count == 0 ? "Chưa có nhãn khớp." : "Nhãn khớp: " + string.Join(", ", matched)));
    }

    public static TopicFitResult Evaluate(string? skills, string? interests, decimal? gpa4,
        string? technologies, string? specialty, decimal? recommendedGpa4)
    {
        var gpa = gpa4 is >= 0 and <= 4 && recommendedGpa4 is > 0 and <= 4
            ? new TopicFitCriterion("GPA", 20, Math.Min(100m, decimal.Round(gpa4.Value / recommendedGpa4.Value * 100, 1)),
                $"GPA tự khai {gpa4:0.##}/4; mốc tham khảo của đề tài {recommendedGpa4:0.##}/4. Không phải điều kiện loại sinh viên.")
            : new TopicFitCriterion("GPA", 20, null, "Chưa có GPA hợp lệ hoặc đề tài chưa đặt mốc GPA tham khảo; chưa tính tiêu chí này.");
        return new([Match("Kỹ năng / công nghệ", 50, skills, technologies), Match("Lĩnh vực quan tâm", 30, interests, specialty), gpa]);
    }
}
