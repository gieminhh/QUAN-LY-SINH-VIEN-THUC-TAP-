using Microsoft.EntityFrameworkCore;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
namespace InternshipManagement.Web.Services;

public class CampaignRulesService(ApplicationDbContext db)
{
    public static readonly string[] Stages = { "REGISTRATION", "MATCHING", "SUBMISSION", "ASSESSMENT" };
    public static DateTime Now => TimeZoneInfo.ConvertTimeBySystemTimeZoneId(DateTime.UtcNow, "Asia/Ho_Chi_Minh");
    public async Task<string?> CheckWindow(ulong campaignId, string userId, string stage)
    {
        var campaign = await db.Campaigns.FindAsync(campaignId);
        if (campaign == null || campaign.Status != CampaignStatuses.Open) return "Đợt chưa mở hoặc đã đóng/lưu trữ.";
        var now = Now;
        if (await db.CampaignExceptions.AnyAsync(x => x.CampaignId == campaignId && x.UserId == userId && x.Stage == stage && x.ExpiresAt >= now)) return null;
        var window = await db.CampaignWindows.FirstOrDefaultAsync(x => x.CampaignId == campaignId && x.Stage == stage);
        if (window == null) return "Đợt chưa được cấu hình lịch cho thao tác này. Vui lòng liên hệ cán bộ quản lý.";
        if (now < window.OpensAt || now > window.ClosesAt) return "Thao tác nằm ngoài thời gian được phép của đợt.";
        return null;
    }
    /// <summary>
    /// Eligibility follows the registration flow of the campaign: when students confirmed participation
    /// (CampaignParticipants) only they may be matched or assigned.
    /// </summary>
    public async Task<string?> Eligibility(ulong campaignId, StudentProfile student)
    {
        if (!await db.CampaignParticipants.AnyAsync(x => x.CampaignId == campaignId)) return null;
        return await db.CampaignParticipants.AnyAsync(x => x.CampaignId == campaignId && x.StudentId == student.UserId)
            ? null : "Sinh viên chưa xác nhận tham gia đợt.";
    }
}
