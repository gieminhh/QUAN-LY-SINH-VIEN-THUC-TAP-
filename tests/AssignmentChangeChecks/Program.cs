using System.Security.Claims;
using System.Text;
using InternshipManagement.Web.Controllers;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using MySql.EntityFrameworkCore.Extensions;

var connection = Environment.GetEnvironmentVariable("CHANGE_REQUEST_TEST_MYSQL") ?? throw new Exception("Set CHANGE_REQUEST_TEST_MYSQL to the disposable test database.");
var settings = new MySqlConnectionStringBuilder(connection);
if (settings.Server != "127.0.0.1" || settings.Port != 33337 || settings.Database != "issue37_tests")
    throw new Exception("Only disposable 127.0.0.1:33337/issue37_tests is supported.");
var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseMySQL(connection));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddScoped<IUserScopeService, UserScopeService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<AssignmentChangeService>();
await using var app = builder.Build();
async Task<T> Db<T>(Func<ApplicationDbContext, Task<T>> action) { await using var scope = app.Services.CreateAsyncScope(); return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()); }
async Task<T> Call<T>(Func<AssignmentChangeService, Task<T>> action) { await using var scope = app.Services.CreateAsyncScope(); return await action(scope.ServiceProvider.GetRequiredService<AssignmentChangeService>()); }
var passed = 0;
void Check(bool ok, string message) { if (!ok) throw new Exception("FAIL " + message); passed++; Console.WriteLine("PASS " + message); }
const string s1 = "test37-s1", s2 = "test37-s2", gv = "test37-gv", other = "test37-other", manager = "test37-manager", outsider = "test37-outsider";
if (args.Contains("--prepare"))
{
    await Db(async db => { await db.Database.EnsureCreatedAsync(); return true; });
    await DbInitializer.SeedAsync(app.Services);
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var major = await db.Majors.OrderBy(m => m.Id).FirstAsync();
    var term = await db.Terms.OrderBy(t => t.Id).FirstAsync();
    foreach (var (userId, role) in new[] { (s1, AppRoles.Student), (s2, AppRoles.Student), (gv, AppRoles.Lecturer),
        (other, AppRoles.Lecturer), (manager, AppRoles.FacultyManager), (outsider, AppRoles.FacultyManager) })
    {
        var user = new ApplicationUser { Id = userId, UserName = userId, Email = userId + "@isolated.example", FullName = userId, MajorId = major.Id, IsActive = true, EmailConfirmed = true };
        var created = await users.CreateAsync(user, "Test37@123");
        if (!created.Succeeded) throw new Exception(string.Join(",", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, role);
    }
    var project = new Campaign { Code = "TEST37_PROJECT", Name = "Đợt đồ án kiểm thử", TermId = term.Id, MajorId = major.Id, Kind = CampaignKinds.Project, Status = CampaignStatuses.Closed, CreatedByUserId = s1 };
    var internship = new Campaign { Code = "TEST37_INTERNSHIP", Name = "Đợt thực tập kiểm thử", TermId = term.Id, MajorId = major.Id, Kind = CampaignKinds.Internship, Status = CampaignStatuses.Open, CreatedByUserId = s1 };
    db.AddRange(project, internship); await db.SaveChangesAsync();
    foreach (var campaign in new[] { project, internship })
        foreach (var student in new[] { s1, s2 }) db.Add(new LecturerCampaignAssignment { CampaignId = campaign.Id, StudentUserId = student, LecturerUserId = gv });
    var roleId = await db.Roles.Where(r => r.Name == AppRoles.FacultyManager).Select(r => r.Id).SingleAsync();
    db.Add(new UserRoleScope { UserId = manager, RoleId = roleId, ScopeType = ScopeTypes.Campaign, CampaignId = project.Id, GrantedByUserId = manager });
    var topics = new[] { "OLD", "NEW", "GROUP", "FULL", "HIDDEN", "WRONG" }.Select(title => new Topic { Title = "TEST37_" + title,
        Description = "Isolated change workflow fixture", CampaignId = title == "WRONG" ? internship.Id : project.Id, MajorId = major.Id,
        TopicType = title == "GROUP" ? TopicTypes.Group : TopicTypes.Individual,
        Status = title == "HIDDEN" ? TopicStatuses.Hidden : TopicStatuses.Published, ApprovalStatus = TopicApprovalStatuses.Approved,
        MaxStudents = title == "FULL" ? 0 : 20, CreatedByUserId = gv }).ToArray();
    db.AddRange(topics); await db.SaveChangesAsync();
    db.Add(new TopicAssignmentGroup { TopicId = topics[2].Id, GroupName = "Nhóm mới" });
    foreach (var student in new[] { s1, s2 }) db.Add(new TopicStudentAssignment { CampaignId = project.Id, StudentUserId = student, TopicId = topics[0].Id });
    var places = new[] { "OLD", "NEW", "FULL", "SUSPENDED" }.Select(name => new InternshipPlace { Name = "TEST37_" + name, CreatedByUserId = manager,
        CooperationStatus = name == "SUSPENDED" ? BusinessCooperationStatuses.Suspended : BusinessCooperationStatuses.ActivePartner,
        DefaultPosition = "Vị trí mới" }).ToArray();
    db.AddRange(places); await db.SaveChangesAsync();
    foreach (var place in places) db.Add(new InternshipPosition { CampaignId = internship.Id, InternshipPlaceId = place.Id, Title = "Vị trí đã duyệt",
        Description = "Fixture", Slots = place.Name == "TEST37_FULL" ? 0 : 10, ApprovalStatus = InternshipPositionApprovalStatuses.Approved, CreatedByUserId = manager });
    foreach (var student in new[] { s1, s2 }) db.Add(new InternshipRegistration { CampaignId = internship.Id, StudentUserId = student,
        InternshipPlaceId = places[0].Id, PositionTitle = "Vị trí cũ", ApprovalStatus = InternshipRegistrationStatuses.Approved });
    await db.SaveChangesAsync();
    Console.WriteLine("Prepared disposable fixture. Drop ONLY the three new workflow tables and apply the generated upgrade SQL before running checks.");
    return;
}

var topicsByName = await Db(db => db.Topics.Where(t => t.Title.StartsWith("TEST37_")).ToDictionaryAsync(t => t.Title[7..], t => t.Id));
var placesByName = await Db(db => db.InternshipPlaces.Where(p => p.Name.StartsWith("TEST37_")).ToDictionaryAsync(p => p.Name[7..], p => p.Id));
var projectId = await Db(db => db.Campaigns.Where(c => c.Code == "TEST37_PROJECT").Select(c => c.Id).SingleAsync());
var internshipId = await Db(db => db.Campaigns.Where(c => c.Code == "TEST37_INTERNSHIP").Select(c => c.Id).SingleAsync());
var source1 = await Db(db => db.TopicStudentAssignments.Where(a => a.StudentUserId == s1).Select(a => a.Id).SingleAsync());
var source2 = await Db(db => db.TopicStudentAssignments.Where(a => a.StudentUserId == s2).Select(a => a.Id).SingleAsync());
var reg1 = await Db(db => db.InternshipRegistrations.Where(r => r.StudentUserId == s1).Select(r => r.Id).SingleAsync());
var groupId = await Db(db => db.TopicAssignmentGroups.Where(g => g.TopicId == topicsByName["GROUP"]).Select(g => g.Id).SingleAsync());
Task<AssignmentChangeResult> Submit(string student, ulong source, ulong target, string kind = AssignmentChangeKinds.Topic, ulong? group = null, string reason = "Doanh nghiệp không chấp nhận đề tài", IFormFile? file = null) =>
    Call(s => s.Submit(student, new AssignmentChangeForm { Kind = kind, SourceId = source, TargetValueId = target, TargetGroupId = group, Reason = reason, Document = file }));
Task<AssignmentChangeResult> Review(ulong id, bool approve = true, string actor = gv, int revision = 0, string? comment = "Đồng ý") => Call(s => s.Review(actor, id, revision, approve, comment));
Task<AssignmentChangeRequest> Request(ulong id) => Db(db => db.Set<AssignmentChangeRequest>().Include(r => r.Events).SingleAsync(r => r.Id == id));
async Task Cancel(ulong id, string student = s1) => Check((await Call(s => s.Cancel(student, id, 0))).Success, "owner cancels pending request " + id);
async Task EditTopic(ulong id, Action<Topic> edit) => await Db(async db => { var t = await db.Topics.SingleAsync(t => t.Id == id); edit(t); await db.SaveChangesAsync(); return true; });
IFormFile File(string name, byte[] data) => new FormFile(new MemoryStream(data), 0, data.Length, "Document", name);
var pdf = Encoding.ASCII.GetBytes("%PDF-1.4\nfixture\n%%EOF");
Check((await AssignmentChangeFiles.Read(File("../../proof.pdf", pdf))).Document?.FileName == "proof.pdf", "attachment strips path and uses trusted MIME type");
Check((await AssignmentChangeFiles.Read(File("fake.pdf", "not pdf"u8.ToArray()))).Error is not null, "spoofed PDF rejected");
Check((await AssignmentChangeFiles.Read(File("code.exe", pdf))).Error is not null, "executable attachment rejected");
Check((await AssignmentChangeFiles.Read(File("empty.pdf", []))).Error is not null, "empty attachment rejected");
Check((await AssignmentChangeFiles.Read(new FormFile(Stream.Null, 0, AssignmentChangeFiles.MaxBytes + 1L, "Document", "large.pdf"))).Error is not null, "oversized attachment rejected before buffering");
Check(!(await Submit(s2, source1, topicsByName["NEW"])).Success, "student cannot request change for another student");
Check(!(await Submit(s1, source1, topicsByName["NEW"], reason: "  ")).Success, "reason is mandatory");
foreach (var target in new[] { "OLD", "FULL", "HIDDEN", "WRONG" })
    Check(!(await Submit(s1, source1, topicsByName[target])).Success, "invalid topic target rejected: " + target);
Check(!(await Submit(s1, source1, topicsByName["GROUP"])).Success, "group topic requires an open matching group");
var submitted = await Submit(s1, source1, topicsByName["NEW"], file: File("proof.pdf", pdf));
Check(submitted.Success, "student submits reason and supporting document");
var id = submitted.Id!.Value;
Check(await Db(db => db.TopicStudentAssignments.AnyAsync(a => a.Id == source1 && a.TopicId == topicsByName["OLD"])), "submission preserves current assignment");
var request = await Request(id);
Check(request.Events.Count == 1 && request.BeforeSnapshot.Contains("TEST37_OLD") && request.AfterSnapshot is null && request.EffectiveAt is null, "submission stores before snapshot and actor event without applying a change");
Check(!(await Submit(s1, source1, topicsByName["NEW"])).Success, "duplicate pending request rejected");
foreach (var actor in new[] { s1, other, outsider }) Check(!(await Review(id, actor: actor)).Success, "unauthorized reviewer rejected: " + actor);
Check(await Call(async s => await (await s.VisibleTo(other)).CountAsync()) == 0 && await Call(async s => await (await s.VisibleTo(outsider)).CountAsync()) == 0, "unrelated lecturer and unscoped manager cannot see requests");
Check(await Call(async s => await (await s.VisibleTo(gv)).AnyAsync(r => r.Id == id)) && await Call(async s => await (await s.VisibleTo(manager)).AnyAsync(r => r.Id == id)), "assigned supervisor and scoped manager can see requests");
await using (var scope = app.Services.CreateAsyncScope())
{
    var controller = new AssignmentChangesController(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), scope.ServiceProvider.GetRequiredService<AssignmentChangeService>());
    void As(string actor) => controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor)], "test")) } };
    As(other); Check(await controller.Details(id) is NotFoundResult && await controller.Download(id) is NotFoundResult, "details and attachment block unrelated users");
    As(s1); var download = await controller.Download(id) as FileContentResult;
    Check(download is not null && download.FileContents.SequenceEqual(pdf) && download.ContentType == "application/pdf", "authorized student downloads exact original evidence");
}
Check(!(await Review(id, false, comment: " ")).Success, "rejection requires a reason");
Check((await Review(id, false, actor: manager, comment: "Cần xác nhận doanh nghiệp mới")).Success, "scoped manager rejects request");
request = await Request(id);
Check(request.Status == AssignmentChangeStatuses.Rejected && request.Events.Count == 2 && request.EffectiveAt is null && request.ReviewedById == manager, "rejection records reviewer and history without an effective change");
Check(!(await Review(id)).Success, "already rejected request cannot be approved");
submitted = await Submit(s1, source1, topicsByName["NEW"]); id = submitted.Id!.Value;
Check(submitted.Success, "student can resubmit after rejection");
Check(!(await Review(id, revision: 10)).Success, "stale review revision rejected");
var concurrent = await Task.WhenAll(Review(id), Review(id, false, actor: manager, comment: "Concurrent decision"));
Check(concurrent.Count(r => r.Success) == 1 && (await Request(id)).Events.Count == 2, "concurrent decisions apply exactly once and create one review event");
// Normalize the assignment after either concurrent decision, then verify a successful approval deterministically.
if ((await Request(id)).Status != AssignmentChangeStatuses.Approved)
{ submitted = await Submit(s1, source1, topicsByName["NEW"]); id = submitted.Id!.Value; Check((await Review(id)).Success, "supervisor approves topic change"); }
request = await Request(id);
Check(request.EffectiveAt.HasValue && request.ReviewedAt.HasValue && request.AfterSnapshot!.Contains("TEST37_NEW") &&
    await Db(db => db.TopicStudentAssignments.AnyAsync(a => a.Id == source1 && a.TopicId == topicsByName["NEW"])), "approval updates assignment with before/after, reviewer and effective timestamp");
Check(await Db(db => db.TopicAssignmentHistories.AnyAsync(h => h.AssignmentId == source1 && h.Action == "CHANGE_REQUEST_APPROVED" && h.ChangedBy == gv)), "topic change also appears in existing assignment history");
Check(!(await Call(s => s.Cancel(s1, id, 1))).Success, "approved request cannot be cancelled");
var duplicated = await Task.WhenAll(Submit(s2, source2, topicsByName["NEW"]), Submit(s2, source2, topicsByName["NEW"]));
Check(duplicated.Count(r => r.Success) == 1, "concurrent submissions create one pending request");
id = duplicated.Single(r => r.Success).Id!.Value;
await Db(async db => { var a = await db.TopicStudentAssignments.SingleAsync(a => a.Id == source2); a.AdjustedAt = DateTime.UtcNow; await db.SaveChangesAsync(); return true; });
Check(!(await Review(id)).Success && (await Request(id)).Events.Count == 1, "stale source blocks approval without a partial history write");
Check((await Review(id, false, comment: "Dữ liệu đã đổi")).Success, "stale-source request can still be rejected");
submitted = await Submit(s2, source2, topicsByName["NEW"]); id = submitted.Id!.Value;
await EditTopic(topicsByName["NEW"], t => t.MaxStudents = 1);
Check(!(await Review(id)).Success && (await Request(id)).Status == AssignmentChangeStatuses.Pending, "capacity is rechecked at approval and failure preserves pending request");
await Cancel(id, s2); await EditTopic(topicsByName["NEW"], t => t.MaxStudents = 20);
submitted = await Submit(s2, source2, topicsByName["GROUP"], group: groupId); id = submitted.Id!.Value;
Check(submitted.Success && (await Review(id)).Success && await Db(db => db.TopicStudentAssignments.AnyAsync(a => a.Id == source2 && a.GroupId == groupId)), "approved group change applies only the requesting student's membership");
submitted = await Submit(s2, source2, topicsByName["NEW"]); id = submitted.Id!.Value;
Check((await Review(id)).Success && await Db(db => db.TopicStudentAssignments.AnyAsync(a => a.Id == source2 && a.GroupId == null)), "moving to individual topic clears old assignment group");
submitted = await Submit(s1, source1, topicsByName["OLD"]); id = submitted.Id!.Value;
await Db(async db => { var a = await db.TopicStudentAssignments.SingleAsync(a => a.Id == source1); a.IsLocked = true; await db.SaveChangesAsync(); return true; });
Check(!(await Review(id)).Success, "assignment locked after submission blocks approval");
await Cancel(id);
Check(!(await Submit(s1, source1, topicsByName["OLD"])).Success, "locked assignment blocks new requests");
await Db(async db => { var a = await db.TopicStudentAssignments.SingleAsync(a => a.Id == source1); a.IsLocked = false; await db.SaveChangesAsync(); return true; });
submitted = await Submit(s1, source1, topicsByName["OLD"]); id = submitted.Id!.Value;
await Db(async db => { var c = await db.Campaigns.SingleAsync(c => c.Id == projectId); c.Status = CampaignStatuses.Archived; await db.SaveChangesAsync(); return true; });
Check(!(await Review(id)).Success, "archived campaign blocks applying a pending change");
await Cancel(id);
await Db(async db => { var c = await db.Campaigns.SingleAsync(c => c.Id == projectId); c.Status = CampaignStatuses.Closed; await db.SaveChangesAsync(); return true; });
foreach (var target in new[] { "OLD", "FULL", "SUSPENDED" })
    Check(!(await Submit(s1, reg1, placesByName[target], AssignmentChangeKinds.InternshipPlace)).Success, "invalid internship target rejected: " + target);
submitted = await Submit(s1, reg1, placesByName["NEW"], AssignmentChangeKinds.InternshipPlace); id = submitted.Id!.Value;
Check(submitted.Success && !(await Review(id, actor: manager)).Success, "project-scoped manager cannot review another campaign's unit change");
Check((await Review(id)).Success, "current supervisor approves internship unit change");
request = await Request(id);
Check(request.BeforeSnapshot.Contains("TEST37_OLD") && request.AfterSnapshot!.Contains("TEST37_NEW") && request.EffectiveAt.HasValue &&
    await Db(db => db.InternshipRegistrations.AnyAsync(r => r.Id == reg1 && r.InternshipPlaceId == placesByName["NEW"] && r.ApprovalStatus == InternshipRegistrationStatuses.Approved)), "unit approval preserves registration identity and approval with full snapshots");
Check(await Db(db => db.InternshipRegistrationReviews.AnyAsync(r => r.RegistrationId == reg1 && r.Action == "PLACE_CHANGED")), "unit change appears in existing registration history");
// Two independently valid pending requests compete for the last topic seat at review time.
await EditTopic(topicsByName["OLD"], t => t.MaxStudents = 1);
var lastSeat1 = await Submit(s1, source1, topicsByName["OLD"]);
var lastSeat2 = await Submit(s2, source2, topicsByName["OLD"]);
Check(lastSeat1.Success && lastSeat2.Success, "pending requests do not reserve destination capacity");
var seats = await Task.WhenAll(Review(lastSeat1.Id!.Value), Review(lastSeat2.Id!.Value));
Check(seats.Count(r => r.Success) == 1 && await Db(db => db.TopicStudentAssignments.CountAsync(a => a.TopicId == topicsByName["OLD"])) == 1,
    "concurrent approvals cannot overbook the final destination seat");
await Cancel(seats[0].Success ? lastSeat2.Id!.Value : lastSeat1.Id!.Value, seats[0].Success ? s2 : s1);
await EditTopic(topicsByName["OLD"], t => t.MaxStudents = 20);
var reg2 = await Db(db => db.InternshipRegistrations.Where(r => r.StudentUserId == s2).Select(r => r.Id).SingleAsync());
submitted = await Submit(s2, reg2, placesByName["NEW"], AssignmentChangeKinds.InternshipPlace); id = submitted.Id!.Value;
await Db(async db => { var p = await db.InternshipPositions.SingleAsync(p => p.InternshipPlaceId == placesByName["NEW"]); p.Slots = 1; await db.SaveChangesAsync(); return true; });
Check(!(await Review(id)).Success && await Db(db => db.InternshipRegistrations.AnyAsync(r => r.Id == reg2 && r.InternshipPlaceId == placesByName["OLD"])),
    "unit quota exhausted after submission prevents transfer and preserves original place");
await Cancel(id, s2);
await Db(async db => { var p = await db.InternshipPositions.SingleAsync(p => p.InternshipPlaceId == placesByName["NEW"]); p.Slots = 10;
    var r = await db.InternshipRegistrations.SingleAsync(r => r.Id == reg2); r.ApprovalStatus = InternshipRegistrationStatuses.Pending;
    await db.SaveChangesAsync(); return true; });
Check(!(await Submit(s2, reg2, placesByName["NEW"], AssignmentChangeKinds.InternshipPlace)).Success, "unapproved internship registration cannot request a transfer");
await Db(async db => { var r = await db.InternshipRegistrations.SingleAsync(r => r.Id == reg2); r.ApprovalStatus = InternshipRegistrationStatuses.Approved; await db.SaveChangesAsync(); return true; });
Check(!(await Submit(s1, source1, topicsByName["NEW"], kind: "FORGED")).Success, "unknown change kind rejected");
await Db(async db => { var user = await db.Users.SingleAsync(u => u.Id == other); user.IsActive = false; await db.SaveChangesAsync(); return true; });
Check(await Call(async s => await (await s.VisibleTo(other)).CountAsync()) == 0, "inactive account cannot read history");
Console.WriteLine($"All {passed} assignment change checks passed.");
