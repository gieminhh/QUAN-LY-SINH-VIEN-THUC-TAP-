using System.Data;
using System.Text.Json;
using System.Security.Claims;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace InternshipManagement.Web.Controllers;

[Authorize(Policy="RequireCampaignManager"),AutoValidateAntiforgeryToken]
public class MatchingController(ApplicationDbContext db,IUserScopeService scopes,SupervisionService supervision,CampaignRulesService rules,DomainSync sync):Controller
{
    string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    async Task<Campaign?> CampaignFor(ulong id)=>
        await (await scopes.FilterAccessibleCampaignsAsync(Actor,db.Campaigns)).SingleOrDefaultAsync(c=>c.Id==id);
    // Remaining supervision capacity per lecturer profile, based on the term quota of the campaign.
    async Task<Dictionary<ulong,int>> Available(ulong id)
    {
        var termId=await db.Campaigns.Where(c=>c.Id==id).Select(c=>c.TermId).SingleAsync();
        var quotas=await db.LecturerTermQuotas.Where(q=>q.TermId==termId).ToListAsync();
        var used=await db.LecturerCampaignAssignments.Where(a=>a.Campaign!.TermId==termId &&
            (a.Status==LecturerAssignmentStatuses.Assigned||a.Status==LecturerAssignmentStatuses.ApprovedException))
            .Select(a=>a.LecturerUserId).ToListAsync();
        var profiles=await db.LecturerProfiles.ToDictionaryAsync(l=>l.UserId,l=>l.Id);
        return quotas.Where(q=>profiles.ContainsKey(q.LecturerUserId))
            .ToDictionary(q=>profiles[q.LecturerUserId],q=>Math.Max(0,q.Capacity-used.Count(l=>l==q.LecturerUserId)));
    }
    [HttpGet]
    public async Task<IActionResult> Index(ulong id)
    {
        await sync.RunAsync();
        var c=await CampaignFor(id);
        if(c==null)return NotFound();
        ViewBag.Campaign=c;
        ViewBag.Students=await db.StudentProfiles.Where(s=>s.MajorId==c.MajorId&&!db.StudentAssignments.Any(a=>a.CampaignId==id&&a.StudentProfileId==s.Id))
            .ToDictionaryAsync(s=>s.Id,s=>s.StudentCode);
        var pending=(Dictionary<ulong,string>)ViewBag.Students;
        var blocked=new Dictionary<ulong,string>();
        foreach(var student in await db.StudentProfiles.Where(s=>pending.Keys.Contains(s.Id)).ToListAsync())
            if(await rules.Eligibility(id,student) is string why)blocked[student.Id]=why;
        ViewBag.Ineligible=blocked;
        ViewBag.Capacity=await Available(id);
        var capacity=(Dictionary<ulong,int>)ViewBag.Capacity;
        ViewBag.Lecturers=await db.LecturerProfiles.Include(l=>l.User).Where(l=>capacity.Keys.Contains(l.Id)).ToDictionaryAsync(l=>l.Id,l=>l.User!.FullName);
        return View(await db.MatchingRuns.Where(r=>r.CampaignId==id).OrderByDescending(r=>r.Id).ToListAsync());
    }
    static Dictionary<ulong,ulong[]> Parse(string? raw)
    {
        var rows=(raw??"").Split('\n',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries);
        return rows.Select(r=>r.Split(' ',StringSplitOptions.RemoveEmptyEntries).Select(ulong.Parse).ToArray())
            .ToDictionary(r=>r[0],r=>r[1..]);
    }
    [HttpPost]
    public async Task<IActionResult> Run(ulong id,string? preferences,string? priorities,string? locked,ulong? replay)
    {
        await sync.RunAsync();
        var c=await CampaignFor(id);
        if(c?.Status!="OPEN")return BadRequest("Đợt chưa mở.");
        try{
            MatchInput input;
            if(replay.HasValue){
                var previous=await db.MatchingRuns.SingleOrDefaultAsync(r=>r.Id==replay&&r.CampaignId==id);
                if(previous==null)return NotFound();
                input=JsonSerializer.Deserialize<MatchInput>(previous.Input)!;
            }else{
                var prefs=Parse(preferences);
                var ranks=Parse(priorities);
                var locks=Parse(locked).ToDictionary(p=>p.Key,p=>p.Value.Single());
                var capacity=await Available(id);
                var ids=prefs.Keys.ToArray();
                if(ids.Length is 0 or >500 || capacity.Count==0 || prefs.Any(p=>p.Value.Length==0) ||
                    await db.StudentProfiles.CountAsync(s=>ids.Contains(s.Id)&&s.MajorId==c.MajorId &&
                        !db.StudentAssignments.Any(a=>a.CampaignId==id&&a.StudentProfileId==s.Id))!=ids.Length)
                    return BadRequest("Kiểm tra sinh viên chưa phân công, nguyện vọng và hạn mức GV.");
                var student=await db.StudentProfiles.Where(s=>ids.Contains(s.Id)).ToListAsync();
                var rejected=new List<string>();
                foreach(var s in student)
                    if(await rules.Eligibility(id,s) is string why)rejected.Add($"{s.StudentCode}: {why}");
                if(rejected.Count>0)return BadRequest("Sinh viên chưa đủ điều kiện nên không thể ghép: "+string.Join("; ",rejected));
                foreach(var l in capacity.Keys)ranks.TryAdd(l,ids);
                input=new(prefs,ranks,capacity,locks,ids);
            }
            foreach(var algorithm in new[]{"Serial Dictatorship","Deferred Acceptance"}){
                var result=MatchingEngine.Run(input,algorithm=="Serial Dictatorship");
                db.MatchingRuns.Add(new MatchingRun{CampaignId=id,Algorithm=algorithm,Actor=Actor,CreatedAt=DateTime.UtcNow,
                    Input=JsonSerializer.Serialize(input),Output=JsonSerializer.Serialize(result)});
            }
            await db.SaveChangesAsync();
            return RedirectToAction(nameof(Index),new{id});
        }catch(Exception e) when(e is FormatException or OverflowException or InvalidOperationException or ArgumentException or InvalidDataException){
            return BadRequest("Dữ liệu không hợp lệ. Mỗi dòng cần ID số cách nhau bằng khoảng trắng. Kiểm tra ưu tiên và cặp khóa.");
        }
    }
    [HttpPost]
    public async Task<IActionResult> Publish(ulong id,ulong runId)
    {
        await sync.RunAsync(true);
        var c=await CampaignFor(id);
        if(c?.Kind!=CampaignKinds.Project || c.Status!="OPEN")return BadRequest();
        if(await rules.CheckWindow(id,Actor,"MATCHING") is string windowError)return BadRequest(windowError);
        var run=await db.MatchingRuns.SingleOrDefaultAsync(r=>r.Id==runId&&r.CampaignId==id&&!r.Published);
        if(run==null)return NotFound();
        var result=JsonSerializer.Deserialize<MatchResult>(run.Output)!;
        if(result.Pairs.Count==0)return BadRequest();
        var students=await db.StudentProfiles.Where(s=>result.Pairs.Keys.Contains(s.Id)).ToDictionaryAsync(s=>s.Id,s=>s.UserId);
        var lecturers=await db.LecturerProfiles.Where(l=>result.Pairs.Values.Contains(l.Id)).ToDictionaryAsync(l=>l.Id,l=>l.UserId);
        if(students.Count!=result.Pairs.Count || result.Pairs.Values.Any(l=>!lecturers.ContainsKey(l)))
            return BadRequest("Dữ liệu sinh viên hoặc giảng viên của lần chạy không còn hợp lệ.");
        // Supervision.Assign validates quota, specialty and existing assignments and runs its own transaction per pair.
        var applied=new List<string>();
        foreach(var pair in result.Pairs){
            var error=await supervision.Assign(Actor,id,students[pair.Key],lecturers[pair.Value],"Ghép cặp tự động theo kết quả lần chạy #"+runId);
            if(error!=null)return BadRequest($"{(applied.Count>0?"Đã áp dụng "+applied.Count+" cặp trước khi dừng. ":"")}Sinh viên {students[pair.Key]}: {error}");
            applied.Add(students[pair.Key]);
        }
        run.Published=true;await db.SaveChangesAsync();
        await sync.RunAsync(true);
        return RedirectToAction(nameof(Index),new{id});
    }
}
