using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;
using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.ViewModels;

public class AssignmentChangeForm
{
    [Required] public string Kind { get; set; } = AssignmentChangeKinds.Topic;
    [Required] public ulong SourceId { get; set; }
    [Required] public ulong TargetValueId { get; set; }
    public ulong? TargetGroupId { get; set; }
    [Required(ErrorMessage = "Vui lòng nhập lý do xin đổi.")]
    [StringLength(2000)] public string Reason { get; set; } = "";
    public IFormFile? Document { get; set; }
    public List<SelectListItem> Sources { get; set; } = [];
    public List<SelectListItem> Targets { get; set; } = [];
    public List<SelectListItem> Groups { get; set; } = [];
}

public class AssignmentChangeDetails
{
    public AssignmentChangeRequest Request { get; set; } = null!;
    public bool CanReview { get; set; }
    public bool CanCancel { get; set; }
    public string? DocumentName { get; set; }
}
