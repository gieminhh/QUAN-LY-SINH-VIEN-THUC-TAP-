using InternshipManagement.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Data;

public static class AssignmentChangeMapping
{
    public static void ConfigureAssignmentChanges(this ModelBuilder builder)
    {
        builder.Entity<AssignmentChangeRequest>(e =>
        {
            e.Property(r => r.Revision).IsConcurrencyToken();
            e.Property(r => r.BeforeSnapshot).HasColumnType("longtext");
            e.Property(r => r.AfterSnapshot).HasColumnType("longtext");
            e.Property<string>("PendingStudentId").HasMaxLength(255).HasComputedColumnSql(
                "CASE WHEN `Status` = 'PENDING' THEN `StudentId` ELSE NULL END", stored: true);
            e.HasIndex("CampaignId", "Kind", "PendingStudentId").IsUnique();
            e.HasIndex(r => new { r.StudentId, r.SubmittedAt });
            e.HasIndex(r => new { r.CampaignId, r.Status });
            e.HasOne(r => r.Campaign).WithMany().HasForeignKey(r => r.CampaignId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Student).WithMany().HasForeignKey(r => r.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.ReviewedBy).WithMany().HasForeignKey(r => r.ReviewedById).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AssignmentChangeEvent>(e =>
        {
            e.HasOne(a => a.Request).WithMany(r => r.Events).HasForeignKey(a => a.RequestId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AssignmentChangeDocument>(e =>
        {
            e.Property(d => d.Data).HasColumnType("longblob");
            e.HasOne(d => d.Request).WithOne(r => r.Document).HasForeignKey<AssignmentChangeDocument>(d => d.RequestId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
