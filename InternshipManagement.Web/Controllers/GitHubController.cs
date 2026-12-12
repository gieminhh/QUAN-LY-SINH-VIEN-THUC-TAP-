using System.Security.Claims;
using System.Text.Json;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize(Roles=AppRoles.Student)]
public class GitHubController(ApplicationDbContext db,IConfiguration config,SignInManager<ApplicationUser> signIn):Controller
{
    string Actor=>User.FindFirstValue(ClaimTypes.NameIdentifier)!;

    [HttpPost,ValidateAntiForgeryToken]
    public IActionResult Link()
    {
        if(!GitHubIntegration.Enabled(config))return NotFound();
        return Challenge(signIn.ConfigureExternalAuthenticationProperties("GitHubLink",Url.Action(nameof(Callback)),Actor),"GitHubLink");
    }
    [HttpGet]
    public async Task<IActionResult> Callback()
    {
        var info=await signIn.GetExternalLoginInfoAsync(Actor);
        await HttpContext.SignOutAsync(IdentityConstants.ExternalScheme);
        if(info?.LoginProvider!="GitHubLink" || !long.TryParse(info.ProviderKey,out var id) || info.Principal.Identity?.Name is not string login)return BadRequest();
        db.GitLinks.Add(new GitLink{UserId=Actor,GithubId=id,Login=login});
        // Credit commits pushed before the account was linked.
        foreach(var old in await db.PushCommits.Where(c=>c.GithubId==null&&c.Login==login).ToListAsync())old.GithubId=id;
        try{await db.SaveChangesAsync();}catch(DbUpdateException){return Conflict("Tài khoản đã được liên kết.");}
        return RedirectToAction("Index","Inbox");
    }
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> Unlink()
    {
        var link=await db.GitLinks.SingleOrDefaultAsync(l=>l.UserId==Actor);
        if(link!=null){
            foreach(var old in await db.PushCommits.Where(c=>c.GithubId==link.GithubId).ToListAsync())old.GithubId=null;
            db.Remove(link);await db.SaveChangesAsync();
        }
        return RedirectToAction("Index","Inbox");
    }

    [AllowAnonymous,HttpPost,RequestSizeLimit(5*1024*1024)]
    public async Task<IActionResult> Webhook()
    {
        var secret=config["GitHub:WebhookSecret"]??"";
        if(secret.Length<32)return NotFound();
        using var stream=new MemoryStream();
        await Request.Body.CopyToAsync(stream);
        var bytes=stream.ToArray();
        if(!GitHubIntegration.Verify(secret,Request.Headers["X-Hub-Signature-256"].ToString(),bytes))return Unauthorized();
        if(Request.Headers["X-GitHub-Event"]!="push")return NoContent();
        if(!Guid.TryParse(Request.Headers["X-GitHub-Delivery"],out var delivery))return BadRequest();
        try{
            using var doc=JsonDocument.Parse(bytes);
            var push=doc.RootElement;
            var repo=push.GetProperty("repository").GetProperty("full_name").GetString();
            if(string.IsNullOrEmpty(repo)||!string.Equals(repo,config["GitHub:Repository"],StringComparison.OrdinalIgnoreCase))return Unauthorized();
            if(await db.PushCommits.AnyAsync(c=>c.Delivery==delivery.ToString()))return NoContent();
            var links=await db.GitLinks.ToDictionaryAsync(l=>l.Login,l=>l.GithubId,StringComparer.OrdinalIgnoreCase);
            var commits=new Dictionary<string,PushCommit>();
            foreach(var item in push.GetProperty("commits").EnumerateArray()){
                var sha=item.GetProperty("id").GetString();
                if(sha==null||sha.Length is not (40 or 64)||!sha.All(Uri.IsHexDigit))return BadRequest();
                var author=item.GetProperty("author");
                var name=author.TryGetProperty("username",out var username)?username.GetString()??"":"";
                commits[sha]=new PushCommit{Repository=repo,Sha=sha,Login=name,GithubId=links.TryGetValue(name,out var uid)?uid:null,
                    Delivery=delivery.ToString(),PushedAt=DateTime.UtcNow};
            }
            if(commits.Count==0)return NoContent();
            var keys=commits.Keys.ToArray();
            foreach(var sha in await db.PushCommits.Where(c=>c.Repository==repo&&keys.Contains(c.Sha)).Select(c=>c.Sha).ToListAsync())commits.Remove(sha);
            db.PushCommits.AddRange(commits.Values);
            await db.SaveChangesAsync();return NoContent();
        }catch(Exception e) when(e is JsonException or KeyNotFoundException or InvalidOperationException){return BadRequest();}
    }
}
