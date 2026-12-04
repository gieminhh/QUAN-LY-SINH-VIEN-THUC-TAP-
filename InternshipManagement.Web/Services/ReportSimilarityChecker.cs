using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.Services;

public static class ReportSimilarityChecker
{
    public static IReadOnlyDictionary<ulong, int> FindExactFileMatchCounts(
        IEnumerable<TaiLieuThucTap> reports)
    {
        var comparableReports = reports
            .Where(report => report.LoaiTaiLieu == LoaiTaiLieu.BaoCaoThucTap
                && report.ChoPhepDoiChieu
                && !string.IsNullOrEmpty(report.NoiDungSha256))
            .ToList();

        var studentsByHash = comparableReports
            .GroupBy(report => report.NoiDungSha256!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(
                group => group.Key,
                group => group.Select(report => report.SinhVienId).ToHashSet(StringComparer.Ordinal),
                StringComparer.OrdinalIgnoreCase);

        return comparableReports.ToDictionary(
            report => report.Id,
            report => studentsByHash[report.NoiDungSha256!]
                .Count(studentId => studentId != report.SinhVienId));
    }
}
