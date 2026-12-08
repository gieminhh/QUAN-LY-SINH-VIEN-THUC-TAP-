using System.Security.Claims;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Controllers;

[Authorize(Roles = AppRoles.Admin)]
public sealed class GpaSyncController(ApplicationDbContext db, GpaSyncService service) : Controller
{
    private const long MaxFileSize = 5 * 1024 * 1024;

    [HttpGet]
    public async Task<IActionResult> Index()
    {
        return View(await CreatePage());
    }

    [HttpPost, ValidateAntiForgeryToken, RequestSizeLimit(MaxFileSize)]
    public async Task<IActionResult> Import(GpaSyncPage input)
    {
        if (input.CsvFile is null || input.CsvFile.Length == 0)
            ModelState.AddModelError(nameof(input.CsvFile), "Vui lòng chọn tệp CSV.");
        else if (input.CsvFile.Length > MaxFileSize)
            ModelState.AddModelError(nameof(input.CsvFile), "Tệp CSV không được vượt quá 5 MB.");
        else if (!string.Equals(Path.GetExtension(input.CsvFile.FileName), ".csv", StringComparison.OrdinalIgnoreCase))
            ModelState.AddModelError(nameof(input.CsvFile), "Chỉ chấp nhận tệp có phần mở rộng .csv.");

        if (!ModelState.IsValid)
            return View(nameof(Index), await CreatePage());

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? throw new InvalidOperationException("Không tìm thấy mã người dùng đang đăng nhập.");
        try
        {
            await using var stream = input.CsvFile!.OpenReadStream();
            input.Result = await service.ImportAsync(stream, input.CsvFile.FileName, userId);
        }
        catch (InvalidDataException exception)
        {
            ModelState.AddModelError(nameof(input.CsvFile), exception.Message);
        }

        input.CsvFile = null;
        input.RecentLogs = await RecentLogs();
        return View(nameof(Index), input);
    }

    private async Task<GpaSyncPage> CreatePage() =>
        new() { RecentLogs = await RecentLogs() };

    private Task<List<SyncLog>> RecentLogs() =>
        db.SyncLogs.AsNoTracking().OrderByDescending(log => log.StartedAt).ThenByDescending(log => log.Id)
            .Take(20).ToListAsync();
}
