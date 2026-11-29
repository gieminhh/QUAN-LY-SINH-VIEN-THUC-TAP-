using InternshipManagement.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Data;

public static class SupervisionMapping
{
    public static void ConfigureSupervision(this ModelBuilder builder)
    {
        builder.Entity<SupervisionPolicy>(e =>
        {
            e.Property(p => p.Revision).IsConcurrencyToken();
            e.HasOne<Campaign>().WithMany().HasForeignKey(p => p.CampaignId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<SupervisionAssignmentAudit>(e =>
        {
            e.HasOne<LecturerCampaignAssignment>().WithMany().HasForeignKey(a => a.AssignmentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<LecturerCampaignAssignment>(e =>
        {
            e.Property(a => a.Revision).IsConcurrencyToken();
            e.Property<string>("ActiveStudentId").HasMaxLength(255).HasComputedColumnSql(
                "CASE WHEN `status` IN ('ASSIGNED', 'PENDING_EXCEPTION', 'APPROVED_EXCEPTION') THEN `student_user_id` ELSE NULL END", stored: true);
            e.HasIndex("CampaignId", "ActiveStudentId").IsUnique();
        });
    }
}
