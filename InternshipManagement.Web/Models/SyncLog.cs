namespace InternshipManagement.Web.Models;

public sealed class SyncLog
{
    public ulong Id { get; set; }
    public DateTime StartedAt { get; set; }
    public string FileName { get; set; } = string.Empty;
    public string RunByUserId { get; set; } = string.Empty;
    public int TotalRows { get; set; }
    public int UpdatedRows { get; set; }
    public int SkippedRows { get; set; }
    public string? ErrorDetails { get; set; }
}
