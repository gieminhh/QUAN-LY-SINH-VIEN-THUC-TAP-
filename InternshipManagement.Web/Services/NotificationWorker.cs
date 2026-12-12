using System.Net;
using System.Net.Mail;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Services;

public class NotificationWorker(IServiceScopeFactory scopes,IConfiguration config,IWebHostEnvironment environment,ILogger<NotificationWorker> log):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken token)
    {
        using var timer=new PeriodicTimer(TimeSpan.FromMinutes(15));
        do {
            try{
                await using var scope=scopes.CreateAsyncScope();
                var db=scope.ServiceProvider.GetRequiredService<ApplicationDbContext>();
                await Generate(db,CampaignRulesService.Now);
                if(config.GetValue<bool>("Mail:NotificationsEnabled")) await Deliver(db,token);
            } catch(Exception e) when(!token.IsCancellationRequested){log.LogError(e,"Không thể hoàn tất lượt gửi thông báo.");}
        }while(await timer.WaitForNextTickAsync(token));
    }

    public static async Task Generate(ApplicationDbContext db,DateTime now)
    {
        var start=now.Date.AddDays(-((int)now.DayOfWeek+6)%7);
        var end=now.AddDays(2);
        var assignments=await db.StudentAssignments.AsNoTracking().Where(a=>a.Campaign!.Status=="OPEN")
            .Include(a=>a.StudentProfile).Include(a=>a.LecturerProfile).Include(a=>a.Campaign).ToListAsync();
        var ids=assignments.Select(a=>a.Id).ToArray();
        if(ids.Length==0)return;
        var tasks=(await db.AssignmentTasks.AsNoTracking().Where(t=>ids.Contains(t.AssignmentId)).ToListAsync()).ToLookup(t=>t.AssignmentId);
        var reports=(await db.ProgressReports.AsNoTracking().Where(r=>ids.Contains(r.AssignmentId)&&r.Status!="DRAFT").Select(r=>new {r.AssignmentId,r.SubmittedAt}).ToListAsync()).ToLookup(r=>r.AssignmentId);
        var milestones=(await db.AssignmentMilestones.AsNoTracking().Where(m=>ids.Contains(m.AssignmentId)&&m.DueOn>=now.Date&&m.DueOn<=end&&!m.IsWeeklyPlan).ToListAsync()).ToLookup(m=>m.AssignmentId);
        var submittedMilestones=(await db.ProgressReports.Where(r=>ids.Contains(r.AssignmentId)&&r.Status!="DRAFT" && r.MilestoneId!=null)
            .Select(r=>r.MilestoneId!.Value).ToListAsync()).ToHashSet();
        var existing=(await db.Notices.Where(n=>n.CreatedAt>=DateTime.UtcNow.AddDays(-15)).Select(n=>new{n.Recipient,n.Dedup}).ToListAsync()).Select(n=>(n.Recipient,n.Dedup)).ToHashSet();
        void Queue(string uid,string key,string message){if(existing.Add((uid,key)))db.Notify(uid,message,key);}
        foreach(var a in assignments){
            var uid=a.StudentProfile!.UserId;
            foreach(var t in tasks[a.Id].Where(t=>t.Status!="COMPLETED"&&t.DueAt>now&&t.DueAt<=end))
                Queue(uid,$"task:{t.Id}:{t.DueAt.Ticks}",$"Nhiệm vụ {t.Title} đến hạn {t.DueAt:dd/MM HH:mm}.");
            foreach(var m in milestones[a.Id].Where(m=>!submittedMilestones.Contains(m.Id)))
                Queue(uid,$"milestone:{m.Id}:{m.DueOn.Ticks}",$"Hạn nộp {m.Title} · {m.DueOn:dd/MM/yyyy}.");
            if(a.Campaign!.StartDate>=start)continue;
            var submitted=reports[a.Id].Count(r=>r.SubmittedAt.AddHours(7)>=start.AddDays(-7)&&r.SubmittedAt.AddHours(7)<start);
            var completed=tasks[a.Id].Count(t=>t.CompletedAt?.AddHours(7)>=start.AddDays(-7)&&t.CompletedAt?.AddHours(7)<start);
            foreach(var user in new[]{uid,a.LecturerProfile!.UserId})
                Queue(user,$"week:{a.Id}:{start:yyyyMMdd}",$"{a.Campaign.Code} · {a.StudentProfile.StudentCode} · Tuần {start.AddDays(-7):dd/MM} – {start.AddDays(-1):dd/MM}: {completed} nhiệm vụ hoàn thành, {submitted} bài nộp.");
        }
        await db.SaveChangesAsync();
    }

    async Task Deliver(ApplicationDbContext db,CancellationToken token)
    {
        using var smtp=new SmtpClient(config["Mail:Host"]??"localhost",config.GetValue("Mail:Port",587)){
            EnableSsl=true,Credentials=new NetworkCredential(config["Mail:User"],config["Mail:Password"])};
        if(environment.IsDevelopment() && config.GetValue<bool>("Mail:PickupOnly")){
            var path=Path.Combine(environment.ContentRootPath,"App_Data","NoticeOutbox");
            Directory.CreateDirectory(path);
            smtp.DeliveryMethod=SmtpDeliveryMethod.SpecifiedPickupDirectory;
            smtp.PickupDirectoryLocation=path;
            smtp.EnableSsl=false;
        }
        var queue=await (from n in db.Notices join u in db.Users on n.Recipient equals u.Id
            where n.SentAt==null && n.CreatedAt>=DateTime.UtcNow.AddDays(-7) && u.IsActive && u.Email!=null && u.EmailConfirmed
            orderby n.Id select new{Notice=n,u.Email}).Take(100).ToListAsync(token);
        foreach(var item in queue){
            try{
                using var message=new MailMessage(config["Mail:From"]!,item.Email!,"Thông báo thực tập và đồ án",item.Notice.Message);
                await smtp.SendMailAsync(message,token);
                item.Notice.SentAt=DateTime.UtcNow;
                await db.SaveChangesAsync(token);
            }catch(FormatException){
                // Malformed address can never succeed: close it so it stops blocking the queue.
                item.Notice.SentAt=DateTime.UtcNow;await db.SaveChangesAsync(token);
                log.LogWarning("Bỏ thông báo {Id}: địa chỉ email không hợp lệ",item.Notice.Id);
            }catch(SmtpException){log.LogWarning("Chưa gửi được thông báo {Id}",item.Notice.Id);}
        }
    }
}
