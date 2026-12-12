using System.Security.Claims;
using System.Text.Json;
using InternshipManagement.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
namespace InternshipManagement.Web.Controllers;

[Authorize]
public class PlagiarismController(PlagiarismService scans, IOptions<CopyleaksOptions> options) : Controller
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    [HttpGet]
    public async Task<IActionResult> Details(ulong id)
    {
        var model = await scans.Details(Actor, id);
        return model == null ? NotFound() : View(model);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(ulong attachmentId, bool consent, CancellationToken cancellationToken)
    {
        var result = await scans.Start(Actor, attachmentId, consent, cancellationToken);
        TempData[result.Success ? "SuccessMessage" : "ErrorMessage"] = result.Message;
        return RedirectToAction(nameof(Details), new { id = attachmentId });
    }
    [AllowAnonymous, HttpPost("api/copyleaks/{scanId}/{status}"), RequestSizeLimit(2 * 1024 * 1024)]
    public async Task<IActionResult> Callback(string scanId, string status, [FromBody] JsonElement body)
    {
        if (!options.Value.AcceptsToken(scanId, Request.Headers["X-Copyleaks-Token"].ToString())) return Unauthorized();
        if (scanId.Length != 32 || !scanId.All(Uri.IsHexDigit) || status is not ("completed" or "error")) return BadRequest();
        try { return await scans.Receive(scanId, status, body) ? Ok() : NotFound(); }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or InvalidOperationException or FormatException)
        { return BadRequest("Kết quả không đúng định dạng."); }
    }
}
