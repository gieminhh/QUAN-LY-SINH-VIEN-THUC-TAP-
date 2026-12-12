using System.Data;
using System.Security.Claims;
using System.Text.Json;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize, AutoValidateAntiforgeryToken]
public partial class OutcomesController(ApplicationDbContext db, IWorkTaskService tasks, IUserScopeService scopes, CampaignRulesService rules) : Controller
{
    string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    bool Manager => User.IsInRole(AppRoles.Admin)||User.IsInRole(AppRoles.TrainingManager)||User.IsInRole(AppRoles.FacultyManager);
    bool Owner(StudentAssignment a) => User.IsInRole(AppRoles.Student) && a.StudentProfile!.UserId==Actor;
    bool Teacher(StudentAssignment a) => User.IsInRole(AppRoles.Lecturer) && a.LecturerProfile!.UserId==Actor;
    bool Mentor(StudentAssignment a) => User.IsInRole(AppRoles.Company) && a.PlacementMentor?.UserId==Actor;
    Task<bool> Manages(StudentAssignment a) => scopes.CanManageCampaignAsync(Actor,a.CampaignId);

    async Task<IQueryable<StudentAssignment>> Accessible()
        => (await tasks.GetAccessibleAssignmentsAsync(Actor))
            .Include(x=>x.Campaign).ThenInclude(c=>c!.Major)
            .Include(x=>x.StudentProfile).ThenInclude(s=>s!.User)
            .Include(x=>x.LecturerProfile).ThenInclude(l=>l!.User)
            .Include(x=>x.PlacementMentor);

    [HttpGet]
    public async Task<IActionResult> Details(ulong id)
    {
        var a=await (await Accessible()).SingleOrDefaultAsync(x=>x.Id==id);
        if(a==null) return NotFound();
        bool manager=await Manages(a), teacher=Teacher(a), owner=Owner(a), mentor=Mentor(a);
        var grade=await db.Grades.SingleOrDefaultAsync(g=>g.AssignmentId==id);
        var scores=await db.Evaluations.Where(x=>x.AssignmentId==id).ToListAsync();
        if(!manager && !teacher && !(owner && grade!=null)) scores=scores.Where(x=>x.Author==Actor).ToList();
        var rubric=await db.Rubrics.Where(x=>x.CampaignId==a.CampaignId).ToListAsync();
        var defense=await db.Defenses.SingleOrDefaultAsync(x=>x.AssignmentId==id);
        ViewBag.Members=defense==null?new Dictionary<ulong,string>():await db.LecturerProfiles.Where(l=>l.Id==defense.Reviewer||l.Id==defense.Chair||l.Id==defense.Secretary)
            .Select(l=>new{l.Id,l.User!.FullName}).ToDictionaryAsync(l=>l.Id,l=>l.FullName);
        var faculty=manager ? await Faculty(a).ToListAsync() : new List<LecturerProfile>();
        var mentors=manager ? await EligibleMentors(a).ToListAsync() : new List<PlacementMentor>();
        return View(new RecordView(a,manager,teacher,owner,mentor,rubric,scores,manager||teacher||owner?grade:null,
            defense,faculty,
            await db.Attendance.Where(x=>x.AssignmentId==id).OrderByDescending(x=>x.Day).ToListAsync(),
            mentor?[]:await db.PlacementChanges.Where(x=>x.AssignmentId==id).OrderByDescending(x=>x.CreatedAt).ToListAsync(),
            mentors,manager||owner?await db.PlacementReviews.SingleOrDefaultAsync(x=>x.AssignmentId==id):null));
    }

    async Task<IActionResult> Write(ulong id, Func<StudentAssignment,Task> operation)
    {
        if(!ModelState.IsValid) return BadRequest("Dữ liệu không hợp lệ.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        try
        {
            var a=await (await Accessible()).SingleOrDefaultAsync(x=>x.Id==id);
            if(a==null) return NotFound();
            Require(a.Campaign!.Status==CampaignStatuses.Open,"Đợt đã khóa.");
            await operation(a);
            await db.SaveChangesAsync();
            await tx.CommitAsync();
            TempData["SuccessMessage"]="Đã lưu thay đổi.";
            return RedirectToAction(nameof(Details),new {id});
        }
        catch(UnauthorizedAccessException){return Forbid();}
        catch(InvalidDataException e){return BadRequest(e.Message);}
        catch(DbUpdateException){return Conflict("Dữ liệu trùng hoặc đã thay đổi. Vui lòng tải lại.");}
    }
    static void Permit(bool value){if(!value) throw new UnauthorizedAccessException();}
    static void Require(bool value,string error){if(!value) throw new InvalidDataException(error);}
    static string Text(string? text,int limit=3000)
    {
        Require(!string.IsNullOrWhiteSpace(text) && text.Length<=limit,$"Nội dung cần từ 1 đến {limit} ký tự.");
        return text!.Trim();
    }

    [HttpPost]
    public Task<IActionResult> Rubric(ulong id,string name,string audience,string criteria) => Write(id,async a=>{
        Permit(await Manages(a));
        Require(audience=="GV" || audience=="DN" && a.Campaign!.Kind==CampaignKinds.Internship,"Sai loại đánh giá.");
        Assessment.Criteria(Text(criteria,10000));
        // One active rubric per audience; it is frozen once any assignment of the campaign was scored with it.
        var current=await db.Rubrics.SingleOrDefaultAsync(r=>r.CampaignId==a.CampaignId && r.Audience==audience);
        if(current==null) db.Rubrics.Add(new Rubric{CampaignId=a.CampaignId,Name=Text(name,120),Audience=audience,Criteria=criteria});
        else {
            Require(!await db.Evaluations.AnyAsync(e=>e.RubricId==current.Id),"Rubric đã được dùng để chấm điểm nên không thể thay đổi.");
            current.Name=Text(name,120);current.Criteria=criteria;
        }
    });

    [HttpPost]
    public Task<IActionResult> Evaluate(ulong id,ulong rubricId,decimal[] marks,string feedback) => Write(id,async a=>{
        var rubric=await db.Rubrics.SingleOrDefaultAsync(r=>r.Id==rubricId && r.CampaignId==a.CampaignId);
        Permit(rubric!=null && (rubric.Audience=="GV"?Teacher(a):Mentor(a)));
        if(await rules.CheckWindow(a.CampaignId,Actor,"ASSESSMENT") is string error) throw new InvalidDataException(error);
        var grade=await db.Grades.SingleOrDefaultAsync(g=>g.AssignmentId==id);
        Require(grade==null || grade.Status=="APPEAL","Chỉ chấm lại trong thời gian phúc khảo.");
        var score=await db.Evaluations.SingleOrDefaultAsync(x=>x.AssignmentId==id && x.Audience==rubric!.Audience);
        if(score==null){score=new Evaluation{AssignmentId=id,Audience=rubric!.Audience};db.Add(score);}
        score.Score=Assessment.Score(Assessment.Criteria(rubric!.Criteria),marks);
        score.RubricId=rubricId;score.Author=Actor;score.Feedback=Text(feedback);
        score.Marks=JsonSerializer.Serialize(marks);score.UpdatedAt=DateTime.UtcNow;
    });

    [HttpPost]
    public Task<IActionResult> GradeAction(ulong id,string actionName,int weight,string? note) => Write(id,async a=>{
        var grade=await db.Grades.SingleOrDefaultAsync(g=>g.AssignmentId==id);
        if(actionName=="appeal"){
            Permit(Owner(a));
            Require(grade?.Status=="PUBLISHED","Điểm chưa công bố hoặc đã khóa.");
            grade!.Appeal=Text(note);grade.Status="APPEAL";
            db.Notify(a.LecturerProfile!.UserId,$"Có yêu cầu phúc khảo của {a.StudentProfile!.StudentCode}.");
        } else {
            Permit(await Manages(a));
            if(actionName=="lock"){
                Require(grade?.Status is "PUBLISHED" or "RESOLVED","Chưa thể khóa điểm.");
                grade!.Status="LOCKED";
            } else {
                Require(actionName=="publish" && grade==null || actionName=="resolve" && grade?.Status=="APPEAL","Trạng thái điểm không hợp lệ.");
                Require(a.Campaign!.Kind!=CampaignKinds.Internship || a.CompanyMentorId.HasValue,"Cần phân công đơn vị thực tập trước khi công bố.");
                var scores=await db.Evaluations.Where(e=>e.AssignmentId==id).ToListAsync();
                if(grade==null){grade=new Grade{AssignmentId=id,LecturerWeight=weight,Status="PUBLISHED"};db.Add(grade);}
                else {
                    Require(scores.Any(x=>x.UpdatedAt>grade.UpdatedAt),"Cần đánh giá lại sau khi nhận đơn.");
                    grade.Resolution=Text(note);grade.Status="RESOLVED";
                }
                grade.Score=Assessment.Total(scores,grade.LecturerWeight,a.CompanyMentorId!=null);
                db.Notify(a.StudentProfile!.UserId,$"Đã cập nhật điểm {a.Campaign!.Name}. Mở hồ sơ để xem kết quả.");
            }
        }
        grade.UpdatedAt=DateTime.UtcNow;
    });
}
