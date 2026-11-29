using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services.Matching;

namespace InternshipManagement.Tests;

public class SupervisionPlannerTests
{
    private static SupervisionInput Input() => new(1, 1, CampaignStatuses.Closed, true, true, 0,
        [new("s1", "An", 1, "Đề tài AI", "Trí tuệ nhân tạo", "l1", [])],
        [new("l1", "GV tác giả", "Trí tuệ nhân tạo", 2, 1), new("l2", "GV khác", "Trí tuệ nhân tạo", 2, 0)], [], []);

    [Theory]
    [InlineData("Trí tuệ nhân tạo", "Cơ sở dữ liệu; tri tue nhan tao", true)]
    [InlineData("AI", "AI, Data science", true)]
    [InlineData("AI", "Blockchain", false)]
    [InlineData("AI", "", false)]
    [InlineData(null, "AI", false)]
    public void ComparesExplicitSpecialtyTagsWithoutAccidentalSubstrings(string? topic, string? lecturer, bool expected)
        => Assert.Equal(expected, SupervisionPlanner.SpecialtyMatches(topic, lecturer));

    [Fact]
    public void PolicyCanPreferEligibleTopicAuthor()
    {
        Assert.Equal("l1", SupervisionPlanner.Build(Input()).Rows.Single().LecturerId);
        Assert.Equal("l2", SupervisionPlanner.Build(Input() with { PreferAuthor = false }).Rows.Single().LecturerId);
    }

    [Fact]
    public void FullAuthorFallsBackToEligibleLecturerWithoutExceedingCapacity()
    {
        var input = Input(); input.Lecturers[0] = input.Lecturers[0] with { Load = 2 };
        Assert.Equal("l2", SupervisionPlanner.Build(input).Rows.Single().LecturerId);
        input.Lecturers[1] = input.Lecturers[1] with { Capacity = 0 };
        Assert.Null(SupervisionPlanner.Build(input).Rows.Single().LecturerId);
    }

    [Fact]
    public void MultipleStudentsReserveRemainingCapacityWithinBatch()
    {
        var input = Input(); input.Students.Add(input.Students[0] with { StudentId = "s2" });
        input.Students.Add(input.Students[0] with { StudentId = "s3" });
        input.Students.Add(input.Students[0] with { StudentId = "s4" });
        var result = SupervisionPlanner.Build(input);
        Assert.Single(result.Rows, r => r.LecturerId == "l1");
        Assert.Equal(2, result.Rows.Count(r => r.LecturerId == "l2"));
        Assert.Single(result.Rows, r => r.LecturerId is null);
    }

    [Fact]
    public void SpecialtyPolicyRequiresDataAndAllowsExplicitOptOut()
    {
        var input = Input(); input.Students[0] = input.Students[0] with { Specialty = "Bảo mật" };
        Assert.False(SupervisionPlanner.Build(input).CanApply);
        var result = SupervisionPlanner.Build(input with { RequireSpecialty = false });
        Assert.True(result.CanApply);
        Assert.Contains("chưa khớp", result.Rows.Single().Reason);
    }

    [Fact]
    public void PrimaryLecturerIsPreferredButConflictingPrimariesNeedManualReview()
    {
        var input = Input() with { PreferAuthor = false };
        input.Students[0] = input.Students[0] with { PrimaryLecturerIds = ["l1"] };
        Assert.Equal("l1", SupervisionPlanner.Build(input).Rows.Single().LecturerId);
        input.Students[0] = input.Students[0] with { PrimaryLecturerIds = ["l1", "l2"] };
        Assert.Null(SupervisionPlanner.Build(input).Rows.Single().LecturerId);
    }

    [Theory]
    [InlineData(LecturerAssignmentStatuses.Assigned)]
    [InlineData(LecturerAssignmentStatuses.PendingException)]
    [InlineData(LecturerAssignmentStatuses.ApprovedException)]
    public void KeepsExistingActiveOrPendingAssignments(string status)
    {
        var input = Input() with { Existing = [new(1, 1, "s1", "l2", status, 0)] };
        Assert.False(SupervisionPlanner.Build(input).CanApply);
        Assert.Null(SupervisionPlanner.Build(input).Rows.Single().LecturerId);
    }

    [Fact]
    public void CancelledAndRejectedHistoryDoNotBlockNewAssignment()
    {
        Assert.True(SupervisionPlanner.Build(Input() with { Existing = [new(1, 1, "s1", "l2", LecturerAssignmentStatuses.Cancelled, 1)] }).CanApply);
        Assert.True(SupervisionPlanner.Build(Input() with { Existing = [new(1, 1, "s1", "l2", LecturerAssignmentStatuses.RejectedException, 1)] }).CanApply);
    }

    [Fact]
    public void DuplicateMatchesOrAssignmentsBlockAutomaticApply()
    {
        var input = Input(); input.Students.Add(input.Students[0]);
        Assert.False(SupervisionPlanner.Build(input).CanApply);
        Assert.False(SupervisionPlanner.Build(Input() with { Existing = [new(1, 1, "s1", "l1", LecturerAssignmentStatuses.Assigned, 0), new(2, 1, "s1", "l2", LecturerAssignmentStatuses.PendingException, 0)] }).CanApply);
    }

    [Fact]
    public void ArchivedCampaignAndSourceErrorsCannotBeApplied()
    {
        Assert.False(SupervisionPlanner.Build(Input() with { CampaignStatus = CampaignStatuses.Archived }).CanApply);
        Assert.False(SupervisionPlanner.Build(Input() with { SourceErrors = ["Invalid match"] }).CanApply);
    }

    [Fact]
    public void FingerprintDetectsQuotaPolicyAndAssignmentChanges()
    {
        var input = Input();
        Assert.NotEqual(input.Fingerprint, (input with { Lecturers = [] }).Fingerprint);
        Assert.NotEqual(input.Fingerprint, (input with { PreferAuthor = false }).Fingerprint);
        Assert.NotEqual(input.Fingerprint, (input with { Existing = [new(1, 1, "s1", "l1", LecturerAssignmentStatuses.Assigned, 1)] }).Fingerprint);
        var first = SupervisionPlanner.Build(input);
        Assert.Equal(first.Rows, SupervisionPlanner.Build(input).Rows);
        Assert.Equal(1, input.Lecturers[0].Load);
    }
}
