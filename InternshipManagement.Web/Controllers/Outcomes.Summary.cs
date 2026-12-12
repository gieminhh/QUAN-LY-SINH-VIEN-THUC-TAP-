using ClosedXML.Excel;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

public partial class OutcomesController
{
    async Task<Overview> OverviewFor(ulong? campaignId, int? year, ulong? lecturer, ulong? company)
    {
        var query=await Accessible();
        if(Manager){
            var allowed=await scopes.FilterAccessibleCampaignsAsync(Actor,db.Campaigns);
            query=query.Where(a=>allowed.Any(c=>c.Id==a.CampaignId));
        }
        var campaigns=Manager?await (await scopes.FilterAccessibleCampaignsAsync(Actor,db.Campaigns)).ToListAsync():
            await query.Select(a=>a.Campaign!).Distinct().ToListAsync();
        if(campaignId.HasValue) query=query.Where(a=>a.CampaignId==campaignId);
        if(year.HasValue) query=query.Where(a=>a.Campaign!.StartDate.Year==year);
        if(lecturer.HasValue) query=query.Where(a=>a.LecturerProfileId==lecturer);
        if(company.HasValue) query=query.Where(a=>a.PlacementMentor!.CompanyId==company);
        var assignments=await query.AsNoTracking().OrderBy(a=>a.StudentProfile!.StudentCode).ToListAsync();
        var ids=assignments.Select(a=>a.Id).ToArray();
        if(ids.Length==0)return new([],campaigns,Manager,campaignId);
        var tasksById=(await db.AssignmentTasks.Where(t=>ids.Contains(t.AssignmentId)).Select(t=>new{t.AssignmentId,t.Status}).ToListAsync()).ToLookup(t=>t.AssignmentId);
        var reports=(await db.ProgressReports.Where(t=>ids.Contains(t.AssignmentId)&&t.Status!="DRAFT")
            .Select(t=>new ProgressReport{AssignmentId=t.AssignmentId,ReportType=t.ReportType,PeriodStart=t.PeriodStart,PeriodEnd=t.PeriodEnd}).ToListAsync()).ToLookup(t=>t.AssignmentId);
        var plans=(await db.AssignmentMilestones.Where(t=>ids.Contains(t.AssignmentId)&&t.IsWeeklyPlan).ToListAsync()).ToLookup(t=>t.AssignmentId);
        var grades=await db.Grades.Where(g=>ids.Contains(g.AssignmentId)).ToDictionaryAsync(g=>g.AssignmentId);
        var defenses=await db.Defenses.Where(g=>ids.Contains(g.AssignmentId)).ToDictionaryAsync(g=>g.AssignmentId);
        var reviews=Manager?await db.PlacementReviews.Where(g=>ids.Contains(g.AssignmentId)).ToDictionaryAsync(g=>g.AssignmentId):new Dictionary<ulong,PlacementReview>();
        var companies=await db.Companies.Where(c=>db.PlacementMentors.Any(m=>m.CompanyId==c.Id && db.StudentAssignments.Any(a=>ids.Contains(a.Id)&&a.CompanyMentorId==m.Id))).ToDictionaryAsync(c=>c.Id,c=>c.Name);
        var users=assignments.Select(a=>a.StudentProfile!.UserId).ToArray();
        var links=await db.GitLinks.Where(g=>users.Contains(g.UserId)).ToDictionaryAsync(g=>g.UserId,g=>g.GithubId);
        var githubIds=links.Values.ToArray();
        var pushes=(await db.PushCommits.Where(p=>p.GithubId!=null&&githubIds.Contains(p.GithubId.Value)).Select(p=>new{p.GithubId,p.PushedAt}).ToListAsync()).ToLookup(p=>p.GithubId!.Value);
        int Commits(StudentAssignment a){
            if(!links.TryGetValue(a.StudentProfile!.UserId,out var gid))return 0;
            var from=a.Campaign!.StartDate.Date;var to=a.Campaign.EndDate.Date.AddDays(1);
            return pushes[gid].Count(p=>p.PushedAt.AddHours(7)>=from&&p.PushedAt.AddHours(7)<to);
        }
        var rows=assignments.Select(a=>new SummaryRow(a,tasksById[a.Id].Count(),tasksById[a.Id].Count(t=>t.Status=="COMPLETED"),
            reports[a.Id].Count(),Manager||Teacher(a)||Owner(a)?grades.GetValueOrDefault(a.Id)?.Score:null,
            companies.GetValueOrDefault(a.PlacementMentor?.CompanyId??0)??"—",reviews.GetValueOrDefault(a.Id),defenses.GetValueOrDefault(a.Id),
            plans[a.Id].Count(p=>InternshipTrackingService.IsMissing(p,reports[a.Id],CampaignRulesService.Now.Date)),
            Commits(a))).ToList();
        return new(rows,campaigns,Manager,campaignId);
    }

    [HttpGet]
    public async Task<IActionResult> Index(ulong? campaignId,int? year,ulong? lecturer,ulong? company,string? format)
    {
        var view=await OverviewFor(campaignId,year,lecturer,company);
        if(format!="xlsx") return View(view);
        using var book=new XLWorkbook();
        void Sheet(string name,string[] columns,Func<SummaryRow,string[]> data)
        {
            var sheet=book.AddWorksheet(name);
            var row=1;
            foreach(var values in view.Rows.Select(data).Prepend(columns)){
                for(int i=0;i<values.Length;i++)sheet.Cell(row,i+1).Value=values[i];
                row++;
            }
            sheet.Row(1).Style.Font.Bold=true;
            sheet.Row(1).Style.Fill.BackgroundColor=XLColor.LightBlue;
            sheet.SheetView.FreezeRows(1);
            sheet.ColumnsUsed().Width=24;
            sheet.RangeUsed()!.Style.Alignment.WrapText=true;
            sheet.RangeUsed()!.SetAutoFilter();
        }
        string[] Student(SummaryRow r)=>[r.Assignment.Campaign!.Code,r.Assignment.StudentProfile!.StudentCode,r.Assignment.StudentProfile.User!.FullName];
        string[] head=["Đợt","Mã SV","Họ tên"];
        Sheet("Phân công",[..head,"GV hướng dẫn","Đơn vị","Tiến độ (%)","Bài nộp","Tuần thiếu","Commit"],r=>[..Student(r),r.Assignment.LecturerProfile!.User!.FullName,r.Company,r.Percent.ToString(),r.Reports.ToString(),r.Missing.ToString(),r.Commits.ToString()]);
        Sheet("Bảng điểm",[..head,"Điểm / 10"],r=>[..Student(r),r.Score?.ToString()??"—"]);
        var faculty=await db.LecturerProfiles.Select(l=>new{l.Id,l.User!.FullName}).ToDictionaryAsync(l=>l.Id,l=>l.FullName);
        string Member(ulong? id)=>faculty.GetValueOrDefault(id??0)??"—";
        Sheet("Hội đồng",[..head,"Ngày giờ","Phòng","Phản biện","Chủ tịch","Thư ký"],r=>[..Student(r),r.Defense?.StartsAt.ToString("dd/MM/yyyy HH:mm")??"",r.Defense?.Room??"",Member(r.Defense?.Reviewer),Member(r.Defense?.Chair),Member(r.Defense?.Secretary)]);
        Sheet("Biên bản",[..head,"Ngày bảo vệ","Nội dung","Chữ ký chủ tịch","Chữ ký thư ký"],r=>[..Student(r),r.Defense?.StartsAt.ToString("dd/MM/yyyy")??"",r.Defense?.Minutes??"","",""]);
        using var output=new MemoryStream();
        book.SaveAs(output);
        return File(output.ToArray(),"application/vnd.openxmlformats-officedocument.spreadsheetml.sheet","Tong-hop.xlsx");
    }
}
