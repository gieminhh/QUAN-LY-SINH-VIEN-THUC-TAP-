using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;

namespace InternshipManagement.Tests;

public class ReportSimilarityCheckerTests
{
    [Fact]
    public void FindExactFileMatchCounts_OnlyCountsConsentingReportsFromOtherStudents()
    {
        var reports = new[]
        {
            Report(1, "student-a", "ABC", allowComparison: true),
            Report(2, "student-b", "abc", allowComparison: true),
            Report(3, "student-b", "ABC", allowComparison: true),
            Report(4, "student-c", "different", allowComparison: true),
            Report(5, "student-d", "ABC", allowComparison: false),
            new TaiLieuThucTap
            {
                Id = 6,
                SinhVienId = "student-e",
                LoaiTaiLieu = LoaiTaiLieu.MinhChung,
                NoiDungSha256 = "ABC",
                ChoPhepDoiChieu = true
            }
        };

        var matches = ReportSimilarityChecker.FindExactFileMatchCounts(reports);

        Assert.Equal(1, matches[1]);
        Assert.Equal(1, matches[2]);
        Assert.Equal(1, matches[3]);
        Assert.DoesNotContain(5UL, matches.Keys);
        Assert.DoesNotContain(6UL, matches.Keys);
    }

    [Fact]
    public void FindExactFileMatchCounts_DoesNotIncludeUnfingerprintedReports()
    {
        var matches = ReportSimilarityChecker.FindExactFileMatchCounts(new[]
        {
            Report(1, "student-a", null, allowComparison: true)
        });

        Assert.Empty(matches);
    }

    private static TaiLieuThucTap Report(ulong id, string studentId, string? hash, bool allowComparison) =>
        new()
        {
            Id = id,
            SinhVienId = studentId,
            LoaiTaiLieu = LoaiTaiLieu.BaoCaoThucTap,
            NoiDungSha256 = hash,
            ChoPhepDoiChieu = allowComparison
        };
}
