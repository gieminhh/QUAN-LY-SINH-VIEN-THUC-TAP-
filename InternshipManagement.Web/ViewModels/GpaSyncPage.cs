using InternshipManagement.Web.Models;
using Microsoft.AspNetCore.Http;

namespace InternshipManagement.Web.ViewModels;

public sealed class GpaSyncPage
{
    public IFormFile? CsvFile { get; set; }
    public SyncLog? Result { get; set; }
    public IReadOnlyList<SyncLog> RecentLogs { get; set; } = Array.Empty<SyncLog>();
}
