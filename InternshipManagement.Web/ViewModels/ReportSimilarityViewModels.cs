using System.ComponentModel.DataAnnotations;
using InternshipManagement.Web.Models;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace InternshipManagement.Web.ViewModels;

public class SimilarityUploadForm
{
    public ulong CampaignId { get; set; }
    [Required(ErrorMessage = "Nhập tên báo cáo."), StringLength(250)] public string Title { get; set; } = "";
    [Required(ErrorMessage = "Chọn tệp PDF hoặc DOCX.")] public IFormFile? File { get; set; }
    public bool HasDocumentRights { get; set; }
    public bool AllowExternalScan { get; set; }
    public List<SelectListItem> Campaigns { get; set; } = [];
}

public class ReportSimilarityDetails
{
    public SimilarityReport Report { get; set; } = null!;
    public List<InternetSimilaritySource> Sources { get; set; } = [];
    public bool IsOwner { get; set; }
    public bool CanScan { get; set; }
    public bool IsConfigured { get; set; }
    public bool IsSandbox { get; set; }
}
