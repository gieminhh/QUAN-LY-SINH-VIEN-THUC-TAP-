using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Services;

public class SupervisionAssignmentService
{
    private readonly ApplicationDbContext _context;

    public SupervisionAssignmentService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<(bool Success, string Message)> AssignAsync(
        ulong campaignId,
        List<ulong> registrationIds,
        string? advisorUserId,
        ulong? companyMentorId,
        string? note,
        string currentUserId,
        int defaultAdvisorQuota = 15)
    {
        if (registrationIds == null || registrationIds.Count == 0)
            return (false, "Vui lòng chọn ít nhất một sinh viên.");

        if (string.IsNullOrWhiteSpace(advisorUserId) && !companyMentorId.HasValue)
            return (false, "Vui lòng chọn giảng viên theo dõi hoặc người hướng dẫn doanh nghiệp.");

        var registrations = await _context.InternshipRegistrations
            .Where(r => r.CampaignId == campaignId && registrationIds.Contains(r.Id))
            .ToListAsync();

        if (registrations.Count != registrationIds.Count)
            return (false, "Một số hồ sơ thực tập không thuộc đợt hiện tại.");

        if (registrations.Any(r => r.ApprovalStatus != InternshipRegistrationStatuses.Approved))
            return (false, "Chỉ được gán phụ trách cho sinh viên có hồ sơ thực tập đã được duyệt.");

        // 1. Validate Người hướng dẫn doanh nghiệp
        if (companyMentorId.HasValue)
        {
            var mentor = await _context.CompanyMentors
                .FirstOrDefaultAsync(m => m.Id == companyMentorId.Value && m.IsActive);

            if (mentor == null)
                return (false, "Người hướng dẫn doanh nghiệp không tồn tại hoặc đã ngừng hoạt động.");

            if (registrations.Any(r => r.InternshipPlaceId != mentor.InternshipPlaceId))
                return (false, "Sinh viên được chọn phải thực tập tại cùng doanh nghiệp với người hướng dẫn.");

            var currentMentorLoad = await _context.InternshipRegistrations
                .CountAsync(r => r.CampaignId == campaignId
                              && r.ApprovalStatus == InternshipRegistrationStatuses.Approved
                              && r.CompanyMentorId == companyMentorId.Value
                              && !registrationIds.Contains(r.Id));

            if (mentor.MaxStudents > 0 && currentMentorLoad + registrations.Count > mentor.MaxStudents)
                return (false, $"Mentor {mentor.FullName} vượt hạn mức ({currentMentorLoad + registrations.Count}/{mentor.MaxStudents} SV).");
        }

        // 2. Validate Giảng viên theo dõi tại trường
        if (!string.IsNullOrWhiteSpace(advisorUserId))
        {
            var advisorExists = await _context.Users.AnyAsync(u => u.Id == advisorUserId);
            if (!advisorExists)
                return (false, "Giảng viên theo dõi không tồn tại trong hệ thống.");

            var currentAdvisorLoad = await _context.InternshipRegistrations
                .CountAsync(r => r.CampaignId == campaignId
                              && r.ApprovalStatus == InternshipRegistrationStatuses.Approved
                              && r.AdvisorUserId == advisorUserId
                              && !registrationIds.Contains(r.Id));

            if (defaultAdvisorQuota > 0 && currentAdvisorLoad + registrations.Count > defaultAdvisorQuota)
                return (false, $"Giảng viên đã vượt hạn mức theo dõi ({currentAdvisorLoad + registrations.Count}/{defaultAdvisorQuota} SV).");
        }

        // 3. Lưu cập nhật
        var now = DateTime.UtcNow;
        foreach (var reg in registrations)
        {
            if (!string.IsNullOrWhiteSpace(advisorUserId))
                reg.AdvisorUserId = advisorUserId;

            if (companyMentorId.HasValue)
                reg.CompanyMentorId = companyMentorId.Value;

            if (!string.IsNullOrWhiteSpace(note))
                reg.SupervisionNote = note.Trim();

            reg.SupervisionAssignedAt = now;
            reg.SupervisionAssignedByUserId = currentUserId;
            reg.UpdatedAt = now;
        }

        await _context.SaveChangesAsync();
        return (true, $"Đã gán phụ trách thành công cho {registrations.Count} sinh viên.");
    }

    public async Task<(bool Success, string Message)> ClearAssignmentAsync(
        ulong registrationId,
        bool clearAdvisor,
        bool clearMentor,
        string currentUserId)
    {
        var reg = await _context.InternshipRegistrations.FindAsync(registrationId);
        if (reg == null)
            return (false, "Không tìm thấy hồ sơ thực tập.");

        if (clearAdvisor) reg.AdvisorUserId = null;
        if (clearMentor) reg.CompanyMentorId = null;

        reg.SupervisionAssignedAt = DateTime.UtcNow;
        reg.SupervisionAssignedByUserId = currentUserId;
        reg.UpdatedAt = DateTime.UtcNow;

        await _context.SaveChangesAsync();
        return (true, "Đã gỡ thông tin phân công phụ trách.");
    }

    public async Task<(bool Success, string Message, CompanyMentor? Mentor)> CreateMentorAsync(
        ulong internshipPlaceId,
        string fullName,
        string? jobTitle,
        string? department,
        string? phone,
        string? email,
        int maxStudents)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return (false, "Vui lòng nhập họ tên người hướng dẫn.", null);

        var placeExists = await _context.InternshipPlaces.AnyAsync(p => p.Id == internshipPlaceId);
        if (!placeExists)
            return (false, "Đơn vị thực tập không tồn tại.", null);

        var mentor = new CompanyMentor
        {
            InternshipPlaceId = internshipPlaceId,
            FullName = fullName.Trim(),
            JobTitle = jobTitle?.Trim(),
            Department = department?.Trim(),
            Phone = phone?.Trim(),
            Email = email?.Trim(),
            MaxStudents = maxStudents > 0 ? maxStudents : 5,
            IsActive = true
        };

        _context.CompanyMentors.Add(mentor);
        await _context.SaveChangesAsync();
        return (true, $"Đã thêm người hướng dẫn {mentor.FullName}.", mentor);
    }
}