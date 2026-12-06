using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Student},{AppRoles.Lecturer},{AppRoles.Admin}")]
public class TaiLieuThucTapController : Controller
{
    private const long MaxFileSize = 5 * 1024 * 1024;
    private static readonly string[] AllowedExtensions = { ".pdf", ".jpg", ".png" };

    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IWebHostEnvironment _environment;

    public TaiLieuThucTapController(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        IWebHostEnvironment environment)
    {
        _context = context;
        _userManager = userManager;
        _environment = environment;
    }

    [HttpGet]
    public async Task<IActionResult> Index(LoaiTaiLieu? loaiTaiLieu, TrangThaiTaiLieu? trangThai)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return Forbid();

        var isStudent = User.IsInRole(AppRoles.Student);
        var query = _context.TaiLieuThucTaps
            .AsNoTracking()
            .Include(t => t.SinhVien)
            .Include(t => t.NguoiDuyet)
            .AsQueryable();

        if (isStudent)
            query = query.Where(t => t.SinhVienId == user.Id);
        if (loaiTaiLieu.HasValue)
            query = query.Where(t => t.LoaiTaiLieu == loaiTaiLieu.Value);
        if (trangThai.HasValue)
            query = query.Where(t => t.TrangThai == trangThai.Value);

        ViewBag.LoaiTaiLieu = loaiTaiLieu?.ToString() ?? string.Empty;
        ViewBag.TrangThai = trangThai?.ToString() ?? string.Empty;

        var documents = await query
            .OrderByDescending(t => t.NgayTai)
            .ThenByDescending(t => t.Id)
            .ToListAsync();

        var comparisonReports = await _context.TaiLieuThucTaps
            .AsNoTracking()
            .Where(t => t.LoaiTaiLieu == LoaiTaiLieu.BaoCaoThucTap
                && t.ChoPhepDoiChieu
                && t.NoiDungSha256 != null)
            .Select(t => new TaiLieuThucTap
            {
                Id = t.Id,
                SinhVienId = t.SinhVienId,
                LoaiTaiLieu = t.LoaiTaiLieu,
                ChoPhepDoiChieu = t.ChoPhepDoiChieu,
                NoiDungSha256 = t.NoiDungSha256
            })
            .ToListAsync();
        ViewBag.SimilarityMatches = ReportSimilarityChecker.FindExactFileMatchCounts(comparisonReports);

        return View(documents);
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Student)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Upload(
        LoaiTaiLieu loaiTaiLieu,
        IFormFile? file,
        bool allowComparison = false)
    {
        if (!Enum.IsDefined(typeof(LoaiTaiLieu), loaiTaiLieu))
        {
            TempData["ErrorMessage"] = "Loại tài liệu không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        if (file == null || file.Length == 0)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn tệp tài liệu.";
            return RedirectToAction(nameof(Index));
        }

        if (file.Length > MaxFileSize)
        {
            TempData["ErrorMessage"] = "Tệp tải lên không được vượt quá 5MB.";
            return RedirectToAction(nameof(Index));
        }

        var originalFileName = Path.GetFileName(file.FileName);
        if (originalFileName.Length > 255)
        {
            TempData["ErrorMessage"] = "Tên tệp không được vượt quá 255 ký tự.";
            return RedirectToAction(nameof(Index));
        }

        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
        {
            TempData["ErrorMessage"] = "Chỉ chấp nhận tệp PDF, JPG hoặc PNG.";
            return RedirectToAction(nameof(Index));
        }

        if (loaiTaiLieu == LoaiTaiLieu.BaoCaoThucTap && extension != ".pdf")
        {
            TempData["ErrorMessage"] = "Báo cáo thực tập chỉ chấp nhận tệp PDF.";
            return RedirectToAction(nameof(Index));
        }

        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return Forbid();

        string? contentHash = null;
        if (loaiTaiLieu == LoaiTaiLieu.BaoCaoThucTap)
        {
            await using var readStream = file.OpenReadStream();
            contentHash = Convert.ToHexString(await System.Security.Cryptography.SHA256.HashDataAsync(readStream));
        }

        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var uploadFolder = GetUploadFolder();
        Directory.CreateDirectory(uploadFolder);

        var filePath = Path.Combine(uploadFolder, storedFileName);
        await using (var stream = new FileStream(
            filePath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true))
        {
            await file.CopyToAsync(stream);
        }

        _context.TaiLieuThucTaps.Add(new TaiLieuThucTap
        {
            SinhVienId = user.Id,
            LoaiTaiLieu = loaiTaiLieu,
            TrangThai = TrangThaiTaiLieu.ChoXacMinh,
            TenFileGoc = originalFileName,
            DuongDanLuu = storedFileName,
            NgayTai = DateTime.UtcNow,
            NoiDungSha256 = contentHash,
            ChoPhepDoiChieu = loaiTaiLieu == LoaiTaiLieu.BaoCaoThucTap && allowComparison
        });

        await _context.SaveChangesAsync();
        TempData["SuccessMessage"] = "Đã tải tài liệu lên thành công.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Student)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetComparisonPermission(ulong id, bool allowComparison)
    {
        var document = await _context.TaiLieuThucTaps
            .FirstOrDefaultAsync(t => t.Id == id);
        if (document == null)
            return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null || document.SinhVienId != user.Id)
            return Forbid();

        if (document.LoaiTaiLieu != LoaiTaiLieu.BaoCaoThucTap)
            return BadRequest();

        if (allowComparison && string.IsNullOrEmpty(document.NoiDungSha256))
        {
            TempData["ErrorMessage"] = "Không thể bật đối chiếu cho báo cáo chưa có mã kiểm tra.";
            return RedirectToAction(nameof(Index));
        }

        document.ChoPhepDoiChieu = allowComparison;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = allowComparison
            ? "Đã cho phép dùng báo cáo trong đối chiếu tham khảo."
            : "Đã tắt quyền dùng báo cáo trong đối chiếu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Download(ulong id)
    {
        var document = await _context.TaiLieuThucTaps
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == id);
        if (document == null)
            return NotFound();

        if (User.IsInRole(AppRoles.Student))
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null || document.SinhVienId != user.Id)
                return Forbid();
        }
        else if (!User.IsInRole(AppRoles.Lecturer) && !User.IsInRole(AppRoles.Admin))
        {
            return Forbid();
        }

        var storedFileName = Path.GetFileName(document.DuongDanLuu);
        var filePath = Path.Combine(GetUploadFolder(), storedFileName);
        if (!System.IO.File.Exists(filePath))
            return NotFound();

        return PhysicalFile(filePath, "application/octet-stream", document.TenFileGoc);
    }

    [HttpPost]
    [Authorize(Roles = $"{AppRoles.Lecturer},{AppRoles.Admin}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> XacMinh(ulong id, TrangThaiTaiLieu trangThai, string? ghiChu)
    {
        if (trangThai != TrangThaiTaiLieu.DaDuyet && trangThai != TrangThaiTaiLieu.TuChoi)
        {
            TempData["ErrorMessage"] = "Trạng thái xác minh không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        var document = await _context.TaiLieuThucTaps.FindAsync(id);
        if (document == null)
            return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null)
            return Forbid();

        document.TrangThai = trangThai;
        document.NguoiDuyetId = user.Id;
        document.NgayDuyet = DateTime.UtcNow;
        document.GhiChu = ghiChu;
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = trangThai == TrangThaiTaiLieu.DaDuyet
            ? "Đã duyệt tài liệu."
            : "Đã từ chối tài liệu.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [Authorize(Roles = AppRoles.Student)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(ulong id)
    {
        var document = await _context.TaiLieuThucTaps
            .FirstOrDefaultAsync(t => t.Id == id);
        if (document == null)
            return NotFound();

        var user = await _userManager.GetUserAsync(User);
        if (user == null || document.SinhVienId != user.Id)
            return Forbid();

        if (document.TrangThai == TrangThaiTaiLieu.DaDuyet)
        {
            TempData["ErrorMessage"] = "Không thể xóa tài liệu đã được duyệt.";
            return RedirectToAction(nameof(Index));
        }

        var filePath = Path.Combine(GetUploadFolder(), Path.GetFileName(document.DuongDanLuu));
        if (System.IO.File.Exists(filePath))
            System.IO.File.Delete(filePath);

        _context.TaiLieuThucTaps.Remove(document);
        await _context.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã xóa tài liệu.";
        return RedirectToAction(nameof(Index));
    }

    private string GetUploadFolder()
    {
        return Path.Combine(_environment.ContentRootPath, "App_Data", "tailieu");
    }
}
