using System.Net;
using System.Security.Claims;
using System.Text.Encodings.Web;
using System.Text.RegularExpressions;
using InternshipManagement.Web.Controllers;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Options;
using MySql.Data.MySqlClient;
using MySql.EntityFrameworkCore.Extensions;

var connection = Environment.GetEnvironmentVariable("SUPERVISION_TEST_MYSQL") ?? throw new Exception("Set SUPERVISION_TEST_MYSQL.");
var settings = new MySqlConnectionStringBuilder(connection);
if (settings.Server != "127.0.0.1" || settings.Port != 33327 || settings.Database != "issue27_test" || Environment.GetEnvironmentVariable("SUPERVISION_ALLOW_FIXTURES") != "1")
    throw new Exception("Only fresh disposable 127.0.0.1:33327/issue27_test is supported.");
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = typeof(ProfilesController).Assembly.GetName().Name });
builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseMySQL(connection));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddScoped<IUserScopeService, UserScopeService>(); builder.Services.AddScoped<SupervisionService>();
builder.Services.AddSingleton(TimeProvider.System); builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
builder.Services.AddAuthentication(o => { o.DefaultAuthenticateScheme = "Fixture"; o.DefaultChallengeScheme = "Fixture"; o.DefaultForbidScheme = "Fixture"; })
    .AddScheme<AuthenticationSchemeOptions, FixtureAuthentication>("Fixture", _ => { });
builder.Services.AddAuthorization(o => o.AddPolicy("RequireCampaignManager", p => p.RequireRole(AppRoles.Admin, AppRoles.TrainingManager, AppRoles.FacultyManager)));
builder.Services.AddControllersWithViews().AddApplicationPart(typeof(ProfilesController).Assembly);
await using var app = builder.Build();
app.UseAuthentication(); app.UseAuthorization(); app.MapControllerRoute("default", "{controller=Profiles}/{action=Manage}/{id?}");
async Task<T> Db<T>(Func<ApplicationDbContext, Task<T>> action) { await using var scope = app.Services.CreateAsyncScope(); return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()); }
async Task<T> Service<T>(Func<SupervisionService, Task<T>> action) { await using var scope = app.Services.CreateAsyncScope(); return await action(scope.ServiceProvider.GetRequiredService<SupervisionService>()); }
var checks = 0;
void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; Console.WriteLine("PASS " + message); }

await Db(async db =>
{
    if (await db.Database.CanConnectAsync()) throw new Exception("Fixture schema already exists; use a fresh disposable database.");
    await db.Database.EnsureCreatedAsync();
    // Validate the real upgrade against the prior schema, not only EnsureCreated.
    await db.Database.ExecuteSqlRawAsync("DROP TABLE supervision_assignment_audits");
    await db.Database.ExecuteSqlRawAsync("DROP TABLE supervision_policies");
    await db.Database.ExecuteSqlRawAsync("ALTER TABLE lecturer_campaign_assignments DROP INDEX IX_lecturer_campaign_assignments_campaign_id_ActiveStudentId, DROP COLUMN ActiveStudentId, DROP COLUMN revision");
    await db.Database.ExecuteSqlRawAsync("CREATE TABLE __EFMigrationsHistory (MigrationId varchar(150) NOT NULL PRIMARY KEY, ProductVersion varchar(32) NOT NULL)");
    var migration = db.GetService<IMigrationsAssembly>().Migrations.Keys.Single(k => k.EndsWith("_AddSupervisionPolicyAndSafeguards"));
    var sql = db.GetService<IMigrator>().GenerateScript("20261128141303_Issue32Applications", migration);
    await using var mysql = new MySqlConnection(connection); await mysql.OpenAsync(); new MySqlScript(mysql, sql).Execute();
    Check(await db.Set<SupervisionPolicy>().CountAsync() == 0, "actual migration upgrades existing schema with supervision safeguards");
    var faculty = new Faculty { Code = "TEST27", Name = "Khoa thử" };
    var major = new Major { Faculty = faculty, Code = "TEST27", Name = "Ngành thử" };
    var otherMajor = new Major { Faculty = faculty, Code = "OTHER27", Name = "Ngành khác" };
    var year = new AcademicYear { Code = "2026-2027", StartDate = DateTime.Today.AddDays(-30), EndDate = DateTime.Today.AddDays(90) };
    var term = new Term { AcademicYear = year, TermNo = 1, StartDate = year.StartDate, EndDate = year.EndDate };
    db.AddRange(major, otherMajor, term);
    foreach (var role in AppRoles.AllRoles) db.Roles.Add(new IdentityRole { Id = role, Name = role, NormalizedName = role.ToUpperInvariant() });
    foreach (var id in new[] { "admin", "staff", "unscoped", "l1", "l2", "l3", "l4", "l5", "l6", "inactive", "s1", "s2", "s3", "s4", "s5", "s6", "s7", "s8", "s9", "other" })
    {
        var role = id == "admin" ? AppRoles.Admin : id is "staff" or "unscoped" ? AppRoles.FacultyManager : id.StartsWith('l') || id == "inactive" ? AppRoles.Lecturer : AppRoles.Student;
        db.Users.Add(new ApplicationUser { Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), FullName = "TEST27_" + id,
            Major = id == "other" ? otherMajor : major, IsActive = id != "inactive", LecturerSpecialty = id == "l3" ? "Bảo mật" : "AI" });
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = role });
    }
    await db.SaveChangesAsync();
    var campaign = new Campaign { Code = "TEST27", Name = "Đợt thử", MajorId = major.Id, TermId = term.Id, Status = CampaignStatuses.Closed, CreatedByUserId = "admin", StartDate = year.StartDate, EndDate = year.EndDate };
    var otherCampaign = new Campaign { Code = "SECOND27", Name = "Đợt cùng học kỳ", MajorId = major.Id, TermId = term.Id, Status = CampaignStatuses.Closed, CreatedByUserId = "admin", StartDate = year.StartDate, EndDate = year.EndDate };
    db.AddRange(campaign, otherCampaign); await db.SaveChangesAsync();
    db.Add(new UserRoleScope { UserId = "staff", RoleId = AppRoles.FacultyManager, ScopeType = ScopeTypes.Campaign, CampaignId = campaign.Id });
    db.AddRange(new LecturerTermQuota { TermId = term.Id, LecturerUserId = "l1", Capacity = 1 }, new LecturerTermQuota { TermId = term.Id, LecturerUserId = "l2", Capacity = 2 }, new LecturerTermQuota { TermId = term.Id, LecturerUserId = "l3", Capacity = 1 });
    var ai = new Topic { CampaignId = campaign.Id, MajorId = major.Id, CreatedByUserId = "l1", Title = "TEST27_AI", Description = "Fixture", Specialty = "AI", ApprovalStatus = TopicApprovalStatuses.Approved };
    var security = new Topic { CampaignId = campaign.Id, MajorId = major.Id, CreatedByUserId = "l3", Title = "TEST27_SECURITY", Description = "Fixture", Specialty = "Bảo mật", ApprovalStatus = TopicApprovalStatuses.Approved };
    db.AddRange(ai, security); await db.SaveChangesAsync();
    db.AddRange(new TopicStudentAssignment { CampaignId = campaign.Id, StudentUserId = "s1", TopicId = ai.Id, Status = MatchStatus.Matched },
        new TopicStudentAssignment { CampaignId = campaign.Id, StudentUserId = "s2", TopicId = ai.Id, Status = MatchStatus.Matched },
        new TopicStudentAssignment { CampaignId = campaign.Id, StudentUserId = "s3", TopicId = security.Id, Status = MatchStatus.Matched },
        new LecturerCampaignAssignment { CampaignId = otherCampaign.Id, StudentUserId = "s6", LecturerUserId = "l1", Status = LecturerAssignmentStatuses.Assigned });
    await db.SaveChangesAsync(); return true;
});
var c1 = await Db(db => db.Campaigns.Where(c => c.Code == "TEST27").Select(c => c.Id).SingleAsync());
var c2 = await Db(db => db.Campaigns.Where(c => c.Code == "SECOND27").Select(c => c.Id).SingleAsync());
Check(await Service(s => s.SavePolicy("staff", c1, true, true, -1)) == null && await Service(s => s.SavePolicy("staff", c1, false, false, -1)) != null, "policy updates enforce scope and stale revision checks");
Check(await Service(s => s.SetQuota("unscoped", c1, "l1", 100)) != null && await Service(s => s.Assign("s1", c1, "s4", "l2", null)) != null, "service rejects non-manager and unscoped writes");
var preview = (await Service(s => s.Preview(c1)))!;
Check(preview.Rows.Count(r => r.LecturerId == "l2") == 2 && preview.Rows.Single(r => r.StudentId == "s3").LecturerId == "l3", "preview respects full author quota across campaigns and matches specialties");
Check(await Db(db => db.LecturerCampaignAssignments.CountAsync()) == 1 && await Db(db => db.Set<SupervisionAssignmentAudit>().CountAsync()) == 0, "preview performs no assignment or audit writes");
Check(await Service(s => s.SetQuota("staff", c1, "l1", 0)) != null, "quota cannot drop below load from another campaign in same term");

await app.StartAsync();
try
{
    using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() }) { BaseAddress = new Uri(app.Urls.Single()) };
    void Actor(string? actor) { client.DefaultRequestHeaders.Remove("X-Test-User"); if (actor is not null) client.DefaultRequestHeaders.Add("X-Test-User", actor); }
    async Task<HttpResponseMessage> Get(string? actor, string action) { Actor(actor); return await client.GetAsync($"/Profiles/{action}?campaignId={c1}"); }
    string Field(string html, string name) => WebUtility.HtmlDecode(Regex.Match(html, "name=\"" + name + "\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
    async Task<HttpResponseMessage> Post(string action, Dictionary<string, string> fields) => await client.PostAsync("/Profiles/" + action, new FormUrlEncodedContent(fields));
    Check((await Get(null, "SupervisionPreview")).StatusCode == HttpStatusCode.Unauthorized, "anonymous cannot see supervision suggestions");
    Check((await Get("s1", "SupervisionPreview")).StatusCode == HttpStatusCode.Forbidden && (await Get("l1", "Manage")).StatusCode == HttpStatusCode.Forbidden, "students and lecturers cannot use management routes");
    Check((await Get("unscoped", "SupervisionPreview")).StatusCode == HttpStatusCode.Forbidden, "manager outside campaign scope cannot see proposals");
    var response = await Get("staff", "Manage"); var html = await response.Content.ReadAsStringAsync();
    Check(response.StatusCode == HttpStatusCode.OK && html.Contains("preferTopicAuthor"), "management page renders policy, quota and assignment forms");
    response = await Get("staff", "SupervisionPreview"); html = await response.Content.ReadAsStringAsync();
    Check(response.StatusCode == HttpStatusCode.OK && html.Contains("TEST27_AI") && html.Contains("TEST27_l2"), "scoped staff can render proposed lecturer assignments");
    var csrf = Field(html, "__RequestVerificationToken"); var token = Field(html, "token");
    Check(csrf.Length > 0 && token.Length > 0, "apply form contains CSRF and signed proposal tokens");
    Check((await Post("ApplySupervision", new() { ["campaignId"] = c1.ToString(), ["token"] = token })).StatusCode == HttpStatusCode.BadRequest, "automatic apply requires CSRF token");
    Check((await Post("ApplySupervision", new() { ["campaignId"] = c1.ToString(), ["token"] = "forged", ["__RequestVerificationToken"] = csrf })).StatusCode == HttpStatusCode.BadRequest, "automatic apply rejects forged preview");
    await Db(async db => { db.UserRoleScopes.RemoveRange(db.UserRoleScopes.Where(s => s.UserId == "staff")); await db.SaveChangesAsync(); return true; });
    Check((await Post("ApplySupervision", new() { ["campaignId"] = c1.ToString(), ["token"] = token, ["__RequestVerificationToken"] = csrf })).StatusCode == HttpStatusCode.Forbidden, "apply rechecks revoked management scope");
    await Db(async db => { db.Add(new UserRoleScope { UserId = "staff", RoleId = AppRoles.FacultyManager, ScopeType = ScopeTypes.Campaign, CampaignId = c1 }); await db.SaveChangesAsync(); return true; });
    Check(await Service(s => s.SetQuota("staff", c1, "l2", 3)) == null && await Service(s => s.Apply("staff", c1, preview.Input.Fingerprint)) != null, "quota changes invalidate old automatic suggestions");
    await Service(s => s.SetQuota("staff", c1, "l2", 2));
    await Db(async db => { await db.Database.ExecuteSqlRawAsync("CREATE TRIGGER fail_supervision_audit BEFORE INSERT ON supervision_assignment_audits FOR EACH ROW SIGNAL SQLSTATE '45000' SET MESSAGE_TEXT = 'Fixture forced failure'"); return true; });
    var failed = false;
    try { await Service(s => s.Apply("staff", c1, preview.Input.Fingerprint)); } catch (DbUpdateException) { failed = true; }
    Check(failed && await Db(db => db.LecturerCampaignAssignments.CountAsync()) == 1 && await Db(db => db.Set<SupervisionAssignmentAudit>().CountAsync()) == 0, "audit failure rolls back all automatic assignments");
    await Db(async db => { await db.Database.ExecuteSqlRawAsync("DROP TRIGGER fail_supervision_audit"); return true; });
    var applied = await Task.WhenAll(Enumerable.Range(0, 2).Select(_ => Service(s => s.Apply("staff", c1, preview.Input.Fingerprint))));
    Check(applied.Count(e => e == null) == 1 && await Db(db => db.LecturerCampaignAssignments.CountAsync()) == 4 && await Db(db => db.Set<SupervisionAssignmentAudit>().CountAsync()) == 3, "concurrent apply saves exactly one batch and its audit history");
    Check(!(await Service(s => s.Preview(c1)))!.CanApply, "automatic apply preserves existing assignments on repeated preview");
    Check(await Service(s => s.Assign("staff", c1, "other", "l2", "Manual")) != null && await Service(s => s.Assign("staff", c1, "s4", "inactive", "Manual")) != null && await Service(s => s.Assign("staff", c1, "s4", "l4", "Manual")) != null, "manual assignment rejects wrong-major students, inactive lecturers and missing quota");
    await Service(s => s.SetQuota("staff", c1, "l4", 10)); await Service(s => s.SetQuota("staff", c1, "l5", 10));
    var sameStudent = await Task.WhenAll(Service(s => s.Assign("staff", c1, "s4", "l4", null)), Service(s => s.Assign("staff", c1, "s4", "l5", null)));
    Check(sameStudent.Count(e => e == null) == 1 && await Db(db => db.LecturerCampaignAssignments.CountAsync(a => a.CampaignId == c1 && a.StudentUserId == "s4")) == 1, "concurrent manual assignments to different lecturers cannot duplicate one student");
    var blocked = false;
    try { await Db(async db => { db.Add(new LecturerCampaignAssignment { CampaignId = c1, StudentUserId = "s4", LecturerUserId = "l1" }); await db.SaveChangesAsync(); return true; }); } catch (DbUpdateException) { blocked = true; }
    Check(blocked, "database unique key blocks duplicate active assignments even outside service");
    await Service(s => s.SetQuota("staff", c1, "l6", 1));
    var lastSlot = await Task.WhenAll(Service(s => s.Assign("admin", c1, "s5", "l6", null)), Service(s => s.Assign("admin", c2, "s7", "l6", null)));
    Check(lastSlot.Count(e => e == null) == 1 && await Db(db => db.LecturerCampaignAssignments.CountAsync(a => a.LecturerUserId == "l6" && a.Status == LecturerAssignmentStatuses.Assigned)) == 1, "last quota place is shared safely across concurrent campaigns in same term");
    Check(await Service(s => s.Assign("staff", c1, "s8", "l1", null)) != null && await Service(s => s.Assign("staff", c1, "s8", "l1", "Cán bộ xin ngoại lệ")) == null, "overload is blocked without reason and stored as pending exception with reason");
    var pending = await Db(db => db.LecturerCampaignAssignments.SingleAsync(a => a.StudentUserId == "s8"));
    Check(pending.Status == LecturerAssignmentStatuses.PendingException && await Db(db => db.LecturerCampaignAssignments.CountAsync(a => a.LecturerUserId == "l1" && a.Status == LecturerAssignmentStatuses.Assigned)) == 1, "pending exception does not count as active guidance");
    Check(await Service(s => s.ReviewException("staff", pending.Id, pending.Revision, true)) == null && await Service(s => s.ReviewException("staff", pending.Id, pending.Revision, false)) != null, "exception approval records decision once and rejects stale review");
    pending = await Db(db => db.LecturerCampaignAssignments.SingleAsync(a => a.Id == pending.Id));
    Check(pending.Status == LecturerAssignmentStatuses.ApprovedException && pending.ReviewedByUserId == "staff" && await Service(s => s.SetQuota("staff", c1, "l1", 1)) != null, "approved exception counts toward term load and quota reductions");
    Check(await Service(s => s.Adjust("staff", pending.Id, pending.Revision, "l4", "", false)) != null, "adjustment requires an explicit reason");
    Check(await Service(s => s.Adjust("staff", pending.Id, pending.Revision, "l4", "Đổi GV theo chuyên môn", false)) == null && await Service(s => s.Adjust("staff", pending.Id, pending.Revision, null, "Hủy phiên cũ", true)) != null, "reassignment increments revision and blocks stale cancellation");
    var changed = await Db(db => db.LecturerCampaignAssignments.SingleAsync(a => a.Id == pending.Id));
    Check(changed.LecturerUserId == "l4" && changed.Status == LecturerAssignmentStatuses.Assigned && await Db(db => db.Set<SupervisionAssignmentAudit>().AnyAsync(a => a.AssignmentId == changed.Id && a.PreviousLecturerId == "l1" && a.LecturerId == "l4" && a.Action == "REASSIGN")), "reassignment releases old load and records old/new lecturer and reason");
    Check(await Service(s => s.Adjust("staff", changed.Id, changed.Revision, null, "Hủy theo yêu cầu", true)) == null && await Service(s => s.Assign("staff", c1, "s8", "l4", null)) == null, "cancellation retains history and permits a new active assignment");
    var securityTopic = await Db(db => db.Topics.Where(t => t.Title == "TEST27_SECURITY").Select(t => t.Id).SingleAsync());
    await Db(async db => { db.Add(new TopicStudentAssignment { CampaignId = c1, StudentUserId = "s9", TopicId = securityTopic, Status = MatchStatus.Matched }); await db.SaveChangesAsync(); return true; });
    Check(await Service(s => s.Assign("staff", c1, "s9", "l4", null)) != null && await Service(s => s.Assign("staff", c1, "s9", "l4", "GV đã trao đổi chuyên môn và đồng ý")) == null, "manual specialty override requires and audits staff reason");
    response = await Get("staff", "Manage"); html = await response.Content.ReadAsStringAsync(); csrf = Field(html, "__RequestVerificationToken");
    Check(response.StatusCode == HttpStatusCode.OK && html.Contains("AdjustAssignment") && html.Contains("revision"), "management page renders adjustment and stale-form protection");
    var current = await Db(db => db.LecturerCampaignAssignments.SingleAsync(a => a.StudentUserId == "s9"));
    Check((await Post("AdjustAssignment", new() { ["id"] = current.Id.ToString(), ["revision"] = current.Revision.ToString(), ["reason"] = "Hủy qua HTTP", ["cancel"] = "true", ["__RequestVerificationToken"] = csrf })).StatusCode == HttpStatusCode.Redirect && await Db(db => db.LecturerCampaignAssignments.AnyAsync(a => a.Id == current.Id && a.Status == LecturerAssignmentStatuses.Cancelled)), "authorized HTTP adjustment cancels assignment and records history");
    var replacement = await Db(db => db.LecturerCampaignAssignments.SingleAsync(a => a.StudentUserId == "s8" && a.Status == LecturerAssignmentStatuses.Assigned));
    Check(await Service(s => s.Adjust("staff", replacement.Id, replacement.Revision, "l1", "Chuyển GV, xin duyệt vượt tải", false)) == null &&
        await Db(db => db.LecturerCampaignAssignments.AnyAsync(a => a.Id == replacement.Id && a.Status == LecturerAssignmentStatuses.PendingException)), "replacement into full lecturer becomes pending and does not silently bypass quota");
    response = await Get("staff", "Manage"); html = await response.Content.ReadAsStringAsync(); csrf = Field(html, "__RequestVerificationToken");
    replacement = await Db(db => db.LecturerCampaignAssignments.SingleAsync(a => a.Id == replacement.Id));
    Check((await Post("ReviewException", new() { ["id"] = replacement.Id.ToString(), ["revision"] = replacement.Revision.ToString(), ["approve"] = "false", ["__RequestVerificationToken"] = csrf })).StatusCode == HttpStatusCode.Redirect &&
        await Db(db => db.LecturerCampaignAssignments.AnyAsync(a => a.Id == replacement.Id && a.Status == LecturerAssignmentStatuses.RejectedException)) && await Service(s => s.Assign("staff", c1, "s8", "l4", null)) == null, "HTTP review rejects replacement exception and rejected history permits a new assignment");
    await Service(s => s.SetQuota("staff", c1, "l3", 2));
    response = await Get("staff", "SupervisionPreview"); html = await response.Content.ReadAsStringAsync(); csrf = Field(html, "__RequestVerificationToken"); token = Field(html, "token");
    Check((await Post("ApplySupervision", new() { ["campaignId"] = c1.ToString(), ["token"] = token, ["__RequestVerificationToken"] = csrf })).StatusCode == HttpStatusCode.Redirect &&
        await Db(db => db.LecturerCampaignAssignments.AnyAsync(a => a.StudentUserId == "s9" && a.LecturerUserId == "l3" && a.Status == LecturerAssignmentStatuses.Assigned)), "authorized HTTP apply persists the reviewed automatic suggestion");
    await Db(async db => { var campaign = await db.Campaigns.FindAsync(c1); campaign!.Status = CampaignStatuses.Archived; await db.SaveChangesAsync(); return true; });
    Check(await Service(s => s.SetQuota("staff", c1, "l4", 20)) != null && await Service(s => s.Assign("staff", c1, "s9", "l4", "Manual")) != null, "archived campaign blocks all supervision changes");
}
finally { await app.StopAsync(); }
Console.WriteLine($"All {checks} isolated migration/MySQL/HTTP checks passed.");

sealed class FixtureAuthentication(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder,
    UserManager<ApplicationUser> users) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var user = await users.FindByIdAsync(Request.Headers["X-Test-User"].ToString());
        if (user is null) return AuthenticateResult.NoResult();
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, user.Id), new(ClaimTypes.Name, user.UserName!) };
        claims.AddRange((await users.GetRolesAsync(user)).Select(r => new Claim(ClaimTypes.Role, r)));
        return AuthenticateResult.Success(new AuthenticationTicket(new ClaimsPrincipal(new ClaimsIdentity(claims, IdentityConstants.ApplicationScheme)), Scheme.Name));
    }
}
