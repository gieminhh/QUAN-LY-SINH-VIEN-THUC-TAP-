using System.Net;
using System.Security.Claims;
using System.Text.Json;
using InternshipManagement.TestFixtures;
using InternshipManagement.Web.Controllers;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using MySql.Data.MySqlClient;
using MySql.EntityFrameworkCore.Extensions;

var connection = Environment.GetEnvironmentVariable("SIMILARITY_TEST_MYSQL") ?? throw new Exception("Set SIMILARITY_TEST_MYSQL.");
var settings = new MySqlConnectionStringBuilder(connection);
if (settings.Server != "127.0.0.1" || settings.Port != 33319 || settings.Database != "issue19_tests")
    throw new Exception("Only disposable 127.0.0.1:33319/issue19_tests is supported.");
var builder = WebApplication.CreateBuilder(args);
builder.Logging.ClearProviders();
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseMySQL(connection));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddScoped<IUserScopeService, UserScopeService>();
builder.Services.AddScoped<ReportSimilarityService>();
builder.Services.AddSingleton(TimeProvider.System);
var config = new CopyleaksOptions { Enabled = true, Sandbox = true, Email = "fixture@example.test", ApiKey = "fixture-key",
    PublicBaseUrl = "https://reports.example.test", WebhookSecret = new string('s', 32) };
builder.Services.AddSingleton<IOptions<CopyleaksOptions>>(Options.Create(config));
var handler = new MockCopyleaks();
using var cache = new MemoryCache(new MemoryCacheOptions());
using var http = new HttpClient(handler);
builder.Services.AddSingleton<ICopyleaksClient>(new CopyleaksClient(http, cache, Options.Create(config)));
await using var app = builder.Build();
async Task<T> Db<T>(Func<ApplicationDbContext, Task<T>> action) { await using var scope = app.Services.CreateAsyncScope(); return await action(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()); }
async Task<T> Call<T>(Func<ReportSimilarityService, Task<T>> action) { await using var scope = app.Services.CreateAsyncScope(); return await action(scope.ServiceProvider.GetRequiredService<ReportSimilarityService>()); }
var passed = 0;
void Check(bool ok, string message) { if (!ok) throw new Exception("FAIL " + message); passed++; Console.WriteLine("PASS " + message); }
const string student = "test19-s1", second = "test19-s2", lecturer = "test19-gv", unrelated = "test19-other", manager = "test19-manager", unscoped = "test19-unscoped";
if (args.Contains("--prepare"))
{
    await Db(async db => { await db.Database.EnsureCreatedAsync(); return true; });
    await DbInitializer.SeedAsync(app.Services);
    await using var scope = app.Services.CreateAsyncScope();
    var db = scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var users = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
    var major = await db.Majors.OrderBy(m => m.Id).FirstAsync(); var term = await db.Terms.OrderBy(t => t.Id).FirstAsync();
    foreach (var (userId, role) in new[] { (student, AppRoles.Student), (second, AppRoles.Student), (lecturer, AppRoles.Lecturer),
        (unrelated, AppRoles.Lecturer), (manager, AppRoles.FacultyManager), (unscoped, AppRoles.FacultyManager) })
    {
        var user = new ApplicationUser { Id = userId, UserName = userId, Email = userId + "@isolated.example", FullName = userId, MajorId = major.Id, IsActive = true, EmailConfirmed = true };
        var created = await users.CreateAsync(user, "Test19@123");
        if (!created.Succeeded) throw new Exception(string.Join(",", created.Errors.Select(e => e.Description)));
        await users.AddToRoleAsync(user, role);
    }
    var c = new Campaign { Code = "TEST19", Name = "Đợt kiểm thử tương đồng", TermId = term.Id, MajorId = major.Id,
        Kind = CampaignKinds.Project, Status = CampaignStatuses.Open, CreatedByUserId = manager };
    var other = new Campaign { Code = "TEST19_OTHER", Name = "Đợt ngoài phạm vi", TermId = term.Id, MajorId = major.Id,
        Kind = CampaignKinds.Project, Status = CampaignStatuses.Open, CreatedByUserId = manager };
    db.AddRange(c, other); await db.SaveChangesAsync();
    db.AddRange(new CampaignParticipant { CampaignId = c.Id, StudentId = student }, new CampaignParticipant { CampaignId = c.Id, StudentId = second });
    db.Add(new LecturerCampaignAssignment { CampaignId = c.Id, StudentUserId = student, LecturerUserId = lecturer });
    var roleId = await db.Roles.Where(r => r.Name == AppRoles.FacultyManager).Select(r => r.Id).SingleAsync();
    db.Add(new UserRoleScope { UserId = manager, RoleId = roleId, ScopeType = ScopeTypes.Campaign, CampaignId = c.Id, GrantedByUserId = manager });
    await db.SaveChangesAsync();
    Console.WriteLine("Prepared isolated fixture. Apply the new-table upgrade script before running checks."); return;
}

var campaign = await Db(db => db.Campaigns.Where(c => c.Code == "TEST19").Select(c => c.Id).SingleAsync());
var otherCampaign = await Db(db => db.Campaigns.Where(c => c.Code == "TEST19_OTHER").Select(c => c.Id).SingleAsync());
Task<SimilarityAction> Upload(string actor, string name, bool allow = false, bool rights = true, ulong? c = null, byte[]? data = null, string filename = "report.pdf") =>
    Call(s => s.Upload(actor, new SimilarityUploadForm { CampaignId = c ?? campaign, Title = name, HasDocumentRights = rights,
        AllowExternalScan = allow, File = SimilarityFixtures.File(data ?? SimilarityFixtures.Pdf(name), filename) }));
Task<SimilarityAction> Start(ulong id, string actor = student, bool consent = true) => Call(s => s.Start(actor, id, consent));
Task<ReportSimilarityScan> Scan(ulong id) => Db(db => db.Set<ReportSimilarityScan>().AsNoTracking().SingleAsync(s => s.ReportId == id));
JsonElement Completed(string id, decimal score = 23.45m) => JsonSerializer.SerializeToElement(new { status = 0, scannedDocument = new { scanId = id },
    results = new { score = new { aggregatedScore = score }, internet = new[] { new { title = "Source <script>bad</script>", url = "https://example.test/source", introduction = "<img onerror=bad>", matchedWords = 20 } } } });

Check(!(await Upload(lecturer, "staff upload")).Success, "only students upload their own reports");
Check(!(await Upload(student, "wrong campaign", c: otherCampaign)).Success, "cannot upload outside registered campaign");
Check(!(await Upload(student, "rights missing", rights: false)).Success, "upload requires document rights confirmation");
Check(!(await Upload(student, "fake", data: "%PDF-1.4 fake"u8.ToArray())).Success, "spoofed PDF rejected");
Check(!(await Upload(student, "oversized", data: new byte[15 * 1024 * 1024 + 1])).Success, "oversized file rejected");
var uploaded = await Upload(student, "Report one"); Check(uploaded.Success, "student stores a report without sending it externally");
var id = uploaded.ReportId!.Value;
Check(handler.Submits == 0 && !await Db(db => db.Set<ReportSimilarityScan>().AnyAsync()), "upload creates neither provider request nor fake result");
Check(!(await Upload(student, "Report one")).Success, "same content in same owner's campaign cannot create duplicate paid scan targets");
var model = await Call(s => s.Details(student, id));
Check(model is not null && !model.CanScan && model.Report.Scan is null && model.Report.PermissionHistory.Count == 1, "private report defaults to no external permission with audit");
Check(!(await Start(id)).Success && handler.Submits == 0, "owner must grant document permission before upload to provider");
Check((await Call(s => s.Details(second, id))) is null && (await Call(s => s.Details(unrelated, id))) is null &&
    (await Call(s => s.Details(unscoped, id))) is null, "other student, unrelated lecturer and unscoped manager cannot read report");
Check(await Call(async s => await (await s.VisibleTo(lecturer)).AnyAsync(r => r.Id == id)) &&
    await Call(async s => await (await s.VisibleTo(manager)).AnyAsync(r => r.Id == id)), "current supervisor and scoped manager can access report");
Check(!(await Call(s => s.SetPermission(manager, id, 0, true))).Success, "manager cannot grant permission on behalf of owner");
Check((await Call(s => s.SetPermission(student, id, 0, true))).Success, "owner grants explicit external-scan permission");
Check(!(await Call(s => s.SetPermission(student, id, 0, false))).Success, "stale permission form rejected");
Check(!(await Start(id, consent: false)).Success && handler.Submits == 0, "each send additionally requires actor consent");
config.Enabled = false;
Check(!(await Start(id)).Success && handler.Submits == 0, "disabled provider never sends or fabricates a score"); config.Enabled = true;
Check(!(await Start(id, actor: unrelated)).Success && handler.Submits == 0, "outside reviewer cannot send owner's file");
var sent = await Task.WhenAll(Start(id, actor: lecturer), Start(id, actor: manager));
Check(sent.Count(r => r.Success) == 1 && handler.Submits == 1, "concurrent send buttons create one provider request");
var scan = await Scan(id);
Check(scan.Status == SimilarityScanStatuses.Queued && scan.IsSandbox && scan.OwnerPermissionRevision == 1 && scan.SimilarityPercent is null,
    "queued scan preserves sandbox provenance, permission revision and absent score");
Check(!(await Start(id)).Success && handler.Submits == 1, "repeat scan cannot consume another submission");
Check((await Call(s => s.SetPermission(student, id, 1, false))).Success, "owner can revoke future sends while existing scan finishes");

await using (var scope = app.Services.CreateAsyncScope())
{
    var controller = new ReportSimilarityController(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(), scope.ServiceProvider.GetRequiredService<ReportSimilarityService>(), Options.Create(config));
    void As(string actor) => controller.ControllerContext = new ControllerContext { HttpContext = new DefaultHttpContext { User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor)], "test")) } };
    As(unrelated); Check(await controller.Download(id) is NotFoundResult, "download blocks unrelated users");
    As(student); var file = await controller.Download(id) as FileContentResult;
    Check(file is not null && file.FileContents.SequenceEqual(SimilarityFixtures.Pdf("Report one")), "owner downloads exact immutable report bytes");
    controller.Request.Headers["X-Copyleaks-Token"] = "forged";
    Check(await controller.Callback(scan.Id, "completed", Completed(scan.Id)) is UnauthorizedResult, "forged callback token rejected");
    controller.Request.Headers["X-Copyleaks-Token"] = config.CallbackToken(scan.Id);
    Check(await controller.Callback(scan.Id, "completed", Completed(new string('b', 32))) is BadRequestObjectResult, "callback body must match signed scan ID");
    Check(await controller.Callback(scan.Id, "completed", Completed(scan.Id)) is OkResult, "valid signed callback stores result");
}
scan = await Scan(id);
Check(scan.Status == SimilarityScanStatuses.Completed && scan.SimilarityPercent == 23.45m && (await Call(s => s.Details(student, id)))!.Sources.Count == 1,
    "owner sees actual callback score and Internet sources even after revoking future sends");
await Call(s => s.Receive(scan.Id, "error", JsonSerializer.SerializeToElement(new { status = 1 })));
await Call(s => s.Receive(scan.Id, "completed", Completed(scan.Id, 99m)));
Check((await Scan(id)).SimilarityPercent == 23.45m, "duplicate or late callbacks cannot overwrite completed result");

// A deterministic rejection before acceptance can be retried, using the same provider ID.
uploaded = await Upload(student, "Retry fixture", true); id = uploaded.ReportId!.Value; handler.Mode = "reject";
Check(!(await Start(id)).Success && (await Scan(id)).Status == SimilarityScanStatuses.Failed, "provider 400 is a visible submission failure with no fake score");
var retryId = (await Scan(id)).Id; config.Sandbox = false;
Check(!(await Start(id)).Success, "sandbox result cannot silently become a live paid scan"); config.Sandbox = true;
handler.Mode = "ok";
Check((await Start(id)).Success && (await Scan(id)).Id == retryId && handler.LastScanId == retryId, "retry uses original provider ID");

uploaded = await Upload(student, "Uncertain fixture", true); id = uploaded.ReportId!.Value; handler.Mode = "timeout";
Check(!(await Start(id)).Success && (await Scan(id)).Status == SimilarityScanStatuses.Awaiting, "ambiguous network failure waits for callback without automatic resend");
var submits = handler.Submits;
Check(!(await Start(id)).Success && handler.Submits == submits, "uncertain delivery cannot create a second charged request");
handler.Mode = "ok"; scan = await Scan(id);
Check(await Call(s => s.Receive(scan.Id, "error", JsonSerializer.SerializeToElement(new { status = 1 }))), "authenticated provider error is recorded");
Check((await Scan(id)).Status == SimilarityScanStatuses.ProviderError && !(await Start(id)).Success, "provider-processing error requires reconciliation rather than a new scan");

uploaded = await Upload(student, "Server failure fixture", true); id = uploaded.ReportId!.Value; handler.Mode = "server";
Check(!(await Start(id)).Success && (await Scan(id)).Status == SimilarityScanStatuses.Awaiting, "server failure after submission is also treated as uncertain");
handler.Mode = "ok";
uploaded = await Upload(student, "Fast callback fixture", true); id = uploaded.ReportId!.Value;
handler.DuringSubmit = async scanId => { await Call(s => s.Receive(scanId, "completed", Completed(scanId))); };
Check((await Start(id)).Success && (await Scan(id)).Status == SimilarityScanStatuses.Completed, "callback arriving before submit response cannot be overwritten with queued status");
handler.DuringSubmit = null;

uploaded = await Upload(student, "Word fixture", true, data: SimilarityFixtures.Docx(), filename: "report.docx");
Check(uploaded.Success && (await Start(uploaded.ReportId!.Value)).Success && handler.LastExtension == ".docx", "Word document bytes reach the provider adapter");
uploaded = await Upload(second, "Second student's report", true);
Check(uploaded.Success && await Call(s => s.Details(lecturer, uploaded.ReportId!.Value)) is null, "supervisor cannot access another student's report in same campaign without assignment");

await Db(async db => { var a = await db.LecturerCampaignAssignments.SingleAsync(a => a.StudentUserId == student); a.Status = LecturerAssignmentStatuses.Cancelled; await db.SaveChangesAsync(); return true; });
Check(await Call(s => s.Details(lecturer, id)) is null && !(await Start(id, actor: lecturer)).Success, "removed supervision immediately revokes access to report and result");
await Db(async db => { var u = await db.Users.SingleAsync(u => u.Id == manager); u.IsActive = false; await db.SaveChangesAsync(); return true; });
Check(await Call(async s => await (await s.VisibleTo(manager)).CountAsync()) == 0, "inactive manager cannot read reports despite stored scope");
await Db(async db => { var u = await db.Users.SingleAsync(u => u.Id == manager); u.IsActive = true;
    db.UserRoles.Remove(await db.UserRoles.SingleAsync(r => r.UserId == manager));
    db.UserRoles.Add(new IdentityUserRole<string> { UserId = manager, RoleId = await db.Roles.Where(r => r.Name == AppRoles.TrainingManager).Select(r => r.Id).SingleAsync() });
    await db.SaveChangesAsync(); return true; });
Check(await Call(async s => await (await s.VisibleTo(manager)).CountAsync()) == 0, "scope from a removed role does not grant access through a different manager role");
await Db(async db => { db.UserRoles.Remove(await db.UserRoles.SingleAsync(r => r.UserId == manager));
    db.UserRoles.Add(new IdentityUserRole<string> { UserId = manager, RoleId = await db.Roles.Where(r => r.Name == AppRoles.FacultyManager).Select(r => r.Id).SingleAsync() });
    var a = await db.LecturerCampaignAssignments.SingleAsync(a => a.StudentUserId == student); a.Status = LecturerAssignmentStatuses.Assigned;
    await db.SaveChangesAsync(); return true; });
Console.WriteLine($"All {passed} report-similarity checks passed. Provider HTTP was mocked; no report left this computer.");

sealed class MockCopyleaks : HttpMessageHandler
{
    public int Submits;
    public string Mode = "ok";
    public string? LastScanId, LastExtension;
    public Func<string, Task>? DuringSubmit;
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.RequestUri!.Host == "id.copyleaks.com") return new(HttpStatusCode.OK) { Content = new StringContent("{\"access_token\":\"fixture-token\"}") };
        if (request.RequestUri.Host != "api.copyleaks.com" || request.Method != HttpMethod.Put || request.Headers.Authorization?.Parameter != "fixture-token")
            throw new Exception("Unexpected outbound destination or credential.");
        Interlocked.Increment(ref Submits);
        LastScanId = request.RequestUri.Segments.Last();
        using var payload = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(cancellationToken));
        LastExtension = Path.GetExtension(payload.RootElement.GetProperty("filename").GetString());
        if (DuringSubmit is not null) await DuringSubmit(LastScanId);
        if (Mode == "timeout") throw new HttpRequestException("Simulated interrupted connection.");
        return new(Mode == "reject" ? HttpStatusCode.BadRequest : Mode == "server" ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.Created);
    }
}
