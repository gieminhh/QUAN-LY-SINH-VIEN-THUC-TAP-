using InternshipManagement.Web.Controllers;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using Microsoft.AspNetCore.Authentication.OAuth;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using MySql.Data.MySqlClient;
using MySql.EntityFrameworkCore.Extensions;

var connection = Environment.GetEnvironmentVariable("SPRINT4_CHECKS_MYSQL") ?? throw new Exception("Missing test DB");
var cfg=new MySqlConnectionStringBuilder(connection);
if(cfg.Server!="127.0.0.1" || !cfg.Database.EndsWith("_test"))throw new Exception("Only a disposable local database is allowed.");
var builder=WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Configuration["GitHub:ClientId"]="test-client";
builder.Configuration["GitHub:ClientSecret"]="test-secret";
builder.Services.AddControllersWithViews().AddApplicationPart(typeof(GitHubController).Assembly);
builder.Services.AddDbContext<ApplicationDbContext>(o=>o.UseMySQL(connection));
builder.Services.AddIdentity<ApplicationUser,IdentityRole>().AddEntityFrameworkStores<ApplicationDbContext>();
builder.Services.AddGitHubLink(builder.Configuration);
builder.Services.Configure<OAuthOptions>("GitHubLink",o=>{
    o.BackchannelHttpHandler=new Provider();
    o.CorrelationCookie.SecurePolicy=CookieSecurePolicy.None;
    o.CorrelationCookie.SameSite=SameSiteMode.Lax;
});
await using var app=builder.Build();
app.UseAuthentication();app.UseAuthorization();
app.MapGet("/fixture",async (SignInManager<ApplicationUser> manager)=>{
    var student=await manager.UserManager.FindByNameAsync("demo_prj36_sv") ?? throw new Exception("Missing fixture");
    await manager.SignInAsync(student,false);
    return "ok";
});
app.MapGet("/csrf",(HttpContext context,IAntiforgery csrf)=>csrf.GetAndStoreTokens(context).RequestToken);
app.MapControllerRoute("default","{controller}/{action}/{id?}");
await app.StartAsync();
try{
    using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false}){BaseAddress=new Uri(app.Urls.Single())};
    await http.GetStringAsync("/fixture");
    async Task<HttpResponseMessage> Post(string action){
        var token=await http.GetStringAsync("/csrf");
        return await http.PostAsync("/GitHub/"+action,new FormUrlEncodedContent(new Dictionary<string,string>{{"__RequestVerificationToken",token}}));
    }
    using var scope=app.Services.CreateScope();
    var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
    var studentId=await db.StudentProfiles.Where(s=>s.StudentCode=="SV_DEMO_PRJ36").Select(s=>s.UserId).SingleAsync();
    var previous=await db.GitLinks.AsNoTracking().SingleOrDefaultAsync(g=>g.UserId==studentId);
    if(previous!=null && previous.Login!="fixture")throw new Exception("Expected disposable fixture");
    try{
        if(previous!=null)await Post("Unlink");
        var challenge=await Post("Link");
        var location=challenge.Headers.Location!;
        if(location.Host!="github.com")throw new Exception("Missing challenge");
        var state=QueryHelpers.ParseQuery(location.Query)["state"].ToString();
        var callback=await http.GetAsync("/signin-github?code=mock&state="+Uri.EscapeDataString(state));
        if(callback.Headers.Location?.ToString()!="/GitHub/Callback")throw new Exception("Missing callback");
        var linked=await http.GetAsync(callback.Headers.Location);
        if((int)linked.StatusCode!=302 || !await db.GitLinks.AnyAsync(l=>l.UserId==studentId && l.GithubId==987654 && l.Login=="test-student"))throw new Exception("Link failed");
        await Post("Unlink");
        if(await db.GitLinks.AnyAsync(l=>l.UserId==studentId))throw new Exception("Unlink failed");
        Console.WriteLine("PASS OAuth challenge, state, provider exchange, student binding and unlink");
    }finally{
        await db.GitLinks.Where(g=>g.UserId==studentId && g.GithubId==987654).ExecuteDeleteAsync();
        if(previous!=null && !await db.GitLinks.AnyAsync(g=>g.UserId==studentId)){db.Add(previous);await db.SaveChangesAsync();}
    }
}finally{await app.StopAsync();}

sealed class Provider:HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request,CancellationToken token)
    {
        var json=request.RequestUri!.AbsoluteUri switch {
            "https://github.com/login/oauth/access_token"=>"""{"access_token":"fixture-token","token_type":"bearer"}""",
            "https://api.github.com/user" when request.Headers.Authorization?.Parameter=="fixture-token"=>"""{"login":"test-student","id":987654}""",
            _=>throw new Exception("Unexpected provider request")
        };
        return Task.FromResult(new HttpResponseMessage(System.Net.HttpStatusCode.OK){Content=new StringContent(json,System.Text.Encoding.UTF8,"application/json")});
    }
}
