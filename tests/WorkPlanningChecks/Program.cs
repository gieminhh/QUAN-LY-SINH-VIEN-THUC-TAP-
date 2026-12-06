using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using MySql.EntityFrameworkCore.Extensions;

var connection = Environment.GetEnvironmentVariable("WORK_PLANNING_TEST_MYSQL") ?? throw new Exception("Set WORK_PLANNING_TEST_MYSQL.");
var settings = new MySqlConnectionStringBuilder(connection);
if (settings.Server != "127.0.0.1" || settings.Port != 33338 || settings.Database != "issue38_tests") throw new Exception("Only disposable 127.0.0.1:33338/issue38_tests is supported.");
var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseMySQL(connection));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddScoped<IUserScopeService, UserScopeService>();
builder.Services.AddScoped<SupervisionService>();
builder.Services.AddScoped<WorkPlanningService>();
builder.Services.AddSingleton<TimeProvider>(new FixedClock());
await using var app = builder.Build();
async Task<T> Db<T>(Func<ApplicationDbContext, Task<T>> action) { await using var scope = app.Services.CreateAsyncScope(); return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()); }
async Task<T> Call<T>(Func<WorkPlanningService, Task<T>> action) { await using var scope = app.Services.CreateAsyncScope(); return await action(scope.ServiceProvider.GetRequiredService<WorkPlanningService>()); }
var passed = 0;
void Check(bool ok, string message) { if (!ok) throw new Exception("FAIL " + message); passed++; Console.WriteLine("PASS " + message); }
const string s1 = "test38-s1", s2 = "test38-s2", s3 = "test38-s3", s4 = "test38-s4", gv = "test38-gv", other = "test38-other", manager = "test38-manager", outsider = "test38-outsider";
if (args.Contains("--prepare"))
{
    await Db(async db => { await db.Database.EnsureCreatedAsync(); return true; });
    await DbInitializer.SeedAsync(app.Services);
    await using var scope = app.Services.CreateAsyncScope(); var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var major = await db.Majors.OrderBy(m => m.Id).FirstAsync(); var term = await db.Terms.OrderBy(t => t.Id).FirstAsync();
    foreach (var (userId, role) in new[] { (s1, AppRoles.Student), (s2, AppRoles.Student), (s3, AppRoles.Student), (s4, AppRoles.Student),
        (gv, AppRoles.Lecturer), (other, AppRoles.Lecturer), (manager, AppRoles.FacultyManager), (outsider, AppRoles.FacultyManager) })
    {
        var user = new ApplicationUser { Id = userId, UserName = userId, Email = userId + "@isolated.example", FullName = userId, MajorId = major.Id, IsActive = true, EmailConfirmed = true };
        var userCreated = await users.CreateAsync(user, "Test38@123"); if (!userCreated.Succeeded) throw new Exception(string.Join(",", userCreated.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, role);
    }
    var campaigns = new[] { new Campaign { Code = "TEST38", Name = "Đồ án kiểm thử" }, new Campaign { Code = "TEST38_B", Name = "Thực tập kiểm thử", Kind = CampaignKinds.Internship } };
    foreach (var c in campaigns) { c.TermId = term.Id; c.MajorId = major.Id; c.StartDate = new DateTime(2026, 11, 25); c.EndDate = new DateTime(2027, 1, 5); c.Status = CampaignStatuses.Open; c.CreatedByUserId = manager; db.Add(c); }
    await db.SaveChangesAsync();
    db.AddRange(new LecturerCampaignAssignment { CampaignId = campaigns[0].Id, StudentUserId = s1, LecturerUserId = gv },
        new LecturerCampaignAssignment { CampaignId = campaigns[0].Id, StudentUserId = s2, LecturerUserId = gv, Status = LecturerAssignmentStatuses.ApprovedException },
        new LecturerCampaignAssignment { CampaignId = campaigns[0].Id, StudentUserId = s3, LecturerUserId = other },
        new LecturerCampaignAssignment { CampaignId = campaigns[0].Id, StudentUserId = s4, LecturerUserId = gv, Status = LecturerAssignmentStatuses.PendingException },
        new LecturerCampaignAssignment { CampaignId = campaigns[1].Id, StudentUserId = s1, LecturerUserId = gv });
    db.Add(new UserRoleScope { UserId = manager, RoleId = await db.Roles.Where(r => r.Name == AppRoles.FacultyManager).Select(r => r.Id).SingleAsync(),
        ScopeType = ScopeTypes.Campaign, CampaignId = campaigns[0].Id, GrantedByUserId = manager });
    await db.SaveChangesAsync(); Console.WriteLine("Prepared isolated fixture. Apply the new-table SQL before checks."); return;
}

var campaign = await Db(db => db.Campaigns.Where(c => c.Code == "TEST38").Select(c => c.Id).SingleAsync());
var secondCampaign = await Db(db => db.Campaigns.Where(c => c.Code == "TEST38_B").Select(c => c.Id).SingleAsync());
WorkMilestoneForm Milestone(string student = s1, bool weekly = false, DateTime? start = null, DateTime? due = null, ulong? c = null) => new() {
    CampaignId = c ?? campaign, StudentId = student, Title = "Khảo sát", ExpectedResult = "Tài liệu phân tích yêu cầu", IsWeeklyPlan = weekly,
    StartsOn = start ?? new DateTime(2026, 12, 1), DueOn = due ?? new DateTime(2026, 12, 31) };
Task<WorkPlanningResult> SaveM(WorkMilestoneForm form, string actor = gv) => Call(s => s.SaveMilestone(actor, form));
Task<WorkMilestone> GetM(ulong id) => Db(db => db.Set<WorkMilestone>().AsNoTracking().SingleAsync(m => m.Id == id));
WorkTaskForm TaskForm(ulong milestone, string title = "Thiết kế sơ đồ", DateTime? due = null) => new() {
    MilestoneId = milestone, Title = title, ExpectedResult = "Sơ đồ và mô tả luồng", StartsOn = new DateTime(2026, 12, 1), DueOn = due ?? new DateTime(2026, 12, 6) };
Task<WorkTask> GetT(ulong id) => Db(db => db.Set<WorkTask>().AsNoTracking().SingleAsync(t => t.Id == id));
WorkTaskForm Edit(WorkTask t, string status, string reason = "Cập nhật theo kết quả kiểm tra") => new() { Id = t.Id, MilestoneId = t.MilestoneId, Revision = t.Revision,
    Title = t.Title, ExpectedResult = t.ExpectedResult, Description = t.Description, StartsOn = t.StartsOn, DueOn = t.DueOn, Status = status, Reason = reason };

Check(await Call(s => Task.FromResult(s.Today)) == new DateTime(2026, 12, 5), "today uses Vietnam date across UTC midnight boundary");
Check((await Call(s => s.Profiles(gv))).Count == 3, "profile list includes official assignments and excludes pending exception");
Check((await Call(s => s.Profiles(outsider))).Count == 0 && (await Call(s => s.Profiles(s1))).All(p => p.StudentId == s1), "profile list is scoped for managers and students");
Check(!(await SaveM(Milestone(s3))).Success, "lecturer cannot create work for another supervisor's student");
Check(!(await SaveM(Milestone(s4))).Success, "pending exception is not an official teaching assignment");
Check(!(await SaveM(Milestone(), s1)).Success && !(await SaveM(Milestone(), manager)).Success, "student and read-only scoped manager cannot assign tasks");
var form = Milestone(); form.ExpectedResult = " "; Check(!(await SaveM(form)).Success, "milestone requires expected result");
Check(!(await SaveM(Milestone(start: new DateTime(2026, 11, 1)))).Success, "milestone cannot start before campaign");
Check(!(await SaveM(Milestone(due: new DateTime(2027, 2, 1)))).Success, "milestone cannot end after campaign");
Check(!(await SaveM(Milestone(start: new DateTime(2026, 12, 20), due: new DateTime(2026, 12, 10)))).Success, "reversed milestone dates rejected");
var created = await SaveM(Milestone()); Check(created.Success, "current supervisor creates long-term milestone"); var milestone = created.Id!.Value;
Check(await Db(db => db.Set<WorkChangeAudit>().CountAsync(a => a.EntityId == milestone && a.EntityKind == "MILESTONE")) == 1, "creation is audited with actor and after snapshot");
var weekForm = Milestone(weekly: true, start: new DateTime(2026, 12, 3));
var weekly = await SaveM(weekForm); Check(weekly.Success, "lecturer creates a weekly plan from any day in the week");
var week = await GetM(weekly.Id!.Value);
Check(week.StartsOn == new DateTime(2026, 11, 30) && week.DueOn == new DateTime(2026, 12, 6), "weekly plan normalizes Monday through Sunday");
Check(!(await SaveM(Milestone(weekly: true, start: new DateTime(2026, 12, 5)))).Success, "same student's same week cannot have duplicate plans");
var parallelWeeks = await Task.WhenAll(SaveM(Milestone(weekly: true, start: new DateTime(2026, 12, 10))), SaveM(Milestone(weekly: true, start: new DateTime(2026, 12, 11))));
Check(parallelWeeks.Count(r => r.Success) == 1, "concurrent weekly creation persists one plan");
var clipped = await SaveM(Milestone(weekly: true, start: new DateTime(2026, 11, 25)));
Check(clipped.Success && (await GetM(clipped.Id!.Value)).StartsOn == new DateTime(2026, 11, 25), "first week is clipped to campaign start");
var secondMilestone = await SaveM(Milestone(s2)); var otherRoot = await SaveM(Milestone(c: secondCampaign));
Check(secondMilestone.Success && otherRoot.Success, "official exception and internship campaign support work planning");
var invalidTask = TaskForm(milestone); invalidTask.ExpectedResult = "";
Check(!(await Call(s => s.SaveTask(gv, invalidTask))).Success, "task requires expected result");
invalidTask = TaskForm(milestone); invalidTask.Status = WorkTaskStatuses.Completed;
Check(!(await Call(s => s.SaveTask(gv, invalidTask))).Success, "new task cannot forge a completed state");
Check(!(await Call(s => s.SaveTask(gv, TaskForm(week.Id, due: new DateTime(2026, 12, 7))))).Success, "task dates cannot extend outside weekly plan");
Check(!(await Call(s => s.SaveTask(other, TaskForm(milestone)))).Success, "unrelated lecturer cannot create a task");
var taskResult = await Call(s => s.SaveTask(gv, TaskForm(milestone))); Check(taskResult.Success, "lecturer assigns task to selected student's milestone"); var taskId = taskResult.Id!.Value;
var task = await GetT(taskId);
Check(task.Status == WorkTaskStatuses.Todo && task.CompletedAt is null, "new task starts TODO with deadline and outcome");
Check((await Call(s => s.TaskDetails(s1, taskId))) is { CanEdit: false } && await Call(s => s.TaskDetails(s2, taskId)) is null, "student sees only own task and cannot edit");
Check((await Call(s => s.TaskDetails(manager, taskId))) is { CanEdit: false } && await Call(s => s.TaskDetails(outsider, taskId)) is null, "manager sees tasks only in granted scope and is read-only");
Check(await Call(s => s.Board(manager, secondCampaign, s1)) is null, "manager cannot view another campaign through guessed URL");
var forged = Edit(task, WorkTaskStatuses.InProgress); forged.MilestoneId = secondMilestone.Id!.Value;
Check(!(await Call(s => s.SaveTask(gv, forged))).Success, "even a lecturer managing both students cannot move a task between profiles");
forged.MilestoneId = otherRoot.Id!.Value;
Check(!(await Call(s => s.SaveTask(gv, forged))).Success, "task cannot move across campaigns");
Check(!(await Call(s => s.SaveTask(gv, Edit(task, "FORGED")))).Success, "unknown task state rejected");
Check(!(await Call(s => s.SaveTask(gv, Edit(task, WorkTaskStatuses.InProgress, " ")))).Success, "editing requires a reason");
var concurrent = await Task.WhenAll(Call(s => s.SaveTask(gv, Edit(task, WorkTaskStatuses.InProgress))), Call(s => s.SaveTask(gv, Edit(task, WorkTaskStatuses.PendingReview))));
Check(concurrent.Count(r => r.Success) == 1, "concurrent edits reject one stale revision");
Check(await Db(db => db.Set<WorkChangeAudit>().CountAsync(a => a.EntityId == taskId && a.EntityKind == "TASK")) == 2, "rejected edit cannot append a history event");
task = await GetT(taskId); Check((await Call(s => s.SaveTask(gv, Edit(task, WorkTaskStatuses.Completed)))).Success, "supervisor marks task complete");
task = await GetT(taskId); var completedAt = task.CompletedAt;
Check(completedAt.HasValue, "completed task records UTC completion time");
var editingCompleted = Edit(task, WorkTaskStatuses.Completed); editingCompleted.Title = "Sơ đồ đã nghiệm thu";
Check((await Call(s => s.SaveTask(gv, editingCompleted))).Success && (await GetT(taskId)).CompletedAt == completedAt, "editing completed task preserves original completion time");
task = await GetT(taskId); Check((await Call(s => s.SaveTask(gv, Edit(task, WorkTaskStatuses.InProgress)))).Success && (await GetT(taskId)).CompletedAt is null, "reopening task clears completion time");
var shrink = Milestone(due: new DateTime(2026, 12, 2)); shrink.Id = milestone; shrink.Reason = "Thu hẹp mốc";
Check(!(await SaveM(shrink)).Success && (await GetM(milestone)).DueOn == new DateTime(2026, 12, 31), "milestone cannot shrink around existing task dates");
var editMilestone = Milestone(); editMilestone.Id = milestone; editMilestone.Reason = "Bổ sung yêu cầu"; editMilestone.ExpectedResult = "Tài liệu và sơ đồ đầy đủ";
Check((await SaveM(editMilestone)).Success && !(await SaveM(editMilestone)).Success, "milestone edit persists outcome and rejects stale form");
var tamperedType = Milestone(weekly: true); tamperedType.Id = milestone; tamperedType.Reason = "Đổi loại"; tamperedType.Revision = 1;
Check(!(await SaveM(tamperedType)).Success, "milestone type cannot be switched by forged hidden field");
// Deliberately fail audit insertion; the earlier SaveChanges within the transaction must roll back too.
var taskCount = await Db(db => db.Set<WorkTask>().CountAsync());
await Db(async db => { await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER test38_fail_audit BEFORE INSERT ON work_change_audits FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'intentional test failure'"); return true; });
var failed = false;
try { await Call(s => s.SaveTask(gv, TaskForm(milestone, "Rollback fixture"))); } catch (DbUpdateException) { failed = true; }
finally { await Db(async db => { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER test38_fail_audit"); return true; }); }
Check(failed && await Db(db => db.Set<WorkTask>().CountAsync()) == taskCount, "audit persistence failure rolls back task creation atomically");
await Db(async db => { var c = await db.Campaigns.SingleAsync(c => c.Id == campaign); c.Status = CampaignStatuses.Archived; await db.SaveChangesAsync(); return true; });
Check(!(await SaveM(Milestone())).Success && !(await Call(s => s.SaveTask(gv, TaskForm(milestone)))).Success, "archived campaign blocks all work changes");
await Db(async db => { var c = await db.Campaigns.SingleAsync(c => c.Id == campaign); c.Status = CampaignStatuses.Closed; await db.SaveChangesAsync(); return true; });
Check((await SaveM(Milestone(start: new DateTime(2026, 12, 15)))).Success, "closed registration campaign still supports ongoing supervision");
await Db(async db => { var a = await db.LecturerCampaignAssignments.SingleAsync(a => a.CampaignId == campaign && a.StudentUserId == s1); a.LecturerUserId = other; a.Revision++; await db.SaveChangesAsync(); return true; });
Check(await Call(s => s.TaskDetails(gv, taskId)) is null && !(await SaveM(Milestone())).Success, "removed supervisor immediately loses read and write access");
Check((await Call(s => s.TaskDetails(other, taskId))) is { CanEdit: true }, "replacement supervisor inherits student's existing work without losing history");
await Db(async db => { var u = await db.Users.SingleAsync(u => u.Id == other); u.IsActive = false; await db.SaveChangesAsync(); return true; });
Check(await Call(s => s.TaskDetails(other, taskId)) is null && !(await SaveM(Milestone(), other)).Success, "inactive lecturer cannot read or change work");
await Db(async db => { var u = await db.Users.SingleAsync(u => u.Id == other); u.IsActive = true;
    var a = await db.LecturerCampaignAssignments.SingleAsync(a => a.CampaignId == campaign && a.StudentUserId == s1); a.LecturerUserId = gv; a.Revision++;
    db.UserRoles.Remove(await db.UserRoles.SingleAsync(r => r.UserId == manager));
    db.UserRoles.Add(new IdentityUserRole<string> { UserId = manager, RoleId = await db.Roles.Where(r => r.Name == AppRoles.TrainingManager).Select(r => r.Id).SingleAsync() });
    await db.SaveChangesAsync(); return true; });
Check(await Call(s => s.TaskDetails(manager, taskId)) is null, "scope from a removed role is not inherited by another management role");
await Db(async db => { db.UserRoles.Remove(await db.UserRoles.SingleAsync(r => r.UserId == manager));
    db.UserRoles.Add(new IdentityUserRole<string> { UserId = manager, RoleId = await db.Roles.Where(r => r.Name == AppRoles.FacultyManager).Select(r => r.Id).SingleAsync() }); await db.SaveChangesAsync(); return true; });
Console.WriteLine($"All {passed} work-planning checks passed.");

sealed class FixedClock : TimeProvider { public override DateTimeOffset GetUtcNow() => new(2026, 12, 4, 17, 30, 0, TimeSpan.Zero); }
