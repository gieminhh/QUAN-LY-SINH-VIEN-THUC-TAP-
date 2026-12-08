using System.ComponentModel.DataAnnotations;
using InternshipManagement.Web.Models;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace InternshipManagement.Web.ViewModels.InternshipChanges;

public class InternshipChangeRequestFormViewModel
{
    [Required]
    public string ChangeType { get; set; } = InternshipChangeTypes.InternshipPlace;

    [Required]
    public string Source { get; set; } = string.Empty;

    [Range(1, ulong.MaxValue)]
    public ulong TargetId { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập lý do xin thay đổi.")]
    [StringLength(4000)]
    [Display(Name = "Lý do xin thay đổi")]
    public string Reason { get; set; } = string.Empty;

    [Display(Name = "Tài liệu minh chứng (PDF, DOC, DOCX, JPG, PNG - tối đa 10MB)")]
    public IFormFile? EvidenceFile { get; set; }

    public List<SelectListItem> SourceOptions { get; set; } = new();
    public List<SelectListItem> TopicOptions { get; set; } = new();
    public List<SelectListItem> PlaceOptions { get; set; } = new();
}

public class InternshipChangeRequestListViewModel
{
    public List<InternshipChangeRequest> Requests { get; set; } = new();
    public bool IsReviewer { get; set; }
}
