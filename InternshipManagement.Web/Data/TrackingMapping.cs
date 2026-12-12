using Microsoft.EntityFrameworkCore;
using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.Data;

// Assignment tracking, assessment, plagiarism and notification module.
// StudentProfile, LecturerProfile, StudentAssignment, CompanyRegistration and PlacementMentor are
// read models projected from the authoritative tables by DomainSync (see Services/DomainSync.cs).
public partial class ApplicationDbContext
{
    public DbSet<Rubric> Rubrics => Set<Rubric>();
    public DbSet<Evaluation> Evaluations => Set<Evaluation>();
    public DbSet<Grade> Grades => Set<Grade>();
    public DbSet<PlacementReview> PlacementReviews => Set<PlacementReview>();
    public DbSet<Attendance> Attendance => Set<Attendance>();
    public DbSet<PlacementChange> PlacementChanges => Set<PlacementChange>();
    public DbSet<Defense> Defenses => Set<Defense>();
    public DbSet<Discussion> Discussions => Set<Discussion>();
    public DbSet<Notice> Notices => Set<Notice>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<MatchingRun> MatchingRuns => Set<MatchingRun>();
    public DbSet<GitLink> GitLinks => Set<GitLink>();
    public DbSet<PushCommit> PushCommits => Set<PushCommit>();

    public DbSet<StudentProfile> StudentProfiles => Set<StudentProfile>();
    public DbSet<LecturerProfile> LecturerProfiles => Set<LecturerProfile>();
    public DbSet<CampaignWindow> CampaignWindows => Set<CampaignWindow>();
    public DbSet<CampaignException> CampaignExceptions => Set<CampaignException>();
    public DbSet<CompanyRegistration> Companies => Set<CompanyRegistration>();
    public DbSet<PlacementMentor> PlacementMentors => Set<PlacementMentor>();
    public DbSet<StudentAssignment> StudentAssignments => Set<StudentAssignment>();

    public DbSet<AssignmentMilestone> AssignmentMilestones => Set<AssignmentMilestone>();
    public DbSet<AssignmentTask> AssignmentTasks => Set<AssignmentTask>();
    public DbSet<TaskStatusHistory> TaskStatusHistories => Set<TaskStatusHistory>();
    public DbSet<ProgressReport> ProgressReports => Set<ProgressReport>();
    public DbSet<ReportAttachment> ReportAttachments => Set<ReportAttachment>();
    public DbSet<ReportReview> ReportReviews => Set<ReportReview>();
    public DbSet<AssignmentProgressView> AssignmentProgressViews => Set<AssignmentProgressView>();
    public DbSet<GuidanceMeeting> GuidanceMeetings => Set<GuidanceMeeting>();
    public DbSet<PlagiarismScan> PlagiarismScans => Set<PlagiarismScan>();
}

public static class TrackingMapping
{
    public static void ConfigureTracking(this ModelBuilder builder)
    {
        builder.Entity<PlagiarismScan>(b =>
        {
            b.HasIndex(x => x.AttachmentId).IsUnique();
            b.Property(x => x.SimilarityPercent).HasPrecision(5, 2);
            b.HasOne(x => x.Attachment).WithMany().HasForeignKey(x => x.AttachmentId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<GuidanceMeeting>(b =>
        {
            b.Property(x => x.UpdatedAt).HasPrecision(6).IsConcurrencyToken();
            b.HasOne(x => x.Assignment).WithMany().HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<CampaignWindow>().HasIndex(x => new { x.CampaignId, x.Stage }).IsUnique();
        builder.Entity<CompanyRegistration>().HasIndex(x => x.RegistrationCode).IsUnique();
        builder.Entity<PlacementMentor>().HasIndex(x => new { x.CompanyId, x.UserId }).IsUnique();
        builder.Entity<StudentAssignment>().HasIndex(x => new { x.CampaignId, x.StudentProfileId }).IsUnique();

        builder.Entity<StudentProfile>(b =>
        {
            b.ToTable("student_profiles");
            b.HasIndex(p => p.UserId).IsUnique();
            b.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(p => p.Major).WithMany().HasForeignKey(p => p.MajorId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<LecturerProfile>(b =>
        {
            b.ToTable("lecturer_profiles");
            b.HasIndex(p => p.UserId).IsUnique();
            b.HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(p => p.Faculty).WithMany().HasForeignKey(p => p.FacultyId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<StudentAssignment>(b =>
        {
            b.ToTable("student_assignments");
            b.HasOne(a => a.Campaign).WithMany().HasForeignKey(a => a.CampaignId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(a => a.StudentProfile).WithMany().HasForeignKey(a => a.StudentProfileId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(a => a.LecturerProfile).WithMany().HasForeignKey(a => a.LecturerProfileId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(a => a.PlacementMentor).WithMany().HasForeignKey(a => a.CompanyMentorId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(a => a.AssignedByUser).WithMany().HasForeignKey(a => a.AssignedBy).OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AssignmentMilestone>(b =>
        {
            b.ToTable("assignment_milestones");
            b.Property(m => m.UpdatedAt).HasPrecision(6).IsConcurrencyToken();
            b.HasKey(m => m.Id);
            b.HasIndex(m => new { m.AssignmentId, m.Id }).IsUnique();
            b.HasOne(m => m.Assignment).WithMany(a => a.Milestones).HasForeignKey(m => m.AssignmentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(m => m.CreatedByUser).WithMany().HasForeignKey(m => m.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AssignmentTask>(b =>
        {
            b.ToTable("assignment_tasks");
            b.HasKey(t => t.Id);
            b.Property(t => t.UpdatedAt).HasPrecision(6).IsConcurrencyToken();
            b.HasOne(t => t.Assignment).WithMany(a => a.Tasks).HasForeignKey(t => t.AssignmentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(t => t.Milestone).WithMany(m => m.Tasks)
             .HasForeignKey(t => new { t.AssignmentId, t.MilestoneId })
             .HasPrincipalKey(m => new { m.AssignmentId, m.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(t => t.CreatedByUser).WithMany().HasForeignKey(t => t.CreatedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<TaskStatusHistory>(b =>
        {
            b.ToTable("task_status_history");
            b.HasKey(h => h.Id);
            b.HasOne(h => h.Task).WithMany(t => t.StatusHistories).HasForeignKey(h => h.TaskId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(h => h.ChangedByUser).WithMany().HasForeignKey(h => h.ChangedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ProgressReport>(b =>
        {
            b.ToTable("progress_reports");
            b.HasKey(r => r.Id);
            b.Property(r => r.UpdatedAt).HasPrecision(6).IsConcurrencyToken();
            b.HasOne(r => r.Assignment).WithMany(a => a.ProgressReports).HasForeignKey(r => r.AssignmentId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(r => r.Milestone).WithMany(m => m.Reports)
             .HasForeignKey(r => new { r.AssignmentId, r.MilestoneId })
             .HasPrincipalKey(m => new { m.AssignmentId, m.Id }).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(r => r.SubmittedByUser).WithMany().HasForeignKey(r => r.SubmittedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReportAttachment>(b =>
        {
            b.ToTable("report_attachments");
            b.HasKey(a => a.Id);
            b.HasOne(a => a.Report).WithMany(r => r.Attachments).HasForeignKey(a => a.ReportId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(a => a.UploadedByUser).WithMany().HasForeignKey(a => a.UploadedByUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<ReportReview>(b =>
        {
            b.ToTable("report_reviews");
            b.HasKey(r => r.Id);
            b.HasOne(r => r.Report).WithMany(p => p.Reviews).HasForeignKey(r => r.ReportId).OnDelete(DeleteBehavior.Restrict);
            b.HasOne(r => r.ReviewerUser).WithMany().HasForeignKey(r => r.ReviewerUserId).OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<AssignmentProgressView>(b =>
        {
            b.HasNoKey();
            b.ToView("v_s3_assignment_progress");
        });
    }
}
