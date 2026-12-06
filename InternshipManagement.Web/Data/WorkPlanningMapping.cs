using InternshipManagement.Web.Models;
using Microsoft.EntityFrameworkCore;

namespace InternshipManagement.Web.Data;

public static class WorkPlanningMapping
{
    public static void ConfigureWorkPlanning(this ModelBuilder builder)
    {
        builder.Entity<WorkMilestone>(e =>
        {
            e.Property(m => m.Revision).IsConcurrencyToken();
            e.Property<DateTime?>("WeeklyStartsOn").HasColumnType("date").HasComputedColumnSql("CASE WHEN `IsWeeklyPlan` = 1 THEN `StartsOn` ELSE NULL END", stored: true);
            e.HasIndex("CampaignId", "StudentId", "WeeklyStartsOn").IsUnique();
            e.HasOne(m => m.Campaign).WithMany().HasForeignKey(m => m.CampaignId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(m => m.Student).WithMany().HasForeignKey(m => m.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.CreatedById).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(m => m.UpdatedById).OnDelete(DeleteBehavior.Restrict);
            e.ToTable(t => t.HasCheckConstraint("chk_work_milestone_dates", "`DueOn` >= `StartsOn`"));
        });
        builder.Entity<WorkTask>(e =>
        {
            e.Property(t => t.Revision).IsConcurrencyToken();
            e.HasOne(t => t.Milestone).WithMany(m => m.Tasks).HasForeignKey(t => t.MilestoneId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.CreatedById).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(t => t.UpdatedById).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(t => new { t.MilestoneId, t.Status, t.DueOn });
            e.ToTable(t =>
            {
                t.HasCheckConstraint("chk_work_task_dates", "`DueOn` >= `StartsOn`");
                t.HasCheckConstraint("chk_work_task_status", "`Status` IN ('TODO','IN_PROGRESS','PENDING_REVIEW','COMPLETED','CANCELLED')");
                t.HasCheckConstraint("chk_work_task_completed", "(`Status` = 'COMPLETED' AND `CompletedAt` IS NOT NULL) OR (`Status` <> 'COMPLETED' AND `CompletedAt` IS NULL)");
                t.HasCheckConstraint("chk_work_task_result", "CHAR_LENGTH(TRIM(`ExpectedResult`)) > 0");
            });
        });
        builder.Entity<WorkChangeAudit>(e =>
        {
            e.Property(a => a.BeforeJson).HasColumnType("longtext");
            e.Property(a => a.AfterJson).HasColumnType("longtext");
            e.HasIndex(a => new { a.EntityKind, a.EntityId, a.CreatedAt });
            e.HasOne<Campaign>().WithMany().HasForeignKey(a => a.CampaignId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.StudentId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<ApplicationUser>().WithMany().HasForeignKey(a => a.ActorId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}
