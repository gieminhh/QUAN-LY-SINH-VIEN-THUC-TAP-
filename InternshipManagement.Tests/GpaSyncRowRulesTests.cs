using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;

namespace InternshipManagement.Tests;

public sealed class GpaSyncRowRulesTests
{
    [Fact]
    public void Validate_skips_student_code_not_found()
    {
        var result = GpaSyncRowRules.Validate("STU-1", "3.5", false, Array.Empty<ApplicationUser>());

        Assert.Equal("mã không tồn tại trong hệ thống", result.Error);
    }

    [Fact]
    public void Validate_skips_duplicate_student_code()
    {
        var students = new[] { new ApplicationUser { StudentCode = "STU-1" } };

        var result = GpaSyncRowRules.Validate(" stu-1 ", "3.5", true, students);

        Assert.Equal("mã trùng trong file", result.Error);
    }

    [Fact]
    public void Validate_skips_malformed_gpa()
    {
        var students = new[] { new ApplicationUser { StudentCode = "STU-1" } };

        var result = GpaSyncRowRules.Validate("STU-1", "not-a-number", false, students);

        Assert.Equal("GPA không phải số hoặc ngoài 0-4 (thang 4)", result.Error);
    }

    [Fact]
    public void Validate_does_not_overwrite_gpa_from_another_source()
    {
        var students = new[]
        {
            new ApplicationUser { StudentCode = "STU-1", Gpa = 3.2m, GpaSource = "Manual" }
        };

        var result = GpaSyncRowRules.Validate("STU-1", "3.5", false, students);

        Assert.Equal("không rõ nguồn, không ghi đè", result.Error);
    }
}
