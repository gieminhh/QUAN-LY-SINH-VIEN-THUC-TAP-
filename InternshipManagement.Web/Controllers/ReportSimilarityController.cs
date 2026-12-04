using System.Security.Claims;
using System.Text.Json;
using InternshipManagement.Web.Data;
using InternshipManagement.Web.Models;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace InternshipManagement.Web.Controllers;

[Authorize(Roles = $"{AppRoles.Student},{AppRoles.Lecturer},{AppRoles.Admin},{AppRoles.TrainingManager},{AppRoles.FacultyManager}")]
public class ReportSimilarityController(ApplicationDbContext db, ReportSimilarityService reports, IOptions<CopyleaksOptions> options) : Controller
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";

    [HttpGet]
    public async Task<IActionResult> Index(int page = 1)
    {
        var query = await reports.VisibleTo(Actor);
        var total = await query.CountAsync();
        page = Math.Clamp(page, 1, Math.Max(1, (total + 19) / 20));
        ViewBag.PageNumber = page;
        ViewBag.TotalPages = Math.Max(1, (total + 19) / 20);
        ViewBag.IsConfigured = options.Value.IsConfigured;
        return View(await query.Include(r => r.Owner).Include(r => r.Campaign).Include(r => r.Scan)
            .OrderByDescending(r => r.UploadedAt).ThenByDescending(r => r.Id).Skip((page - 1) * 20).Take(20).ToListAsync());
    }

    [HttpGet, Authorize(Roles = AppRoles.Student)]
    public async Task<IActionResult> Upload()
    {
        var form = new SimilarityUploadForm();
        await PopulateCampaigns(form);
        return View(form);
    }

    [HttpPost, Authorize(Roles = AppRoles.Student), ValidateAntiForgeryToken]
    [RequestSizeLimit(16 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 16 * 1024 * 1024)]
    public async Task<IActionResult> Upload(SimilarityUploadForm form, CancellationToken cancellationToken)
    {
        if (ModelState.IsValid)
        {
            var result = await reports.Upload(Actor, form, cancellationToken);
            if (result.Success)
            {
                TempData["SuccessMessage"] = result.Message;
                return RedirectToAction(nameof(Details), new { id = result.ReportId });
            }
            ModelState.AddModelError("", result.Message);
        }
        await PopulateCampaigns(form);
        return View(form);
    }

    [HttpGet]
    public async Task<IActionResult> Details(ulong id)
    {
        var model = await reports.Details(Actor, id);
        return model is null ? NotFound() : View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Download(ulong id)
    {
        var report = await (await reports.VisibleTo(Actor)).SingleOrDefaultAsync(r => r.Id == id);
        if (report is null) return NotFound();
        var content = await db.Set<SimilarityReportContent>().SingleOrDefaultAsync(c => c.ReportId == id);
        if (content is null) return NotFound();
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers.CacheControl = "private, no-store";
        return File(content.Data, report.ContentType, report.FileName);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Permission(ulong id, int revision, bool allow)
    {
        if (!ModelState.IsValid) return BadRequest();
        var result = await reports.SetPermission(Actor, id, revision, allow);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(ulong id, bool consent, CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid) return BadRequest();
        var result = await reports.Start(Actor, id, consent, cancellationToken);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    [AllowAnonymous, HttpPost("api/report-similarity/copyleaks/{scanId}/{status}"), RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> Callback(string scanId, string status, [FromBody] JsonElement body)
    {
        if (scanId.Length != 32 || !scanId.All(Uri.IsHexDigit) || status is not ("completed" or "error")) return BadRequest();
        if (!options.Value.AcceptsToken(scanId, Request.Headers["X-Copyleaks-Token"].ToString())) return Unauthorized();
        if (!ModelState.IsValid) return BadRequest();
        try { return await reports.Receive(scanId, status, body) ? Ok() : NotFound(); }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or InvalidOperationException or FormatException)
        { return BadRequest("Kết quả không đúng định dạng."); }
    }

    private async Task PopulateCampaigns(SimilarityUploadForm form) => form.Campaigns = await (await reports.UploadCampaigns(Actor))
        .OrderByDescending(c => c.Id).Select(c => new SelectListItem(c.Name, c.Id.ToString())).ToListAsync();
}
