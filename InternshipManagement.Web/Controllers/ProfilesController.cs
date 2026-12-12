
using System.Data.Common;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels.Profiles;

namespace InternshipManagement.Web.Controllers;

[Authorize]
public class ProfilesController : Controller
{
    private const long MaxCvSize = 5 * 1024 * 1024;

    private readonly ApplicationDbContext _context;
    private readonly SupervisionService _supervision;
    private readonly ITimeLimitedDataProtector _supervisionProtector;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IUserScopeService _scopeService;
    private readonly IWebHostEnvironment _environment;
    private readonly ILogger<ProfilesController> _logger;

    public ProfilesController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IUserScopeService scopeService,
        IWebHostEnvironment environment,
        ILogger<ProfilesController> logger,
        SupervisionService supervision,
        IDataProtectionProvider protection)
    {
        _context = context;
        _supervision = supervision;
        _supervisionProtector = protection.CreateProtector("SupervisionPreview.v1").ToTimeLimitedDataProtector();
        _userManager = userManager;
        _scopeService = scopeService;
        _environment = environment;
        _logger = logger;
    }

    // =========================
    // HỒ SƠ CÁ NHÂN
    // =========================

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Challenge();

        var model = await CreateProfileViewModelAsync(user);

        if (!model.IsStudent && !model.IsLecturer)
            return Forbid();

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(ProfileEditViewModel model)
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Challenge();

        var roles = await _userManager.GetRolesAsync(user);

        model.IsStudent = roles.Contains(AppRoles.Student);
        model.IsLecturer = roles.Contains(AppRoles.Lecturer);
        model.ExistingCvFileName = user.CvStoredFileName;

        await PopulateMajorOptionsAsync(model);

        if (!model.IsStudent && !model.IsLecturer)
            return Forbid();

        if (model.IsStudent &&
            model.MajorId.HasValue &&
            !await _context.Majors.AnyAsync(m =>
                m.Id == model.MajorId && m.IsActive))
        {
            ModelState.AddModelError(
                nameof(model.MajorId),
                "Ngành đã chọn không tồn tại hoặc không còn hoạt động.");
        }

        string? newCvFileName = null;

        if (model.CvFile != null)
        {
            if (model.CvFile.Length == 0 ||
                model.CvFile.Length > MaxCvSize ||
                !string.Equals(
                    Path.GetExtension(model.CvFile.FileName),
                    ".pdf",
                    StringComparison.OrdinalIgnoreCase))
            {
                ModelState.AddModelError(
                    nameof(model.CvFile),
                    "CV phải là tệp PDF có dung lượng tối đa 5 MB.");
            }
            else
            {
                await using var stream = model.CvFile.OpenReadStream();

                var header = new byte[5];
                var bytesRead = await stream.ReadAsync(header);

                if (bytesRead != header.Length ||
                    !header.AsSpan().SequenceEqual("%PDF-"u8))
                {
                    ModelState.AddModelError(
                        nameof(model.CvFile),
                        "Tệp tải lên không có định dạng PDF hợp lệ.");
                }
            }
        }

        if (!ModelState.IsValid)
            return View(model);

        if (model.IsStudent)
        {
            user.ClassName = model.ClassName?.Trim();
            user.MajorId = model.MajorId;
            user.Skills = model.Skills?.Trim();
            user.Interests = model.Interests?.Trim();
            user.Gpa4 = model.Gpa.HasValue ? decimal.Round(model.Gpa.Value * 4 / model.GpaScale, 2) : null;
        }

        if (model.IsLecturer)
            user.LecturerSpecialty = model.LecturerSpecialty?.Trim();

        var oldCvFileName = user.CvStoredFileName;

        if (model.CvFile != null)
        {
            newCvFileName = $"{Guid.NewGuid():N}.pdf";

            try
            {
                var directory = GetCvDirectory();

                Directory.CreateDirectory(directory);

                var path = Path.Combine(directory, newCvFileName);

                await using var destination = new FileStream(
                    path,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None);

                await model.CvFile.CopyToAsync(destination);

                user.CvStoredFileName = newCvFileName;
            }
            catch (IOException ex)
            {
                _logger.LogError(
                    ex,
                    "Không thể lưu CV cho người dùng {UserId}.",
                    user.Id);

                ModelState.AddModelError(
                    nameof(model.CvFile),
                    "Không thể lưu CV lúc này. Vui lòng thử lại.");

                return View(model);
            }
            catch (UnauthorizedAccessException ex)
            {
                _logger.LogError(
                    ex,
                    "Không có quyền lưu CV cho người dùng {UserId}.",
                    user.Id);

                ModelState.AddModelError(
                    nameof(model.CvFile),
                    "Không thể lưu CV do lỗi quyền truy cập.");

                return View(model);
            }
        }

        var result = await _userManager.UpdateAsync(user);

        if (!result.Succeeded)
        {
            if (newCvFileName != null)
                DeleteCvFile(newCvFileName);

            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);

            return View(model);
        }

        if (oldCvFileName != null && newCvFileName != null)
            DeleteCvFile(oldCvFileName);

        TempData["SuccessMessage"] = "Đã cập nhật hồ sơ thành công.";

        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveCv()
    {
        var user = await _userManager.GetUserAsync(User);

        if (user == null)
            return Challenge();

        var oldCvFileName = user.CvStoredFileName;

        user.CvStoredFileName = null;

        var result = await _userManager.UpdateAsync(user);

        if (!result.Succeeded)
        {
            _logger.LogError(
                "Không thể cập nhật hồ sơ khi xóa CV của người dùng {UserId}: {Errors}",
                user.Id,
                string.Join("; ", result.Errors.Select(e => e.Description)));

            TempData["ErrorMessage"] =
                "Không thể xóa CV lúc này. Vui lòng thử lại.";

            return RedirectToAction(nameof(Index));
        }

        if (oldCvFileName != null)
            DeleteCvFile(oldCvFileName);

        TempData["SuccessMessage"] = "Đã xóa CV khỏi hồ sơ.";

        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> DownloadCv(string id)
    {
        var user = await _userManager.FindByIdAsync(id);

        if (user == null || string.IsNullOrWhiteSpace(user.CvStoredFileName))
            return NotFound();

        var currentUserId = _userManager.GetUserId(User);

        var canDownload =
            user.Id == currentUserId ||
            User.IsInRole(AppRoles.Admin);

        if (!canDownload &&
            user.MajorId.HasValue &&
            currentUserId != null &&
            (User.IsInRole(AppRoles.TrainingManager) ||
             User.IsInRole(AppRoles.FacultyManager)))
        {
            var accessibleCampaigns =
                await _scopeService.FilterAccessibleCampaignsAsync(
                    currentUserId,
                    _context.Campaigns);

            canDownload = await accessibleCampaigns
                .AnyAsync(c => c.MajorId == user.MajorId);
        }

        if (!canDownload)
            return Forbid();

        var path = Path.Combine(
            GetCvDirectory(),
            user.CvStoredFileName);

        if (!System.IO.File.Exists(path))
            return NotFound();

        return PhysicalFile(path, "application/pdf", "CV.pdf");
    }

    // =========================
    // QUẢN LÝ GIẢNG VIÊN
    // =========================

    [Authorize(Roles = $"{AppRoles.Admin},{AppRoles.TrainingManager},{AppRoles.FacultyManager}")]
    [HttpGet]
    public async Task<IActionResult> Manage(ulong? campaignId)
    {
        var currentUserId = _userManager.GetUserId(User)!;

        var query = _context.Campaigns
            .Include(c => c.Major)
            .ThenInclude(m => m!.Faculty)
            .AsQueryable();

        var accessibleCampaigns =
            await _scopeService.FilterReviewableCampaignsAsync(
                currentUserId,
                query);

        var campaigns = await accessibleCampaigns
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();

        if (campaigns.Count == 0)
            return View(new LecturerManagementViewModel());

        var selectedCampaignId = campaignId ?? campaigns[0].Id;

        var selectedCampaign = campaigns
            .FirstOrDefault(c => c.Id == selectedCampaignId);

        if (selectedCampaign == null || !await _supervision.CanManage(currentUserId, selectedCampaignId))
            return Forbid();

        var lecturers = (await _userManager.GetUsersInRoleAsync(AppRoles.Lecturer))
            .Where(u => u.IsActive)
            .OrderBy(u => u.FullName)
            .ToList();

        var students = (await _userManager.GetUsersInRoleAsync(AppRoles.Student))
            .Where(u => u.IsActive &&
                        u.MajorId == selectedCampaign.MajorId)
            .OrderBy(u => u.FullName)
            .ToList();

        // Lấy tất cả chiến dịch thuộc cùng học kỳ.
        // Quota được tính chung trên các chiến dịch này.
        var termCampaignIds = await _context.Campaigns
            .Where(c => c.TermId == selectedCampaign.TermId)
            .Select(c => c.Id)
            .ToListAsync();

        // Lấy quota của giảng viên theo học kỳ.
        var quotaRows = await _context.LecturerTermQuotas
            .Where(q => q.TermId == selectedCampaign.TermId)
            .ToDictionaryAsync(q => q.LecturerUserId);

        // Đếm số sinh viên đã được phân công trong toàn học kỳ.
        var assignedCounts = await _context.LecturerCampaignAssignments
            .Where(a =>
                termCampaignIds.Contains(a.CampaignId) &&
                (a.Status == LecturerAssignmentStatuses.Assigned ||
                 a.Status == LecturerAssignmentStatuses.ApprovedException))
            .GroupBy(a => a.LecturerUserId)
            .Select(g => new
            {
                LecturerUserId = g.Key,
                Count = g.Count()
            })
            .ToDictionaryAsync(
                g => g.LecturerUserId,
                g => g.Count);

        // Danh sách phân công vẫn hiển thị theo chiến dịch đang chọn.
        var assignments = await _context.LecturerCampaignAssignments
            .Where(a => a.CampaignId == selectedCampaignId)
            .Include(a => a.Lecturer)
            .Include(a => a.Student)
            .Include(a => a.ReviewedByUser)
            .OrderByDescending(a => a.CreatedAt)
            .ToListAsync();

        var policy = await _context.Set<SupervisionPolicy>().AsNoTracking().SingleOrDefaultAsync(p => p.CampaignId == selectedCampaignId);
        var assignmentIds = assignments.Select(a => a.Id).ToList();
        var audits = await _context.Set<SupervisionAssignmentAudit>().AsNoTracking().Where(a => assignmentIds.Contains(a.AssignmentId))
            .OrderByDescending(a => a.Id).ToListAsync();

        return View(new LecturerManagementViewModel
        {
            PreferTopicAuthor = policy?.PreferTopicAuthor ?? false,
            RequireSpecialtyMatch = policy?.RequireSpecialtyMatch ?? true,
            PolicyRevision = policy?.Revision ?? -1,
            CanEdit = selectedCampaign.Status != CampaignStatuses.Archived,
            CampaignId = selectedCampaignId,

            CampaignOptions = campaigns.Select(c => new SelectListItem
            {
                Value = c.Id.ToString(),
                Text = $"{c.Code} - {c.Name}"
            }).ToList(),

            Quotas = lecturers.Select(lecturer =>
            {
                quotaRows.TryGetValue(lecturer.Id, out var quota);
                assignedCounts.TryGetValue(lecturer.Id, out var count);

                return new LecturerQuotaRowViewModel
                {
                    LecturerUserId = lecturer.Id,
                    LecturerName = lecturer.FullName,
                    Specialty = lecturer.LecturerSpecialty ?? string.Empty,
                    QuotaId = quota?.Id,
                    Capacity = quota?.Capacity ?? 0,
                    AssignedCount = count
                };
            }).ToList(),

            LecturerOptions = lecturers
                .Where(l => quotaRows.ContainsKey(l.Id))
                .Select(l => new SelectListItem
                {
                    Value = l.Id,
                    Text = l.FullName
                })
                .ToList(),

            StudentOptions = students.Select(s => new SelectListItem
            {
                Value = s.Id,
                Text = $"{s.FullName} ({s.UserName})"
            }).ToList(),

            StudentProfiles = students.Select(s => new StudentProfileRowViewModel
            {
                UserId = s.Id,
                FullName = s.FullName,
                ClassName = s.ClassName ?? string.Empty,
                MajorName = selectedCampaign.Major?.Name ?? string.Empty,
                Skills = s.Skills ?? string.Empty,
                Interests = s.Interests ?? string.Empty,
                HasCv = !string.IsNullOrWhiteSpace(s.CvStoredFileName)
            }).ToList(),

            Assignments = assignments.Select(a => new LecturerAssignmentRowViewModel
            {
                Id = a.Id,
                Revision = a.Revision,
                LastChangeReason = audits.FirstOrDefault(x => x.AssignmentId == a.Id)?.Reason,
                CanAdjust = selectedCampaign.Status != CampaignStatuses.Archived && LecturerAssignmentStatuses.IsActive(a.Status),
                LecturerName = a.Lecturer?.FullName ?? a.LecturerUserId,
                StudentName = a.Student?.FullName ?? a.StudentUserId,
                Status = a.Status,
                ExceptionReason = a.ExceptionReason,
                ReviewedByName = a.ReviewedByUser?.FullName,
                ReviewedAt = a.ReviewedAt,
                CanReview = selectedCampaign.Status != CampaignStatuses.Archived && a.Status == LecturerAssignmentStatuses.PendingException
            }).ToList(),

            CanReviewExceptions = true
        });
    }

    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    private record SupervisionReceipt(string ActorId, ulong CampaignId, string Fingerprint);

    [Authorize(Policy = "RequireCampaignManager")]
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> SetQuota(SetLecturerQuotaViewModel model) => SupervisionResult(model.CampaignId,
        () => _supervision.SetQuota(Actor, model.CampaignId, model.LecturerUserId, model.Capacity), "Đã lưu quota theo học kỳ.");

    [Authorize(Policy = "RequireCampaignManager")]
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> AddAssignment(AddLecturerAssignmentViewModel model) => SupervisionResult(model.CampaignId,
        () => _supervision.Assign(Actor, model.CampaignId, model.StudentUserId, model.LecturerUserId, model.ExceptionReason),
        "Đã lưu phân công. Nếu vượt quota, yêu cầu đang chờ cán bộ duyệt ngoại lệ.");

    [Authorize(Policy = "RequireCampaignManager")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewException(ulong id, bool approve, int revision)
    {
        var item = await _context.LecturerCampaignAssignments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id);
        if (item is null) return NotFound();
        return await SupervisionResult(item.CampaignId, () => _supervision.ReviewException(Actor, id, revision, approve), "Đã lưu quyết định ngoại lệ.");
    }

    [Authorize(Policy = "RequireCampaignManager")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AdjustAssignment(ulong id, int revision, string? lecturerUserId, string? reason, bool cancel)
    {
        var item = await _context.LecturerCampaignAssignments.AsNoTracking().SingleOrDefaultAsync(a => a.Id == id);
        if (item is null) return NotFound();
        return await SupervisionResult(item.CampaignId, () => _supervision.Adjust(Actor, id, revision, lecturerUserId, reason ?? "", cancel),
            "Đã lưu điều chỉnh và lý do. Phân công thay thế vượt quota sẽ chờ duyệt ngoại lệ.");
    }

    [Authorize(Policy = "RequireCampaignManager")]
    [HttpPost, ValidateAntiForgeryToken]
    public Task<IActionResult> SaveSupervisionPolicy(ulong campaignId, bool preferTopicAuthor, bool requireSpecialtyMatch, int revision) =>
        SupervisionResult(campaignId, () => _supervision.SavePolicy(Actor, campaignId, preferTopicAuthor, requireSpecialtyMatch, revision), "Đã lưu chính sách gợi ý phân công.");

    [Authorize(Policy = "RequireCampaignManager")]
    [HttpGet]
    public async Task<IActionResult> SupervisionPreview(ulong campaignId)
    {
        if (!await _supervision.CanManage(Actor, campaignId)) return Forbid();
        var plan = await _supervision.Preview(campaignId);
        if (plan is null) return NotFound();
        var token = _supervisionProtector.Protect(JsonSerializer.Serialize(new SupervisionReceipt(Actor, campaignId, plan.Input.Fingerprint)), TimeSpan.FromMinutes(30));
        return View(new SupervisionPreviewViewModel(plan, token));
    }

    [Authorize(Policy = "RequireCampaignManager")]
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ApplySupervision(ulong campaignId, string? token)
    {
        if (!await _supervision.CanManage(Actor, campaignId)) return Forbid();
        SupervisionReceipt? receipt;
        try { receipt = JsonSerializer.Deserialize<SupervisionReceipt>(_supervisionProtector.Unprotect(token ?? "")); }
        catch (Exception ex) when (ex is CryptographicException or ArgumentException or JsonException)
        { return BadRequest("Phiên gợi ý không hợp lệ hoặc đã hết hạn. Vui lòng xem lại."); }
        if (receipt?.ActorId != Actor || receipt.CampaignId != campaignId) return BadRequest();
        return await SupervisionResult(campaignId, () => _supervision.Apply(Actor, campaignId, receipt.Fingerprint), "Đã áp dụng các gợi ý hợp lệ trong hạn mức.");
    }

    private async Task<IActionResult> SupervisionResult(ulong campaignId, Func<Task<string?>> action, string success)
    {
        if (!await _supervision.CanManage(Actor, campaignId)) return Forbid();
        string? error;
        try { error = ModelState.IsValid ? await action() : "Dữ liệu không hợp lệ. Vui lòng kiểm tra lại."; }
        catch (Exception ex) when (ex is DbException or DbUpdateException)
        {
            _logger.LogWarning(ex, "Supervision update failed for campaign {CampaignId}", campaignId);
            error = "Chưa lưu được thay đổi. Dữ liệu có thể đã thay đổi ở phiên khác; vui lòng tải lại.";
        }
        TempData[error is null ? "SuccessMessage" : "ErrorMessage"] = error ?? success;
        return RedirectToAction(nameof(Manage), new { campaignId });
    }

    // =========================
    // CÁC HÀM HỖ TRỢ
    // =========================

    private async Task<ProfileEditViewModel> CreateProfileViewModelAsync(
        ApplicationUser user)
    {
        var roles = await _userManager.GetRolesAsync(user);

        var model = new ProfileEditViewModel
        {
            ClassName = user.ClassName,
            MajorId = user.MajorId,
            Skills = user.Skills,
            Interests = user.Interests,
            Gpa = user.Gpa4,
            GpaScale = 4,
            ExistingCvFileName = user.CvStoredFileName,
            LecturerSpecialty = user.LecturerSpecialty,
            IsStudent = roles.Contains(AppRoles.Student),
            IsLecturer = roles.Contains(AppRoles.Lecturer)
        };

        await PopulateMajorOptionsAsync(model);

        return model;
    }

    private async Task PopulateMajorOptionsAsync(ProfileEditViewModel model)
    {
        model.MajorOptions = await _context.Majors
            .Where(m => m.IsActive)
            .OrderBy(m => m.Name)
            .Select(m => new SelectListItem
            {
                Value = m.Id.ToString(),
                Text = $"{m.Name} ({m.Code})",
                Selected = model.MajorId == m.Id
            })
            .ToListAsync();
    }

    private string GetCvDirectory()
    {
        return Path.Combine(
            _environment.ContentRootPath,
            "App_Data",
            "CVs");
    }

    private void DeleteCvFile(string fileName)
    {
        var path = Path.Combine(GetCvDirectory(), fileName);

        try
        {
            if (System.IO.File.Exists(path))
                System.IO.File.Delete(path);
        }
        catch (IOException ex)
        {
            _logger.LogWarning(
                ex,
                "Không thể xóa CV cũ {CvFileName}.",
                fileName);
        }
        catch (UnauthorizedAccessException ex)
        {
            _logger.LogWarning(
                ex,
                "Không có quyền xóa CV cũ {CvFileName}.",
                fileName);
        }
    }
}
