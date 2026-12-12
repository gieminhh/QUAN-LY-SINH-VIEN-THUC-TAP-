using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

public partial class OutcomesController
{
    IQueryable<LecturerProfile> Faculty(StudentAssignment a) => db.LecturerProfiles.Include(l=>l.User)
        .Where(l=>l.FacultyId==a.Campaign!.Major!.FacultyId && l.Id!=a.LecturerProfileId && l.User!.IsActive &&
            db.UserRoles.Any(ur=>ur.UserId==l.UserId && db.Roles.Any(r=>r.Id==ur.RoleId && r.Name==AppRoles.Lecturer)));
    IQueryable<CompanyMentor> EligibleMentors(StudentAssignment a) => db.CompanyMentors.Where(m=>
        db.Companies.Any(c=>c.Id==m.CompanyId && c.MajorId==a.Campaign!.MajorId && c.Status=="APPROVED") &&
        db.Users.Any(u=>u.Id==m.UserId&&u.IsActive) && db.UserRoles.Any(ur=>ur.UserId==m.UserId &&
            db.Roles.Any(r=>r.Id==ur.RoleId && r.Name==AppRoles.Company)));

    [HttpPost]
    public Task<IActionResult> Defense(ulong id,ulong reviewer,ulong chair,ulong secretary,DateTime startsAt,string room) => Write(id,async a=>{
        Permit(await Manages(a));
        var members=new[]{reviewer,chair,secretary};
        Require(await Faculty(a).CountAsync(l=>members.Contains(l.Id))==3,"Chọn ba giảng viên khác nhau, cùng khoa, ngoài GV hướng dẫn.");
        Require(startsAt>=a.Campaign!.StartDate && startsAt<a.Campaign.EndDate.AddDays(1),"Ngày bảo vệ ngoài đợt.");
        var location=Text(room,100);
        var occupied=await db.Defenses.Where(d=>d.AssignmentId!=id&&d.StartsAt>startsAt.AddHours(-1)&&d.StartsAt<startsAt.AddHours(1)).ToListAsync();
        Require(!occupied.Any(d=>string.Equals(d.Room,location,StringComparison.OrdinalIgnoreCase) ||
            members.Intersect(new[]{d.Chair,d.Secretary,d.Reviewer}).Any()),"Trùng phòng hoặc thành viên hội đồng trong ca 60 phút.");
        var existing=await db.Defenses.SingleOrDefaultAsync(d=>d.AssignmentId==id);
        if(existing==null) db.Defenses.Add(new Defense{AssignmentId=id,Reviewer=reviewer,Chair=chair,Secretary=secretary,Room=location,StartsAt=startsAt});
        else {
            Require(existing.Minutes==null,"Đã lập biên bản nên không thể đổi lịch.");
            existing.Reviewer=reviewer;existing.Chair=chair;existing.Secretary=secretary;existing.Room=location;existing.StartsAt=startsAt;
        }
        foreach(var uid in (await Faculty(a).Where(l=>members.Contains(l.Id)).Select(l=>l.UserId).ToListAsync())
            .Append(a.StudentProfile!.UserId).Append(a.LecturerProfile!.UserId))
            db.Notify(uid,$"Lịch bảo vệ {a.StudentProfile.StudentCode} · {startsAt:dd/MM/yyyy HH:mm} · {location}");
    });

    [HttpPost]
    public Task<IActionResult> Minutes(ulong id,string note) => Write(id,async a=>{
        Permit(await Manages(a));
        var meeting=await db.Defenses.SingleOrDefaultAsync(d=>d.AssignmentId==id);
        Require(meeting!=null && meeting.StartsAt<=CampaignRulesService.Now && meeting.Minutes==null,"Ca chưa diễn ra hoặc đã lập biên bản.");
        meeting!.Minutes=Text(note,12000);
    });

    [HttpPost]
    public Task<IActionResult> Review(ulong id,int rating,string employment,string comment) => Write(id,async a=>{
        Permit(Owner(a)&&a.CompanyMentor!=null && a.Campaign!.Kind==CampaignKinds.Internship);
        Require(rating is >=1 and <=5 && employment is "OFFER" or "HIRED" or "NONE","Dữ liệu đánh giá không hợp lệ.");
        Require(!await db.PlacementReviews.AnyAsync(r=>r.AssignmentId==id),"Bạn đã gửi đánh giá đơn vị thực tập.");
        db.PlacementReviews.Add(new PlacementReview{AssignmentId=id,CompanyId=a.CompanyMentor!.CompanyId,
            Rating=rating,Comment=Text(comment),Employment=employment});
    });

    [HttpPost]
    public Task<IActionResult> Attend(ulong id,DateTime day,bool present,string? note) => Write(id,async a=>{
        Permit((Teacher(a)||Mentor(a)) && a.Campaign!.Kind==CampaignKinds.Internship && a.CompanyMentorId!=null);
        Require(day.Date>=a.Campaign!.StartDate && day.Date<=a.Campaign.EndDate && day.Date<=CampaignRulesService.Now.Date,"Ngày điểm danh không hợp lệ.");
        var record=await db.Attendance.SingleOrDefaultAsync(x=>x.AssignmentId==id&&x.Day==day.Date);
        if(record==null) db.Attendance.Add(new Attendance{AssignmentId=id,Day=day.Date,Present=present,Note=note?.Trim()??""});
        else {record.Present=present;record.Note=note?.Trim()??"";}
    });

    [HttpPost]
    public Task<IActionResult> Transfer(ulong id,ulong? mentorId,string reason) => Write(id,async a=>{
        Permit(await Manages(a) && a.Campaign!.Kind==CampaignKinds.Internship);
        Require(mentorId!=a.CompanyMentorId && (mentorId==null || await EligibleMentors(a).AnyAsync(m=>m.Id==mentorId)),
            "Người hướng dẫn mới không hợp lệ.");
        Require(!await db.Grades.AnyAsync(g=>g.AssignmentId==id) && !await db.Evaluations.AnyAsync(e=>e.AssignmentId==id&&e.Audience=="DN"),
            "Đã có đánh giá doanh nghiệp hoặc điểm công bố.");
        db.PlacementChanges.Add(new PlacementChange{AssignmentId=id,PreviousMentor=a.CompanyMentorId,NewMentor=mentorId,Reason=Text(reason),CreatedAt=DateTime.UtcNow});
        var links=await db.LecturerCampaignAssignments.Where(x=>x.CampaignId==a.CampaignId &&
            x.StudentUserId==a.StudentProfile!.UserId && x.LecturerUserId==a.LecturerProfile!.UserId &&
            (x.Status==LecturerAssignmentStatuses.Assigned||x.Status==LecturerAssignmentStatuses.ApprovedException)).ToListAsync();
        foreach(var link in links)link.CompanyMentorId=mentorId;
        a.CompanyMentorId=mentorId;
        db.Notify(a.StudentProfile!.UserId,mentorId==null?"Đã ghi nhận rút khỏi đơn vị thực tập.":"Đã cập nhật đơn vị thực tập.");
    });
}
