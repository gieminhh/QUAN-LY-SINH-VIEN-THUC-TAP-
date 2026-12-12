using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using InternshipManagement.Web.Services;
using InternshipManagement.Web.ViewModels;
namespace InternshipManagement.Web.Controllers;
[Authorize]
public class InternshipTrackingController(InternshipTrackingService tracking) : Controller
{
    private string Actor => User.FindFirstValue(ClaimTypes.NameIdentifier)!;
    public async Task<IActionResult> Index() => View(await tracking.Overview(Actor));
    public async Task<IActionResult> Details(ulong id)
    {
        var model = await tracking.Details(Actor, id);
        return model == null ? NotFound() : View(model);
    }
    [HttpGet]
    public async Task<IActionResult> Plan(ulong assignmentId, ulong id = 0)
    {
        var model = await tracking.Plan(Actor, assignmentId, id);
        return model == null ? NotFound() : View(model);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Plan(PlanForm model)
    {
        if (!ModelState.IsValid) return View(model);
        var error = await tracking.SavePlan(Actor, model);
        if (error != null) { ModelState.AddModelError("", error); return View(model); }
        TempData["SuccessMessage"] = "Đã lưu kế hoạch tuần.";
        return RedirectToAction(nameof(Details), new { id = model.AssignmentId });
    }
    [HttpGet]
    public async Task<IActionResult> Meeting(ulong assignmentId, ulong id = 0)
    {
        var model = await tracking.Meeting(Actor, assignmentId, id);
        return model == null ? NotFound() : View(model);
    }
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Meeting(MeetingForm model)
    {
        if (!ModelState.IsValid) return View(model);
        var error = await tracking.SaveMeeting(Actor, model);
        if (error != null) { ModelState.AddModelError("", error); return View(model); }
        TempData["SuccessMessage"] = model.Confirm ? "Đã xác nhận buổi hướng dẫn." : "Đã lưu lịch hướng dẫn.";
        return RedirectToAction(nameof(Details), new { id = model.AssignmentId });
    }
}
