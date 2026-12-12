using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MySql.EntityFrameworkCore.Extensions;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;

var builder = WebApplication.CreateBuilder(args);

// Database
var connectionString = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Connection string 'DefaultConnection' not found.");

builder.Services.AddDbContext<ApplicationDbContext>(options =>
{
    options.UseMySQL(connectionString);
});

// Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    options.Password.RequireDigit = false;
    options.Password.RequiredLength = 6;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequireLowercase = false;

    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.AllowedForNewUsers = true;

    options.User.RequireUniqueEmail = true;
})
.AddEntityFrameworkStores<ApplicationDbContext>()
.AddDefaultTokenProviders();

// Cookie Authentication
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/Account/Login";
    options.LogoutPath = "/Account/Logout";
    options.AccessDeniedPath = "/Account/AccessDenied";
    options.ExpireTimeSpan = TimeSpan.FromHours(8);
    options.SlidingExpiration = true;
    options.Cookie.HttpOnly = true;
    options.Cookie.Name = ".VinhUni.Internship.Auth";
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
    options.Events.OnValidatePrincipal = async context => {
        var users=context.HttpContext.RequestServices.GetRequiredService<UserManager<ApplicationUser>>();
        var user=context.Principal==null?null:await users.GetUserAsync(context.Principal);
        var claim=context.Principal?.FindFirst(users.Options.ClaimsIdentity.SecurityStampClaimType)?.Value;
        if(user==null||!user.IsActive||await users.IsLockedOutAsync(user)||claim!=user.SecurityStamp) {
            context.RejectPrincipal();
            await context.HttpContext.SignOutAsync(IdentityConstants.ApplicationScheme);
            return;
        }
        var signIn=context.HttpContext.RequestServices.GetRequiredService<SignInManager<ApplicationUser>>();
        context.ReplacePrincipal(await signIn.CreateUserPrincipalAsync(user));
    };
});

// Domain Services
builder.Services.AddScoped<IUserScopeService, UserScopeService>();
builder.Services.AddScoped<ParticipationService>();
builder.Services.AddScoped<GpaSyncService>();
builder.Services.AddScoped<ITopicAssignmentService, TopicAssignmentService>();

// Tracking, assessment, plagiarism and notifications
builder.Services.AddScoped<DomainSync>();
builder.Services.AddScoped<CampaignRulesService>();
builder.Services.AddScoped<IFileStorageService, FileStorageService>();
builder.Services.AddScoped<IWorkTaskService, WorkTaskService>();
builder.Services.AddScoped<InternshipTrackingService>();
builder.Services.AddScoped<IProgressReportService, ProgressReportService>();
builder.Services.Configure<CopyleaksOptions>(builder.Configuration.GetSection("Copyleaks"));
builder.Services.AddMemoryCache();
builder.Services.AddHttpContextAccessor();
builder.Services.AddGitHubLink(builder.Configuration);
builder.Services.AddHostedService<NotificationWorker>();
builder.Services.AddHttpClient<ICopyleaksClient, CopyleaksClient>(client =>
{
    client.Timeout = TimeSpan.FromSeconds(60);
    client.MaxResponseContentBufferSize = 2 * 1024 * 1024;
}).ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddScoped<PlagiarismService>();

// Matching Publication
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<MatchingPublicationService>();
builder.Services.AddScoped<SupervisionService>();
builder.Services.AddScoped<WorkPlanningService>();

// Authorization Policies
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("RequireAdmin",
        policy => policy.RequireRole(AppRoles.Admin));

    options.AddPolicy("RequireCampaignManager",
        policy => policy.RequireRole(
            AppRoles.Admin,
            AppRoles.TrainingManager,
            AppRoles.FacultyManager));

    options.AddPolicy("RequireLecturer",
        policy => policy.RequireRole(AppRoles.Admin, AppRoles.Lecturer));
    options.AddPolicy("RequireStudent",
        policy => policy.RequireRole(AppRoles.Student));
});

builder.Services.AddControllersWithViews();
builder.Services.AddScoped<SupervisionAssignmentService>();
var app = builder.Build();

// Seed initial roles, data, and default admin account
try
{
    await DbInitializer.SeedAsync(app.Services);
}
catch (Exception ex)
{
    var logger = app.Services.GetRequiredService<ILogger<Program>>();
    logger.LogError(ex, "Lỗi xảy ra trong quá trình khởi tạo dữ liệu ban đầu.");
}

// HTTP Request Pipeline
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseStaticFiles();

app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
