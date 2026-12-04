using InternshipManagement.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Data;

public static class ReportSimilarityMapping
{
    public static void ConfigureReportSimilarity(this ModelBuilder builder)
    {
        builder.Entity<SimilarityReport>(e =>
        {
            e.Property(r => r.PermissionRevision).IsConcurrencyToken();
            e.HasIndex(r => new { r.OwnerId, r.CampaignId, r.Sha256 }).IsUnique();
            e.HasIndex(r => new { r.CampaignId, r.UploadedAt });
            e.HasOne(r => r.Campaign).WithMany().HasForeignKey(r => r.CampaignId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Owner).WithMany().HasForeignKey(r => r.OwnerId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SimilarityReportContent>(e =>
        {
            e.Property(r => r.Data).HasColumnType("longblob");
            e.HasOne(r => r.Report).WithOne(r => r.Content).HasForeignKey<SimilarityReportContent>(r => r.ReportId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SimilarityPermissionAudit>(e =>
        {
            e.HasOne(r => r.Report).WithMany(r => r.PermissionHistory).HasForeignKey(r => r.ReportId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(r => r.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReportSimilarityScan>(e =>
        {
            e.HasIndex(s => s.ReportId).IsUnique();
            e.Property(s => s.SimilarityPercent).HasPrecision(5, 2);
            e.Property(s => s.SourcesJson).HasColumnType("longtext");
            e.HasOne(s => s.Report).WithOne(r => r.Scan).HasForeignKey<ReportSimilarityScan>(s => s.ReportId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(s => s.RequestedById).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
