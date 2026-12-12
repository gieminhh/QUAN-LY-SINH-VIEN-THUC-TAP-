using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using MySql.Data.MySqlClient;
using MySql.EntityFrameworkCore.Extensions;

var connection = Environment.GetEnvironmentVariable("SPRINT4_CHECKS_MYSQL") ?? throw new Exception("Set SPRINT4_CHECKS_MYSQL to a disposable local *_test database.");
var settings = new MySqlConnectionStringBuilder(connection);
if (settings.Server != "127.0.0.1" || !settings.Database.EndsWith("_test")) throw new Exception("Tests write data: use a local disposable *_test database.");
var services = new ServiceCollection();
services.AddLogging();
services.AddDbContext<ApplicationDbContext>(o => o.UseMySQL(connection));
services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
services.AddScoped<IUserScopeService, UserScopeService>();
services.AddScoped<IWorkTaskService, WorkTaskService>();
services.AddScoped<IProgressReportService, ProgressReportService>();
services.AddScoped<CampaignRulesService>();
services.AddScoped<InternshipTrackingService>();
var storage = new TestStorage();
services.AddSingleton<IFileStorageService>(storage);
await using var provider = services.BuildServiceProvider();
await using var scope = provider.CreateAsyncScope();
var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
var reports = scope.ServiceProvider.GetRequiredService<IProgressReportService>();
var tracking = scope.ServiceProvider.GetRequiredService<InternshipTrackingService>();
var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
if (args.Contains("--prepare-http"))
{
    foreach (var name in new[] { "demo_prj36_sv", "demo_prj36_gv", "hquang123", "demo_prj36_dn", "demo_prj36_admin" })
    {
        var user = await users.FindByNameAsync(name) ?? throw new Exception("Missing HTTP fixture user");
        user.PasswordHash = users.PasswordHasher.HashPassword(user, "Sprint4@Test2026");
        user.SecurityStamp = Guid.NewGuid().ToString(); user.LockoutEnd = null; user.AccessFailedCount = 0;
    }
    await db.SaveChangesAsync();
    Console.WriteLine("HTTP credentials prepared in disposable test database only.");
    return;
}
int checks = 0;
void Check(bool condition, string label) { if (!condition) throw new Exception(label); Console.WriteLine("PASS " + label); checks++; }
var a = await db.StudentAssignments.Include(a => a.Campaign).Include(a => a.StudentProfile).Include(a => a.LecturerProfile).FirstAsync(a => a.Campaign!.Kind == CampaignKinds.Internship);
var student = a.StudentProfile!.UserId; var lecturer = a.LecturerProfile!.UserId;
var mentor = await db.CompanyMentors.FirstAsync();
a.CompanyMentorId = mentor.Id;
var company = await db.Companies.FindAsync(mentor.CompanyId); company!.Status = "APPROVED"; company.MajorId = a.Campaign!.MajorId;
foreach (var stage in new[] { "SUBMISSION", "ASSESSMENT" }) {
    var window = await db.CampaignWindows.FirstOrDefaultAsync(w => w.CampaignId == a.CampaignId && w.Stage == stage);
    if(window == null) { window = new CampaignWindow { CampaignId = a.CampaignId, Stage = stage }; db.Add(window); }
    window.OpensAt = DateTime.UtcNow.AddDays(-90); window.ClosesAt = DateTime.UtcNow.AddDays(90);
}
var outsider = new ApplicationUser { UserName = "s4_outsider", Email = "s4_outsider@example.test", FullName = "S4 outsider", IsActive = true };
Check((await users.CreateAsync(outsider, "Sprint4@Test2026")).Succeeded, "Create isolated outsider fixture");
await users.AddToRoleAsync(outsider, AppRoles.Company);
await db.SaveChangesAsync();
var start = DateTime.UtcNow.AddHours(7).Date.AddDays(-8);
var plan = new PlanForm { AssignmentId = a.Id, Title = "Kế hoạch tuần kiểm thử", StartsOn = start, DueOn = start.AddDays(6), Description = "Phân tích và triển khai", ExpectedResult = "Hoàn thành chức năng" };
Check(await tracking.SavePlan(student, plan) == null, "Student creates weekly plan on existing milestone table");
var milestone = await db.WorkMilestones.SingleAsync(m => m.Title == plan.Title);
Check(await tracking.SavePlan(student, plan) != null, "Reject overlapping weekly plan");
Check(await tracking.SavePlan(outsider.Id, plan) != null, "Outsider cannot write student plan");
Check((await tracking.Overview(lecturer)).Single(r => r.Assignment.Id == a.Id).Missing == 1, "Elapsed weekly plan with no diary is missing");
var create = new ProgressReportCreateViewModel { AssignmentId = a.Id, MilestoneId = milestone.Id, ReportType = ProgressReportTypes.InternshipDiary,
    Title = "Nhật ký kiểm thử", PeriodStart = start, PeriodEnd = start.AddDays(6), WorkDone = "Đã triển khai", SaveAsDraft = true };
var result = await reports.CreateReportAsync(student, create);
Check(result.Success, "Save diary as private draft: " + result.Message);
var id = result.ReportId!.Value;
Check(await reports.GetReportDetailsAsync(lecturer, id) == null && await reports.GetReportDetailsAsync(mentor.UserId, id) == null, "Lecturer and mentor cannot read private draft");
Check(!(await reports.GetReportListViewModelAsync(mentor.UserId, a.Id))!.Reports.Any(r => r.Id == id), "Draft excluded from mentor list");
Check((await tracking.Overview(lecturer)).Single(r => r.Assignment.Id == a.Id).Missing == 1, "Draft does not satisfy weekly diary requirement");
var edit = (await reports.GetReportEditViewModelAsync(student, id))!; edit.SaveAsDraft = false;
Check((await reports.UpdateReportAsync(student, edit)).Success, "Submit existing draft");
Check((await tracking.Overview(lecturer)).Single(r => r.Assignment.Id == a.Id).Missing == 0, "Submitted diary satisfies elapsed week coverage");
Check(await reports.GetReportDetailsAsync(outsider.Id, id) == null, "Unassigned company cannot read diary");
async Task<ReportReviewSubmitViewModel> Decision(string action) {
    db.ChangeTracker.Clear(); var report = await db.ProgressReports.AsNoTracking().SingleAsync(r => r.Id == id);
    return new ReportReviewSubmitViewModel { ReportId = id, ExpectedVersion = report.UpdatedAt.Ticks, Action = action, CommentText = "Nội dung phản hồi" };
}
Check(!(await reports.ReviewReportAsync(lecturer, await Decision(ReportReviewActions.Approve))).Success, "Lecturer approval requires assigned mentor confirmation");
Check(!(await reports.MentorReviewAsync(outsider.Id, await Decision(ReportReviewActions.Approve))).Success, "Unassigned mentor cannot confirm");
Check((await reports.MentorReviewAsync(mentor.UserId, await Decision(ReportReviewActions.RequestRevision))).Success, "Mentor requests revision");
edit = (await reports.GetReportEditViewModelAsync(student, id))!; edit.WorkDone += " bổ sung"; edit.SaveAsDraft = false;
Check((await reports.UpdateReportAsync(student, edit)).Success, "Student revises and resubmits diary");
var stale = await Decision(ReportReviewActions.Approve);
Check((await reports.MentorReviewAsync(mentor.UserId, stale)).Success, "Assigned mentor confirms diary");
Check(!(await reports.MentorReviewAsync(mentor.UserId, stale)).Success, "Reject stale concurrent mentor decision");
Check(await reports.GetReportEditViewModelAsync(student, id) == null, "Mentor-confirmed version cannot be silently edited");
Check((await reports.ReviewReportAsync(lecturer, await Decision(ReportReviewActions.Approve))).Success, "Lecturer approves confirmed diary");
Check(await reports.GetReportEditViewModelAsync(student, id) == null, "Approved diary locked");
Check((await db.ReportReviews.CountAsync(r => r.ReportId == id && r.ReviewerRole == "COMPANY")) == 2, "Mentor audit history preserved across resubmission");
var meeting = new MeetingForm { AssignmentId = a.Id, Title = "Hướng dẫn kiểm thử", StartsAt = start.AddHours(9), EndsAt = start.AddHours(10),
 Location = "Phòng 101", Agenda = "Kiểm tra tiến độ", Outcome = "Đã thống nhất", NextActions = "Hoàn thiện nhật ký" };
Check(await tracking.SaveMeeting(student, meeting) == null, "Student schedules guidance meeting");
Check(await tracking.SaveMeeting(student, meeting) != null, "Reject conflicting lecturer schedule");
var saved = await db.GuidanceMeetings.SingleAsync(m => m.Title == meeting.Title);
var update = (await tracking.Meeting(student, a.Id, saved.Id))!; update.Confirm = true;
Check(await tracking.SaveMeeting(student, update) != null, "Student cannot confirm as lecturer");
Check(await tracking.SaveMeeting(lecturer, update) == null, "Assigned lecturer confirms completed meeting");
Check(await tracking.Meeting(lecturer, a.Id, saved.Id) == null, "Confirmed meeting locked");
Check((await tracking.Details(mentor.UserId, a.Id))!.Meetings.Count == 0, "Mentor cannot read private SV-GV guidance notes");
Check(await tracking.Details(outsider.Id, a.Id) == null, "Outsider cannot read tracking details");
var future = new WorkMilestone { IsWeeklyPlan = true, StartsOn = DateTime.Today.AddDays(2), DueOn = DateTime.Today.AddDays(8) };
Check(!InternshipTrackingService.IsMissing(future, [], DateTime.Today), "Future week never flagged missing");
var daily = Enumerable.Range(0,7).Select(i => new ProgressReport { ReportType = ProgressReportTypes.InternshipDiary, PeriodStart = start.AddDays(i), PeriodEnd = start.AddDays(i) }).ToList();
Check(!InternshipTrackingService.IsMissing(milestone, daily, start.AddDays(8)), "Daily diaries collectively cover a planned week");
daily.RemoveAt(daily.FindIndex(r => r.PeriodStart.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)));
Check(InternshipTrackingService.IsMissing(milestone, daily, start.AddDays(8)), "Incomplete daily coverage remains missing");
a = await db.StudentAssignments.Include(x => x.Campaign).SingleAsync(x => x.Id == a.Id); a.Campaign!.Status = CampaignStatuses.Closed; await db.SaveChangesAsync();
Check(await tracking.SavePlan(student, plan) != null, "Closed campaign rejects plan writes");
Check(!(await reports.CreateReportAsync(student, create)).Success, "Closed campaign rejects diary writes");
Console.WriteLine($"{checks} Sprint 4 checks passed.");
Directory.Delete(storage.Root, true);
sealed class TestStorage : IFileStorageService {
 public string Root { get; } = Directory.CreateTempSubdirectory("s4-files-").FullName;
 public string GetFullPath(string key) => Path.Combine(Root,key);
 public bool FileExists(string key) => File.Exists(GetFullPath(key));
 public bool DeleteFile(string key) { File.Delete(GetFullPath(key)); return true; }
 public Task<(bool Success,string? StorageKey,string? ErrorMessage)> SaveFileAsync(IFormFile file,string folder) => throw new NotSupportedException();
}
