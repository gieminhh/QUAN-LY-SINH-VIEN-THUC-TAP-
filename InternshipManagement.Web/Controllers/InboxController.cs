using System.Security.Claims;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize,AutoValidateAntiforgeryToken]
public class InboxController(ApplicationDbContext db,IUserScopeService scope,IConfiguration config):Controller
{
    string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    public async Task<IActionResult> Index()
    {
        ViewBag.Campaigns=await (await scope.FilterAccessibleCampaignsAsync(Actor,db.Campaigns)).Where(c=>c.Status=="OPEN").ToListAsync();
        ViewBag.Link=await db.GitLinks.SingleOrDefaultAsync(l=>l.UserId==Actor);
        ViewBag.Configured=GitHubIntegration.Enabled(config);
        return View(await db.Notices.Where(n=>n.Recipient==Actor).OrderByDescending(n=>n.Id).Take(200).ToListAsync());
    }

    [HttpPost]
    public async Task<IActionResult> Read(ulong id)
    {
        var n=await db.Notices.SingleOrDefaultAsync(x=>x.Id==id&&x.Recipient==Actor);
        if(n==null)return NotFound();
        n.Seen=true;await db.SaveChangesAsync();return RedirectToAction(nameof(Index));
    }

    [HttpPost,Authorize(Policy="RequireCampaignManager")]
    public async Task<IActionResult> Announce(ulong campaignId,string? classCode,string? students,string message)
    {
        if(!ModelState.IsValid || string.IsNullOrWhiteSpace(message)||message.Length>3000)return BadRequest();
        if(!await scope.CanManageCampaignAsync(Actor,campaignId))return Forbid();
        var c=await db.Campaigns.SingleOrDefaultAsync(c=>c.Id==campaignId&&c.Status=="OPEN");
        if(c==null)return NotFound();
        var query=db.StudentAssignments.Where(a=>a.CampaignId==campaignId);
        if(!string.IsNullOrWhiteSpace(classCode))query=query.Where(a=>a.StudentProfile!.User!.ClassName==classCode.Trim());
        var group=(students??"").Split(',',StringSplitOptions.RemoveEmptyEntries|StringSplitOptions.TrimEntries).Distinct().ToArray();
        if(!string.IsNullOrWhiteSpace(students)&&group.Length==0)return BadRequest();
        if(group.Length>0)query=query.Where(a=>group.Contains(a.StudentProfile!.StudentCode));
        var recipients=await query.Select(a=>a.StudentProfile!.UserId).Distinct().ToListAsync();
        if(recipients.Count==0||group.Length>0&&recipients.Count!=group.Length)return BadRequest("Kiểm tra mã lớp và mã sinh viên trong đợt.");
        foreach(var uid in recipients)db.Notify(uid,$"{c.Code} · {message.Trim()}");
        await db.SaveChangesAsync();
        TempData["SuccessMessage"]=$"Đã gửi tới {recipients.Count} sinh viên.";
        return RedirectToAction(nameof(Index));
    }

    [Authorize(Roles=AppRoles.Admin)]
    public async Task<IActionResult> Audit(string? entity,string? actor)
    {
        var query=db.AuditEvents.AsQueryable();
        if(!string.IsNullOrEmpty(entity))query=query.Where(e=>e.Entity==entity);
        if(!string.IsNullOrEmpty(actor))query=query.Where(e=>e.Actor==actor);
        return View(await query.OrderByDescending(e=>e.Id).Take(300).ToListAsync());
    }
}
