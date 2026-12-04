using System.Text.Json;
using System.Text.Json.Serialization;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.Services.Matching;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using MySql.EntityFrameworkCore.Extensions;

var connection = Environment.GetEnvironmentVariable("MATCHING_SCENARIO_MYSQL") ?? throw new Exception("Set MATCHING_SCENARIO_MYSQL.");
var settings = new MySqlConnectionStringBuilder(connection);
if (settings.Server != "127.0.0.1" || settings.Port != 33329 || settings.Database != "issue29_test" || Environment.GetEnvironmentVariable("MATCHING_SCENARIO_ALLOW_FIXTURES") != "1")
    throw new Exception("Only fresh disposable 127.0.0.1:33329/issue29_test is allowed.");
var builder = WebApplication.CreateBuilder(Array.Empty<string>());
builder.Logging.ClearProviders();
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseMySQL(connection));
builder.Services.AddIdentity<ApplicationUser, IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddScoped<IUserScopeService, UserScopeService>();
builder.Services.AddScoped<TopicAssignmentService>(); builder.Services.AddScoped<ParticipationService>();
await using var app = builder.Build(); // No production startup, seed, or HTTP server.
async Task<T> Db<T>(Func<ApplicationDbContext,Task<T>> f) { await using var scope=app.Services.CreateAsyncScope(); return await f(scope.ServiceProvider.GetRequiredService<ApplicationDbContext>()); }
async Task<T> Service<T>(Func<TopicAssignmentService,Task<T>> f) { await using var scope=app.Services.CreateAsyncScope(); return await f(scope.ServiceProvider.GetRequiredService<TopicAssignmentService>()); }
async Task<T> Participation<T>(Func<ParticipationService,Task<T>> f) { await using var scope=app.Services.CreateAsyncScope(); return await f(scope.ServiceProvider.GetRequiredService<ParticipationService>()); }
var checks=new List<object>(); var evidence=new List<object>();
void Check(bool ok,string name,string explanation) { if(!ok) throw new Exception(name+": "+explanation); checks.Add(new { Name=name, Passed=true, Explanation=explanation }); Console.WriteLine("PASS "+name); }
await Db(async db =>
{
    if(await db.Database.CanConnectAsync()) throw new Exception("Use a fresh disposable schema.");
    await db.Database.EnsureCreatedAsync();
    foreach(var role in new[]{AppRoles.Admin,AppRoles.Student,AppRoles.Lecturer}) db.Roles.Add(new IdentityRole {Id=role,Name=role,NormalizedName=role.ToUpperInvariant()});
    foreach(var (id,role) in new[]{("admin",AppRoles.Admin),("guide",AppRoles.Lecturer)})
    {
        db.Users.Add(new ApplicationUser {Id=id,UserName=id,NormalizedUserName=id.ToUpperInvariant(),FullName=id});
        db.UserRoles.Add(new IdentityUserRole<string>{UserId=id,RoleId=role});
    }
    var year=new AcademicYear {Code="SCENARIO2026",StartDate=DateTime.Today.AddDays(-30),EndDate=DateTime.Today.AddDays(30)};
    db.Add(new Term {AcademicYear=year,TermNo=1,StartDate=year.StartDate,EndDate=year.EndDate});
    db.Add(new Faculty {Code="SCENARIO",Name="Synthetic fixture faculty"}); await db.SaveChangesAsync();return true;
});
async Task<Fixture> Setup(string code,int? capacity,NoPreferencePolicy policy=NoPreferencePolicy.LeaveUnassigned,MatchingOrder order=MatchingOrder.RegistrationTime,int? seed=null,bool second=false)
{
    return await Db(async db =>
    {
        var major=new Major {Code=code,Name=code,FacultyId=await db.Faculties.Select(x=>x.Id).SingleAsync()};db.Add(major);await db.SaveChangesAsync();
        var students=Enumerable.Range(1,3).Select(i=>code+"-s"+i).ToList();
        foreach(var id in students){db.Users.Add(new ApplicationUser{Id=id,UserName=id,NormalizedUserName=id.ToUpperInvariant(),FullName=id,MajorId=major.Id});db.UserRoles.Add(new IdentityUserRole<string>{UserId=id,RoleId=AppRoles.Student});}
        var campaign=new Campaign {Code=code,Name=code,MajorId=major.Id,TermId=await db.Terms.Select(t=>t.Id).SingleAsync(),CreatedByUserId="admin",Status=CampaignStatuses.Closed,
            StartDate=DateTime.Today.AddDays(-30),EndDate=DateTime.Today.AddDays(30),MatchingOrder=order,NoPreferencePolicy=policy,RandomSeed=seed};
        db.Add(campaign);await db.SaveChangesAsync();
        var topic=new Topic {CampaignId=campaign.Id,MajorId=major.Id,Title=code+"-T1",Description="Synthetic fixture",CreatedByUserId="guide",ApprovalStatus=TopicApprovalStatuses.Approved,Status=TopicStatuses.Published,MaxStudents=capacity};
        db.Add(topic);await db.SaveChangesAsync();
        ulong? secondId=null;
        if(second){var t2=new Topic {CampaignId=campaign.Id,MajorId=major.Id,Title=code+"-T2",Description="Synthetic fixture",CreatedByUserId="guide",ApprovalStatus=TopicApprovalStatuses.Approved,Status=TopicStatuses.Published,MaxStudents=1};db.Add(t2);await db.SaveChangesAsync();secondId=t2.Id;}
        return new Fixture(campaign.Id,topic.Id,secondId,students);
    });
}
async Task Prefs(Fixture f,IEnumerable<string>? students=null) => await Db(async db =>
{
    foreach(var id in students??f.Students) db.Add(new StudentTopicPreference{StudentId=id,TopicId=f.TopicId,Priority=1,CreatedAt=new DateTime(2026,11,25,8,0,0)});
    await db.SaveChangesAsync();return true;
});
async Task<List<TopicStudentAssignment>> Rows(Fixture f) => await Db(db=>db.TopicStudentAssignments.AsNoTracking().Where(a=>a.CampaignId==f.CampaignId).OrderBy(a=>a.StudentUserId).ToListAsync());
async Task Run(Fixture f) => await Service(async s=>{await s.RunMatchingAsync(f.CampaignId);return true;});

foreach(var cap in new[]{0,1,3})
{
    var f=await Setup("capacity"+cap,cap);await Prefs(f);await Run(f);var rows=await Rows(f);
    var replay=GreedyMatcher.Match(f.Students,f.Students.ToDictionary(s=>s,_=>new List<ulong>{f.TopicId}),new Dictionary<ulong,int>{[f.TopicId]=cap});
    Check(rows.Count(a=>a.Status==MatchStatus.Matched)==cap,"capacity-"+cap,"Chỉ ghép tối đa số chỗ 0/1/nhiều đã khai báo.");
    Check(rows.Where(a=>a.Status==MatchStatus.Matched).Select(a=>a.StudentUserId).SequenceEqual(replay.Matches.Select(m=>m.StudentId)),"trace-replay-"+cap,"Replay cùng đầu vào phải khớp kết quả ghi CSDL.");
    if(cap==1) Check(rows.Single(a=>a.Status==MatchStatus.Matched).StudentUserId==f.Students[0],"equal-registration-time","Thời điểm đăng ký bằng nhau: mã sinh viên tăng dần phá hòa.");
    evidence.Add(new {Case="capacity-"+cap,Explanation="Replay đã đối chiếu với kết quả service/MySQL.",Results=rows.Select(a=>new{Student=a.StudentUserId,a.TopicId,a.Status}),Trace=replay.Trace});
}
foreach(var policy in Enum.GetValues<NoPreferencePolicy>())
{
    var f=await Setup("no-pref-"+(int)policy,1,policy,seed:42);await Run(f);var rows=await Rows(f);
    var expected=policy==NoPreferencePolicy.ManualByAdmin?MatchStatus.PendingManual:MatchStatus.Unmatched;
    Check(rows.Count(a=>a.Status==MatchStatus.Matched)==(policy==NoPreferencePolicy.RandomFill?1:0) && rows.Where(a=>a.Status!=MatchStatus.Matched).All(a=>a.Status==expected),
        "no-preferences-"+policy,"Không có nguyện vọng: áp dụng đúng chính sách đợt, không tạo thêm chỗ.");
    evidence.Add(new{Case="no-preferences-"+policy,Explanation="Chính sách no_preference_policy được xử lý ở service, sau bước Greedy.",Results=rows.Select(a=>new{Student=a.StudentUserId,a.TopicId,a.Status})});
}
var preserved=await Setup("preserved",1,second:true);await Prefs(preserved);
await Db(async db=>
{
    db.Add(new TopicStudentAssignment{CampaignId=preserved.CampaignId,StudentUserId=preserved.Students[0],TopicId=preserved.TopicId,Status=MatchStatus.Matched,IsLocked=true});
    db.Add(new StudentTopicPreference{StudentId=preserved.Students[2],TopicId=preserved.SecondTopicId!.Value,Priority=2});await db.SaveChangesAsync();return true;
});
await Run(preserved);var kept=await Rows(preserved);
Check(kept.Single(a=>a.StudentUserId==preserved.Students[0]).IsLocked && kept.Single(a=>a.StudentUserId==preserved.Students[0]).TopicId==preserved.TopicId,"preserve-locked-pair","Cặp đã chốt được giữ nguyên và chiếm chỉ tiêu.");
Check(kept.Single(a=>a.StudentUserId==preserved.Students[1]).Status==MatchStatus.Unmatched && kept.Single(a=>a.StudentUserId==preserved.Students[2]).TopicId==preserved.SecondTopicId,"preference-fallback","Lựa chọn đầu đầy: chuyển lựa chọn kế tiếp còn chỗ, không vượt hạn mức.");
await Run(preserved);var again=await Rows(preserved);
Check(kept.Select(a=>(a.StudentUserId,a.TopicId,a.Status)).SequenceEqual(again.Select(a=>(a.StudentUserId,a.TopicId,a.Status))),"repeat-matching","Chạy lại không đổi cặp đã ghép/khóa hoặc tạo bản ghi trùng.");

var rejected=await Setup("unapproved",1);await Prefs(rejected);
await Db(async db=>{var topic=await db.Topics.FindAsync(rejected.TopicId);topic!.ApprovalStatus=TopicApprovalStatuses.Rejected;await db.SaveChangesAsync();return true;});
await Run(rejected);
Check((await Rows(rejected)).All(a=>a.Status==MatchStatus.Unmatched),"unapproved-preferences","Nguyện vọng tới đề tài chưa được duyệt không được dùng để ghép.");

var randomWinners=new List<string>();
foreach(var suffix in new[]{"A","B"})
{
    var f=await Setup("random"+suffix,1,order:MatchingOrder.Random,seed:73);await Prefs(f);await Run(f);
    randomWinners.Add((await Rows(f)).Single(a=>a.Status==MatchStatus.Matched).StudentUserId.Split('-').Last());
}
Check(randomWinners[0]==randomWinners[1],"seeded-random-repeatable","Cùng seed và dữ liệu tương đương cho cùng thứ tự lựa chọn sinh viên.");

var race=await Setup("duplicate-race",1,second:true);
var competing=await Task.WhenAll(Service(async s=>(await s.AssignAsync(race.TopicId,race.Students[0],"admin","Synthetic manual race")).Success),
    Service(async s=>(await s.AssignAsync(race.Students[0],race.SecondTopicId!.Value)).ok));
Check(competing.Count(ok=>ok)==1 && (await Rows(race)).Count(a=>a.StudentUserId==race.Students[0]&&a.Status==MatchStatus.Matched)==1,
    "same-student-different-topics-concurrency","Ghép tay và tự động đồng thời vào hai đề tài khác nhau chỉ tạo một cặp trong đợt.");
var slot=await Setup("last-slot",1);
var slots=await Task.WhenAll(Service(async s=>(await s.AssignAsync(slot.Students[0],slot.TopicId)).ok),Service(async s=>(await s.AssignAsync(slot.TopicId,slot.Students[1],"admin","Synthetic last slot")).Success));
Check(slots.Count(ok=>ok)==1 && (await Rows(slot)).Count(a=>a.Status==MatchStatus.Matched)==1,"last-slot-concurrency","Hai sinh viên tranh chỗ cuối không thể vượt chỉ tiêu.");
var scoped=await Setup("scope",3);
var denied=await Service(s=>s.AssignAsync(scoped.TopicId,scoped.Students[0],"guide","Unauthorized fixture"));
Check(!denied.Success && denied.Error!.Contains("quyền") && (await Rows(scoped)).Count==0,"manual-scope","Đề tài còn chỗ nhưng người không có scope quản lý vẫn không được ghép thủ công.");

var window=await Setup("deadline",2);await Prefs(window);var vn=ParticipationService.VietnamNow;
await Db(async db=>{var campaign=await db.Campaigns.FindAsync(window.CampaignId);campaign!.Status=CampaignStatuses.Open;
    db.Add(new ParticipationPolicy {CampaignId=window.CampaignId,RegistrationOpensAt=vn.AddMinutes(-10),RegistrationClosesAt=vn.AddMinutes(5),LecturerRankingEnabled=true,RankingOpensAt=vn.AddMinutes(-10),RankingClosesAt=vn.AddMinutes(5)});
    await db.SaveChangesAsync();return true;});
Check(await Participation(s=>s.RegisterIndividual(window.Students[0],window.CampaignId))==null,"registration-before-deadline","Đăng ký được nhận khi cửa sổ đăng ký đang mở.");
Check(await Participation(s=>s.SaveRanking("guide",window.TopicId,[window.Students[0]],null,"Synthetic demo priorities"))==null,"ranking-before-deadline","GV lưu ưu tiên trong hạn bằng tiêu chí đã nhập.");
var version=await Db(db=>db.Set<LecturerPriorityList>().Where(l=>l.TopicId==window.TopicId).Select(l=>l.Version).SingleAsync());
await Db(async db=>{var policy=await db.Set<ParticipationPolicy>().FindAsync(window.CampaignId);policy!.RegistrationClosesAt=ParticipationService.VietnamNow.AddMinutes(-1);policy.RankingClosesAt=policy.RegistrationClosesAt;await db.SaveChangesAsync();return true;});
Check(await Participation(s=>s.RegisterIndividual(window.Students[1],window.CampaignId))!=null && await Db(db=>db.CampaignParticipants.CountAsync(p=>p.CampaignId==window.CampaignId))==1,"registration-after-deadline","Quá hạn: không thêm đăng ký, giữ đăng ký đã nhận trong hạn.");
Check(await Participation(s=>s.Leave(window.Students[0],window.CampaignId))!=null,"leave-after-deadline","Không rời đăng ký để thay đổi danh sách sau hạn.");
Check(await Participation(s=>s.SaveRanking("guide",window.TopicId,[window.Students[1]],version,"Synthetic late change"))!=null &&
    await Db(db=>db.Set<LecturerStudentPriority>().AnyAsync(p=>p.TopicId==window.TopicId&&p.StudentId==window.Students[0])),"ranking-after-deadline","Quá hạn: từ chối sửa và giữ nguyên danh sách ưu tiên đã lưu.");

var report=new {SyntheticFixtures=true,ContainsProductionData=false,Checks=checks,Evidence=evidence,
    TraceNote="ChoiceOrder là vị trí trong danh sách đầu vào Greedy, không phải số NV gốc nếu service đã lọc NV không hợp lệ."};
var output=args.FirstOrDefault(a=>a.StartsWith("--output="))?[9..];
if(output!=null)
{
    var options=new JsonSerializerOptions{WriteIndented=true};options.Converters.Add(new JsonStringEnumConverter());
    await File.WriteAllTextAsync(output,JsonSerializer.Serialize(report,options));Console.WriteLine("Demo report: "+Path.GetFullPath(output));
}
Console.WriteLine($"All {checks.Count} isolated matching scenarios passed.");

sealed record Fixture(ulong CampaignId,ulong TopicId,ulong? SecondTopicId,List<string> Students);
