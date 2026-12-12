using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Services;

/// <summary>
/// Projects the authoritative tables (users, supervision assignments, internship registrations, places and mentors)
/// into the read models used by tracking, assessment and outcomes: student_profiles, lecturer_profiles, companies,
/// placement_mentors and student_assignments. It never writes to the authoritative tables.
/// </summary>
public class DomainSync(ApplicationDbContext db)
{
    static readonly SemaphoreSlim Gate = new(1, 1);
    static DateTime lastRun = DateTime.MinValue;
    static readonly TimeSpan Throttle = TimeSpan.FromSeconds(20);

    public async Task RunAsync(bool force = false, CancellationToken token = default)
    {
        if (!force && DateTime.UtcNow - lastRun < Throttle) return;
        await Gate.WaitAsync(token);
        try
        {
            if (!force && DateTime.UtcNow - lastRun < Throttle) return;
            await SyncAsync(token);
            lastRun = DateTime.UtcNow;
        }
        catch (DbUpdateException)
        {
            // A concurrent node projected the same rows first; the next run reconciles.
            db.ChangeTracker.Clear();
        }
        finally { Gate.Release(); }
    }

    async Task Commit(CancellationToken token)
    {
        // acceptAll=false bypasses audit logging: projections are derived data, not user edits.
        await db.SaveChangesAsync(false, token);
        db.ChangeTracker.AcceptAllChanges();
    }

    async Task SyncAsync(CancellationToken token)
    {
        var roleIds = await db.Roles.Where(r => r.Name == AppRoles.Student || r.Name == AppRoles.Lecturer).ToDictionaryAsync(r => r.Name!, r => r.Id, token);
        var studentRole = roleIds.GetValueOrDefault(AppRoles.Student);
        var lecturerRole = roleIds.GetValueOrDefault(AppRoles.Lecturer);

        // Students
        var students = await db.Users.AsNoTracking().Where(u => u.StudentCode != null && u.MajorId != null &&
            db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == studentRole)).Select(u => new { u.Id, u.StudentCode, u.MajorId }).ToListAsync(token);
        var profiles = await db.StudentProfiles.ToDictionaryAsync(p => p.UserId, token);
        var usedCodes = profiles.Values.Select(p => p.StudentCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var u in students)
        {
            if (profiles.TryGetValue(u.Id, out var p))
            {
                if (p.StudentCode != u.StudentCode || p.MajorId != u.MajorId) { p.StudentCode = u.StudentCode!; p.MajorId = u.MajorId!.Value; p.UpdatedAt = DateTime.UtcNow; }
            }
            else if (usedCodes.Add(u.StudentCode!)) db.StudentProfiles.Add(new StudentProfile { UserId = u.Id, StudentCode = u.StudentCode!, MajorId = u.MajorId!.Value });
        }

        // Lecturers
        var majors = await db.Majors.AsNoTracking().ToDictionaryAsync(m => m.Id, m => m.FacultyId, token);
        var facultyScopes = await db.UserRoleScopes.AsNoTracking().Where(s => s.FacultyId != null).GroupBy(s => s.UserId)
            .Select(g => new { g.Key, Faculty = g.Min(s => s.FacultyId) }).ToDictionaryAsync(x => x.Key, x => x.Faculty, token);
        var lecturers = await db.Users.AsNoTracking().Where(u => db.UserRoles.Any(ur => ur.UserId == u.Id && ur.RoleId == lecturerRole))
            .Select(u => new { u.Id, u.UserName, u.MajorId }).ToListAsync(token);
        var lecturerProfiles = await db.LecturerProfiles.ToDictionaryAsync(p => p.UserId, token);
        foreach (var u in lecturers)
        {
            ulong? faculty = u.MajorId.HasValue && majors.TryGetValue(u.MajorId.Value, out var f) ? f : facultyScopes.GetValueOrDefault(u.Id);
            if (faculty == null) continue;
            if (lecturerProfiles.TryGetValue(u.Id, out var p)) { if (p.FacultyId != faculty) { p.FacultyId = faculty.Value; p.UpdatedAt = DateTime.UtcNow; } }
            else db.LecturerProfiles.Add(new LecturerProfile { UserId = u.Id, LecturerCode = "GV-" + (u.UserName ?? u.Id), FacultyId = faculty.Value });
        }

        // Companies and mentors
        var places = await db.InternshipPlaces.AsNoTracking().ToListAsync(token);
        var companies = await db.Companies.ToDictionaryAsync(c => c.RegistrationCode, token);
        foreach (var place in places)
        {
            var code = "IP-" + place.Id;
            var status = place.IsActive && place.CooperationStatus == BusinessCooperationStatuses.ActivePartner ? "APPROVED" : "SUSPENDED";
            if (companies.TryGetValue(code, out var c)) { c.Name = place.Name; c.Status = status; }
            else
            {
                var company = new CompanyRegistration { OwnerUserId = place.CreatedByUserId, RegistrationCode = code, Name = place.Name, Status = status,
                    Email = place.ContactEmail ?? "n/a@example.invalid", ContactName = place.ContactPerson ?? place.Name, Address = place.Address ?? "—" };
                companies[code] = company;
                db.Companies.Add(company);
            }
        }
        await Commit(token);

        var companyByPlace = companies.Values.Where(c => c.RegistrationCode.StartsWith("IP-")).ToDictionary(c => ulong.Parse(c.RegistrationCode[3..]), c => c.Id);
        var sourceMentors = await db.CompanyMentors.AsNoTracking().Where(m => m.UserId != null).ToListAsync(token);
        var mentors = await db.PlacementMentors.ToListAsync(token);
        foreach (var m in sourceMentors)
        {
            if (!companyByPlace.TryGetValue(m.InternshipPlaceId, out var companyId)) continue;
            var existing = mentors.FirstOrDefault(x => x.CompanyId == companyId && x.UserId == m.UserId);
            if (existing != null) existing.Name = m.FullName;
            else { var created = new PlacementMentor { CompanyId = companyId, UserId = m.UserId!, Name = m.FullName }; mentors.Add(created); db.PlacementMentors.Add(created); }
        }
        await Commit(token);

        // Assignments
        var studentByUser = await db.StudentProfiles.AsNoTracking().ToDictionaryAsync(p => p.UserId, p => p.Id, token);
        var lecturerByUser = await db.LecturerProfiles.AsNoTracking().ToDictionaryAsync(p => p.UserId, p => p.Id, token);
        var mentorBySource = sourceMentors.Where(m => companyByPlace.ContainsKey(m.InternshipPlaceId))
            .ToDictionary(m => m.Id, m => mentors.First(x => x.CompanyId == companyByPlace[m.InternshipPlaceId] && x.UserId == m.UserId).Id);
        var registrations = await db.InternshipRegistrations.AsNoTracking().Where(r => r.ApprovalStatus == InternshipRegistrationStatuses.Approved)
            .ToListAsync(token);
        var registrationByKey = registrations.GroupBy(r => (r.CampaignId, r.StudentUserId)).ToDictionary(g => g.Key, g => g.OrderByDescending(r => r.Id).First());

        var wanted = new Dictionary<(ulong Campaign, string Student), (string Lecturer, ulong? Mentor, string By)>();
        var supervision = await db.LecturerCampaignAssignments.AsNoTracking()
            .Where(a => a.Status == LecturerAssignmentStatuses.Assigned || a.Status == LecturerAssignmentStatuses.ApprovedException).ToListAsync(token);
        foreach (var a in supervision)
        {
            ulong? mentor = registrationByKey.TryGetValue((a.CampaignId, a.StudentUserId), out var r) && r.CompanyMentorId.HasValue &&
                mentorBySource.TryGetValue(r.CompanyMentorId.Value, out var mid) ? mid : null;
            wanted[(a.CampaignId, a.StudentUserId)] = (a.LecturerUserId, mentor, a.ReviewedByUserId ?? a.LecturerUserId);
        }
        foreach (var r in registrations.Where(r => r.AdvisorUserId != null))
        {
            if (wanted.ContainsKey((r.CampaignId, r.StudentUserId))) continue;
            ulong? mentor = r.CompanyMentorId.HasValue && mentorBySource.TryGetValue(r.CompanyMentorId.Value, out var mid) ? mid : null;
            wanted[(r.CampaignId, r.StudentUserId)] = (r.AdvisorUserId!, mentor, r.SupervisionAssignedByUserId ?? r.AdvisorUserId!);
        }

        var current = await db.StudentAssignments.ToListAsync(token);
        var byKey = current.ToDictionary(a => (a.CampaignId, a.StudentProfileId));
        foreach (var (key, value) in wanted)
        {
            if (!studentByUser.TryGetValue(key.Student, out var studentId) || !lecturerByUser.TryGetValue(value.Lecturer, out var lecturerId)) continue;
            if (byKey.TryGetValue((key.Campaign, studentId), out var existing))
            {
                // Keep the placement the outcomes workflow recorded itself (transfer/withdrawal) once it diverges from the source.
                if (existing.LecturerProfileId != lecturerId) existing.LecturerProfileId = lecturerId;
                if (existing.CompanyMentorId == null && value.Mentor != null && !await db.PlacementChanges.AnyAsync(c => c.AssignmentId == existing.Id, token))
                    existing.CompanyMentorId = value.Mentor;
            }
            else db.StudentAssignments.Add(new StudentAssignment { CampaignId = key.Campaign, StudentProfileId = studentId, LecturerProfileId = lecturerId,
                CompanyMentorId = value.Mentor, AssignedBy = value.By });
        }
        await Commit(token);
    }
}
