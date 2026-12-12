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
public class MatchingController(ApplicationDbContext db,IUserScopeService scopes,StudentAssignmentService assignments,CampaignRulesService rules):Controller
{
    string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    async Task<Campaign?> CampaignFor(ulong id)=>
        await (await scopes.FilterAccessibleCampaignsAsync(Actor,db.Campaigns)).SingleOrDefaultAsync(c=>c.Id==id);
    async Task<Dictionary<ulong,int>> Available(ulong id)
    {
        var quotas=await db.LecturerCampaignQuotas.Where(q=>q.CampaignId==id).ToListAsync();
        var used=await db.StudentAssignments.Where(a=>a.CampaignId==id).Select(a=>a.LecturerProfileId).ToListAsync();
        return quotas.ToDictionary(q=>q.LecturerProfileId,q=>Math.Max(0,(int)q.MaxStudents-used.Count(l=>l==q.LecturerProfileId)));
    }
    [HttpGet]
    public async Task<IActionResult> Index(ulong id)
    {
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
        ViewBag.Lecturers=await db.LecturerProfiles.Include(l=>l.User).Where(l=>db.LecturerCampaignQuotas.Any(q=>q.CampaignId==id&&q.LecturerProfileId==l.Id)).ToDictionaryAsync(l=>l.Id,l=>l.User!.FullName);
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
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var c=await CampaignFor(id);
        if(c?.Kind!=CampaignKinds.Project || c.Status!="OPEN")return BadRequest();
        var run=await db.MatchingRuns.SingleOrDefaultAsync(r=>r.Id==runId&&r.CampaignId==id&&!r.Published);
        if(run==null)return NotFound();
        var result=JsonSerializer.Deserialize<MatchResult>(run.Output)!;
        if(result.Pairs.Count==0)return BadRequest();
        foreach(var pair in result.Pairs){
            var decision=await assignments.AssignAsync(Actor,id,pair.Key,pair.Value,null,null);
            if(!decision.Success)return BadRequest(decision.Message);
        }
        run.Published=true;await db.SaveChangesAsync();await tx.CommitAsync();
        return RedirectToAction(nameof(Index),new{id});
    }
}
