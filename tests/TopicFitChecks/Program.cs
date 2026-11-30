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

var connection = Environment.GetEnvironmentVariable("TOPIC_FIT_TEST_MYSQL") ?? throw new Exception("Set TOPIC_FIT_TEST_MYSQL.");
var settings = new MySqlConnectionStringBuilder(connection);
if (settings.Server != "127.0.0.1" || settings.Port != 33328 || settings.Database != "issue28_test" || Environment.GetEnvironmentVariable("TOPIC_FIT_ALLOW_FIXTURES") != "1")
    throw new Exception("Only fresh disposable 127.0.0.1:33328/issue28_test is allowed.");
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { ApplicationName = typeof(TopicRecommendationsController).Assembly.GetName().Name });
builder.Logging.ClearProviders(); builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseMySQL(connection));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddScoped<IUserScopeService, UserScopeService>(); builder.Services.AddScoped<SupervisionService>();
builder.Services.AddSingleton(TimeProvider.System); builder.Services.AddSingleton<IDataProtectionProvider>(new EphemeralDataProtectionProvider());
builder.Services.AddAuthentication(o => { o.DefaultAuthenticateScheme = "Fixture"; o.DefaultChallengeScheme = "Fixture"; o.DefaultForbidScheme = "Fixture"; })
    .AddScheme<AuthenticationSchemeOptions, FixtureAuthentication>("Fixture", _ => { });
builder.Services.AddAuthorization(o => o.AddPolicy("RequireCampaignManager", p => p.RequireRole(AppRoles.Admin, AppRoles.TrainingManager, AppRoles.FacultyManager)));
builder.Services.AddControllersWithViews().AddApplicationPart(typeof(TopicRecommendationsController).Assembly);
await using var app = builder.Build(); app.UseAuthentication(); app.UseAuthorization();
app.MapControllerRoute("default", "{controller=TopicRecommendations}/{action=Index}/{id?}");
async Task<T> Db<T>(Func<ApplicationDbContext, Task<T>> action) { await using var scope = app.Services.CreateAsyncScope(); return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()); }
var checks = 0;
void Check(bool ok, string message) { if (!ok) throw new Exception(message); checks++; Console.WriteLine("PASS " + message); }
await Db(async db =>
{
    if (await db.Database.CanConnectAsync()) throw new Exception("Use a fresh disposable schema.");
    await db.Database.EnsureCreatedAsync();
    await db.Database.ExecuteSqlRawAsync("ALTER TABLE AspNetUsers DROP COLUMN gpa4");
    await db.Database.ExecuteSqlRawAsync("ALTER TABLE topics DROP COLUMN recommended_gpa4");
    await db.Database.ExecuteSqlRawAsync("CREATE TABLE __EFMigrationsHistory (MigrationId varchar(150) NOT NULL PRIMARY KEY, ProductVersion varchar(32) NOT NULL)");
    var sql = db.GetService<IMigrator>().GenerateScript("20261130034405_Issue36TaiLieuThucTap", "20261130090000_AddTopicFitGpa");
    await using var mysql = new MySqlConnection(connection); await mysql.OpenAsync(); new MySqlScript(mysql, sql).Execute();
    Check(await db.Users.CountAsync() == 0, "additive GPA migration runs on existing schema");
    var faculty = new Faculty { Code = "FIT", Name = "Khoa thử" };
    var major = new Major { Faculty = faculty, Code = "FIT", Name = "Ngành thử" };
    var otherMajor = new Major { Faculty = faculty, Code = "OTHER", Name = "Ngành khác" };
    var today = DateTime.UtcNow.AddHours(7).Date;
    var year = new AcademicYear { Code = "FIT2026", StartDate = today.AddDays(-10), EndDate = today.AddDays(30) };
    var term = new Term { AcademicYear = year, TermNo = 1, StartDate = year.StartDate, EndDate = year.EndDate };
    db.AddRange(major, otherMajor, term);
    foreach (var role in AppRoles.AllRoles) db.Roles.Add(new IdentityRole { Id = role, Name = role, NormalizedName = role.ToUpperInvariant() });
    foreach (var (id, role) in new[] { ("student", AppRoles.Student), ("other", AppRoles.Student), ("lecturer", AppRoles.Lecturer), ("admin", AppRoles.Admin) })
    {
        db.Users.Add(new ApplicationUser { Id = id, UserName = id, NormalizedUserName = id.ToUpperInvariant(), FullName = id, Major = major,
            Skills = id == "student" ? "C#, SQL" : null, Interests = id == "student" ? "AI" : null, Gpa4 = id == "student" ? 3.2m : id == "other" ? 1m : null });
        db.UserRoles.Add(new IdentityUserRole<string> { UserId = id, RoleId = role });
    }
    await db.SaveChangesAsync();
    var campaign = new Campaign { Code = "FIT", Name = "Đợt thử", MajorId = major.Id, TermId = term.Id, CreatedByUserId = "admin", Status = CampaignStatuses.Open, StartDate = year.StartDate, EndDate = year.EndDate };
    var closed = new Campaign { Code = "CLOSED", Name = "Đợt đóng", MajorId = major.Id, TermId = term.Id, CreatedByUserId = "admin", Status = CampaignStatuses.Closed, StartDate = year.StartDate, EndDate = year.EndDate };
    var expired = new Campaign { Code = "EXPIRED", Name = "Đợt quá hạn", MajorId = major.Id, TermId = term.Id, CreatedByUserId = "admin", Status = CampaignStatuses.Open, StartDate = today.AddDays(-5), EndDate = today.AddDays(-1) };
    db.AddRange(campaign, closed, expired); await db.SaveChangesAsync();
    Topic Topic(string title) => new() { Title = title, CampaignId = campaign.Id, MajorId = major.Id, Description = "Fixture", CreatedByUserId = "lecturer", ApprovalStatus = TopicApprovalStatuses.Approved, Status = TopicStatuses.Published, Technologies = "C#, SQL", Specialty = "AI", RecommendedGpa4 = 3m };
    var good = Topic("FIT_VISIBLE"); var missing = Topic("FIT_NO_DATA"); missing.Technologies = null; missing.Specialty = null; missing.RecommendedGpa4 = null;
    var hidden = Topic("SECRET_HIDDEN"); hidden.Status = TopicStatuses.Hidden;
    var pending = Topic("SECRET_PENDING"); pending.ApprovalStatus = TopicApprovalStatuses.Pending;
    var wrongMajor = Topic("SECRET_OTHER_MAJOR"); wrongMajor.MajorId = otherMajor.Id;
    var full = Topic("SECRET_FULL"); full.MaxStudents = 1;
    var closedTopic = Topic("SECRET_CLOSED"); closedTopic.CampaignId = closed.Id;
    var expiredTopic = Topic("SECRET_EXPIRED"); expiredTopic.CampaignId = expired.Id;
    var group = Topic("FIT_GROUP"); group.TopicType = TopicTypes.Group; group.MaxGroups = 2;
    var fullGroup = Topic("SECRET_FULL_GROUP"); fullGroup.TopicType = TopicTypes.Group; fullGroup.MaxGroups = 1;
    db.AddRange(good, missing, hidden, pending, wrongMajor, full, closedTopic, expiredTopic, group, fullGroup); await db.SaveChangesAsync();
    db.Add(new TopicStudentAssignment { CampaignId = campaign.Id, StudentUserId = "other", TopicId = full.Id, Status = MatchStatus.Matched });
    db.Add(new TopicAssignmentGroup { TopicId = fullGroup.Id, GroupName = "Full" });
    await db.SaveChangesAsync(); return true;
});
var majorId = await Db(db => db.Users.Where(u => u.Id == "student").Select(u => u.MajorId).SingleAsync());
await app.StartAsync();
try
{
    using var client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = new CookieContainer() }) { BaseAddress = new Uri(app.Urls.Single()) };
    void Actor(string? actor) { client.DefaultRequestHeaders.Remove("X-Test-User"); if (actor != null) client.DefaultRequestHeaders.Add("X-Test-User", actor); }
    async Task<HttpResponseMessage> Get(string? actor, string path) { Actor(actor); return await client.GetAsync(path); }
    Check((await Get(null, "/TopicRecommendations")).StatusCode == HttpStatusCode.Unauthorized, "anonymous cannot view personalized recommendations");
    Check((await Get("lecturer", "/TopicRecommendations")).StatusCode == HttpStatusCode.Forbidden, "lecturer cannot use student's personalized page");
    var response = await Get("student", "/TopicRecommendations?studentId=other"); var html = await response.Content.ReadAsStringAsync();
    Check(response.StatusCode == HttpStatusCode.OK && html.Contains("FIT_VISIBLE") && html.Contains("100/100"), "page scores authenticated student's profile, ignoring forged student identity");
    Check(!html.Contains("SECRET_"), "hidden, unapproved, wrong-major, closed, expired and full topics are filtered");
    Check(html.Contains("FIT_GROUP") && html.Contains("FIT_NO_DATA"), "group availability and topics without scoring data are handled");
    Check(html.Contains("0/3") && html.Contains("3/3"), "page explains data coverage and missing criteria");
    Check(await Db(db => db.TopicStudentAssignments.CountAsync()) == 1 && await Db(db => db.StudentTopicPreferences.CountAsync()) == 0, "recommendations never write matches or preferences");
    response = await Get("student", "/Profiles/Index"); html = await response.Content.ReadAsStringAsync();
    var csrf = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]*)\"").Groups[1].Value);
    Dictionary<string,string> Profile(string gpa, string scale) => new() { ["Gpa"] = gpa, ["GpaScale"] = scale, ["MajorId"] = majorId.ToString()!, ["Skills"] = "C#, SQL", ["Interests"] = "AI", ["userId"] = "other", ["__RequestVerificationToken"] = csrf };
    response = await client.PostAsync("/Profiles/Index", new FormUrlEncodedContent(Profile("8", "10")));
    Check(response.StatusCode == HttpStatusCode.Redirect && await Db(db => db.Users.Where(u => u.Id == "student").Select(u => u.Gpa4).SingleAsync()) == 3.2m &&
        await Db(db => db.Users.Where(u => u.Id == "other").Select(u => u.Gpa4).SingleAsync()) == 1m, "profile converts GPA from scale ten and only updates authenticated user");
    response = await client.PostAsync("/Profiles/Index", new FormUrlEncodedContent(Profile("5", "4")));
    Check(response.StatusCode == HttpStatusCode.OK && await Db(db => db.Users.Where(u => u.Id == "student").Select(u => u.Gpa4).SingleAsync()) == 3.2m, "GPA above selected scale is rejected without changing stored profile");
    response = await client.PostAsync("/Profiles/Index", new FormUrlEncodedContent(Profile("2", "0")));
    Check(response.StatusCode == HttpStatusCode.OK && await Db(db => db.Users.Where(u => u.Id == "student").Select(u => u.Gpa4).SingleAsync()) == 3.2m, "invalid scale cannot cause divide-by-zero or profile mutation");
    await Db(async db => { var user = await db.Users.FindAsync("student"); user!.Gpa4 = null; user.Skills = null; user.Interests = null; await db.SaveChangesAsync(); return true; });
    html = await (await Get("student", "/TopicRecommendations")).Content.ReadAsStringAsync();
    Check(html.Contains("0/3") && !html.Contains("100/100"), "empty profile produces no fabricated suitability score");
    await Db(async db => { var user = await db.Users.FindAsync("student"); user!.IsActive = false; await db.SaveChangesAsync(); return true; });
    Check((await Get("student", "/TopicRecommendations")).StatusCode == HttpStatusCode.Forbidden, "deactivated student cannot view recommendations with stale cookie");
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
