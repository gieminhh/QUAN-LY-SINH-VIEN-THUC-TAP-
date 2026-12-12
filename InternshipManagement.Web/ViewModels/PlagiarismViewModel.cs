using InternshipManagement.Web.Models;
namespace InternshipManagement.Web.ViewModels;
public class PlagiarismViewModel
{
    public ReportAttachment Attachment { get; set; } = null!;
    public PlagiarismScan? Scan { get; set; }
    public List<SimilaritySource> Sources { get; set; } = [];
    public bool CanScan { get; set; }
    public bool IsConfigured { get; set; }
    public bool Sandbox { get; set; }
}
