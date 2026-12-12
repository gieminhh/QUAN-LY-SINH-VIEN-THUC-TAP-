using System.Net;
using System.Text.Json;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MySql.Data.MySqlClient;
using MySql.EntityFrameworkCore.Extensions;
int passed = 0;
void Check(bool ok, string label) { if(!ok) throw new Exception(label); Console.WriteLine("PASS " + label); passed++; }
var options = new CopyleaksOptions();
Check(!options.IsConfigured, "Integration disabled by default");
options.Enabled = true; options.Email = "fixture@example.test"; options.ApiKey = "fixture-key"; options.WebhookSecret = new string('s',32);
options.PublicBaseUrl = "http://localhost:5064";
Check(!options.IsConfigured, "Reject localhost callback URL");
options.PublicBaseUrl = "https://fixture.example.test";
Check(options.IsConfigured, "Require credentials, HTTPS callback and strong webhook secret");
Check(options.AcceptsToken("scan1",options.CallbackToken("scan1")) && !options.AcceptsToken("scan2",options.CallbackToken("scan1")) &&
    !options.AcceptsToken("scan1","forged"), "Callback token tied to exact scan ID");
var handler = new MockHandler();
var copyleaks = new CopyleaksClient(new HttpClient(handler),new MemoryCache(new MemoryCacheOptions()),Options.Create(options));
var storage = new TestStorage();
try {
var sample = storage.GetFullPath("fixture.pdf"); File.WriteAllText(sample,"local fixture, never sent to Internet");
await copyleaks.SubmitAsync("abc123",sample,"file.pdf",default);
var payload = handler.Payload!.RootElement; var props = payload.GetProperty("properties");
Check(props.GetProperty("sandbox").GetBoolean() && !props.GetProperty("indexing").GetProperty("copyleaksDb").GetBoolean(), "Sandbox explicit and shared indexing disabled");
Check(props.GetProperty("scanning").GetProperty("internet").GetBoolean() && !props.GetProperty("aiGeneratedText").GetProperty("detect").GetBoolean(), "Internet plagiarism scanning separate from AI text detection");
Check(props.GetProperty("webhooks").GetProperty("statusHeaders")[0][1].GetString() == options.CallbackToken("abc123"), "Callback secret sent in header, not URL");
Check(payload.GetProperty("base64").GetString() == Convert.ToBase64String(File.ReadAllBytes(sample)), "Upload sends exact file bytes to official API contract");
await copyleaks.SubmitAsync("abc123",sample,"file.pdf",default);
Check(handler.Logins == 1, "Cache login token between submissions");
var completed = JsonDocument.Parse("""
{"status":0,"results":{"score":{"aggregatedScore":23.45},"internet":[{"title":"Source <script>","url":"https://example.test/source","introduction":"Matched excerpt","matchedWords":120},{"title":"Unsafe link","url":"javascript:alert(1)","matchedWords":2}]}}
""").RootElement;
var parsed = PlagiarismService.ParseCompleted(completed);
Check(parsed.Score == 23.45m && parsed.Sources[0].Url == "https://example.test/source" && parsed.Sources[1].Url == null, "Parse provider score and reject executable source URLs");
bool rejected=false;
try { PlagiarismService.ParseCompleted(JsonDocument.Parse("{\"status\":0,\"results\":{\"score\":{\"aggregatedScore\":101}}}").RootElement); }
catch(InvalidDataException) { rejected=true; }
Check(rejected,"Reject out-of-range score rather than displaying invented result");
var connection=Environment.GetEnvironmentVariable("PLAGIARISM_CHECKS_MYSQL") ?? throw new Exception("Set local disposable *_test database");
var settings=new MySqlConnectionStringBuilder(connection);
if(settings.Server!="127.0.0.1" || !settings.Database.EndsWith("_test")) throw new Exception("Only disposable local *_test databases are allowed");
var services=new ServiceCollection();services.AddLogging();
services.AddDbContext<ApplicationDbContext>(o=>o.UseMySQL(connection));
services.AddIdentityCore<ApplicationUser>().AddRoles<IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
services.AddScoped<IUserScopeService,UserScopeService>();services.AddScoped<IWorkTaskService,WorkTaskService>();
services.AddScoped<IProgressReportService,ProgressReportService>();services.AddScoped<CampaignRulesService>();
services.AddSingleton<IFileStorageService>(storage);services.AddSingleton<ICopyleaksClient>(copyleaks);
services.AddSingleton<IOptions<CopyleaksOptions>>(Options.Create(options)); services.AddScoped<PlagiarismService>();
await using var provider=services.BuildServiceProvider();await using var scope=provider.CreateAsyncScope();
var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>(); var scans=scope.ServiceProvider.GetRequiredService<PlagiarismService>();
var attachment=await db.ReportAttachments.Include(f=>f.Report).ThenInclude(r=>r!.Assignment).ThenInclude(a=>a!.StudentProfile).FirstAsync();
var student=attachment.Report!.Assignment!.StudentProfile!.UserId;
var path=storage.GetFullPath(attachment.StorageKey);Directory.CreateDirectory(Path.GetDirectoryName(path)!);File.WriteAllText(path,"fictional local report fixture");
Check(await scans.Details("no-such-user",attachment.Id)==null,"Cannot read another user's file or scan");
var before=handler.Submits;
Check(!(await scans.Start(student,attachment.Id,false,default)).Success && handler.Submits==before,"No consent means no provider upload");
options.Enabled=false;
Check(!(await scans.Start(student,attachment.Id,true,default)).Success && handler.Submits==before,"Unconfigured provider never uploads or fabricates results");
options.Enabled=true;
var started=await scans.Start(student,attachment.Id,true,default);
Check(started.Success,"Authorized student submits file through mocked Copyleaks adapter");
var saved=await db.PlagiarismScans.AsNoTracking().SingleAsync(s=>s.AttachmentId==attachment.Id);
Check(saved.Status=="QUEUED" && saved.IsSandbox,"Persist provider scan ID, queue status and sandbox provenance");
Check(!(await scans.Start(student,attachment.Id,true,default)).Success && handler.Submits==before+1,"Duplicate click cannot spend a second scan");
Check(await scans.Receive(saved.Id,"completed",completed),"Authenticated callback result can complete queued scan");
Check((await scans.Details(student,attachment.Id))!.Scan!.SimilarityPercent==23.45m,"Report owner reads stored score and sources");
await scans.Receive(saved.Id,"error",JsonDocument.Parse("{\"status\":1}").RootElement);
Check((await scans.Details(student,attachment.Id))!.Scan!.Status=="COMPLETED","Late duplicate/error callback cannot overwrite success");
var second=await db.ReportAttachments.Include(f=>f.Report).ThenInclude(r=>r!.Assignment).ThenInclude(a=>a!.StudentProfile).FirstAsync(f=>f.Id!=attachment.Id);
var secondPath=storage.GetFullPath(second.StorageKey);Directory.CreateDirectory(Path.GetDirectoryName(secondPath)!);File.WriteAllText(secondPath,"second local fixture");
handler.FailDelivery=true;
var failed=await scans.Start(second.Report!.Assignment!.StudentProfile!.UserId,second.Id,true,default);
var uncertain=await db.PlagiarismScans.AsNoTracking().SingleAsync(s=>s.AttachmentId==second.Id);
Check(!failed.Success && uncertain.Status=="AWAITING","Ambiguous delivery waits for callback rather than creating new paid scan");
Check(!(await scans.Start(second.Report.Assignment.StudentProfile.UserId,second.Id,true,default)).Success,"Uncertain delivery cannot be automatically resubmitted");
Console.WriteLine($"{passed} plagiarism checks passed. No real provider requests.");
} finally {Directory.Delete(storage.Root,true);}
sealed class MockHandler : HttpMessageHandler {
 public int Logins, Submits; public bool FailDelivery; public JsonDocument? Payload;
 protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken ct) {
  if(request.RequestUri!.Host=="id.copyleaks.com") { Logins++;return new(HttpStatusCode.OK){Content=new StringContent("{\"access_token\":\"fixture-token\"}")}; }
  if(request.RequestUri.Host!="api.copyleaks.com" || request.Method!=HttpMethod.Put || request.Headers.Authorization?.Parameter!="fixture-token") throw new Exception("Unexpected API destination or authorization");
  Submits++;Payload=JsonDocument.Parse(await request.Content!.ReadAsStringAsync(ct));
  if(FailDelivery) throw new HttpRequestException("simulated interrupted connection");
  return new(HttpStatusCode.Created);
 }
}
sealed class TestStorage : IFileStorageService {
 public string Root {get;}=Directory.CreateTempSubdirectory("plagiarism-fixture-").FullName;
 public string GetFullPath(string key)=>Path.Combine(Root,key);
 public bool FileExists(string key)=>File.Exists(GetFullPath(key));
 public bool DeleteFile(string key){File.Delete(GetFullPath(key));return true;}
 public Task<(bool Success,string? StorageKey,string? ErrorMessage)> SaveFileAsync(IFormFile file,string folder)=>throw new NotSupportedException();
}
