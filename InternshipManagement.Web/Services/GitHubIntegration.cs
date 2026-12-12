using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Identity;

namespace InternshipManagement.Web.Services;

public static class GitHubIntegration
{
    public static bool Enabled(IConfiguration config)=>!string.IsNullOrWhiteSpace(config["GitHub:ClientId"]) &&
        !string.IsNullOrWhiteSpace(config["GitHub:ClientSecret"]);

    public static void AddGitHubLink(this IServiceCollection services,IConfiguration config)
    {
        if(!Enabled(config))return;
        services.AddAuthentication().AddOAuth("GitHubLink",options=>{
            options.SignInScheme=IdentityConstants.ExternalScheme;
            options.ClientId=config["GitHub:ClientId"]!;
            options.ClientSecret=config["GitHub:ClientSecret"]!;
            options.AuthorizationEndpoint="https://github.com/login/oauth/authorize";
            options.TokenEndpoint="https://github.com/login/oauth/access_token";
            options.UserInformationEndpoint="https://api.github.com/user";
            options.CallbackPath="/signin-github";options.UsePkce=true;options.SaveTokens=false;
            options.Events.OnCreatingTicket=async ctx=>{
                using var request=new HttpRequestMessage(HttpMethod.Get,ctx.Options.UserInformationEndpoint);
                request.Headers.Authorization=new AuthenticationHeaderValue("Bearer",ctx.AccessToken);
                request.Headers.UserAgent.ParseAdd("PRJ36/1.0");
                using var response=await ctx.Backchannel.SendAsync(request,ctx.HttpContext.RequestAborted);
                response.EnsureSuccessStatusCode();
                using var user=JsonDocument.Parse(await response.Content.ReadAsStringAsync(ctx.HttpContext.RequestAborted));
                ctx.Identity!.AddClaim(new Claim(ClaimTypes.NameIdentifier,user.RootElement.GetProperty("id").GetInt64().ToString()));
                ctx.Identity.AddClaim(new Claim(ClaimTypes.Name,user.RootElement.GetProperty("login").GetString()!));
            };
        });
    }
    public static bool Verify(string secret,string signature,byte[] data)
    {
        if(secret.Length<32||signature.Length!=71)return false;
        var expected="sha256="+Convert.ToHexStringLower(HMACSHA256.HashData(Encoding.UTF8.GetBytes(secret),data));
        return CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(expected),Encoding.ASCII.GetBytes(signature));
    }
}
