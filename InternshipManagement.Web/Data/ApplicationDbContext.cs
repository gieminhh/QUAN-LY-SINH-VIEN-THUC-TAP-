using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using InternshipManagement.Web.Models;

namespace InternshipManagement.Web.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser, IdentityRole, string>
{
    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options)
        : base(options)
    {
    }

    public DbSet<Faculty> Faculties => Set<Faculty>();
    public DbSet<Major> Majors => Set<Major>();
    public DbSet<AcademicYear> AcademicYears => Set<AcademicYear>();
    public DbSet<Term> Terms => Set<Term>();
    public DbSet<Campaign> Campaigns => Set<Campaign>();
    public DbSet<UserRoleScope> UserRoleScopes => Set<UserRoleScope>();
    public DbSet<LecturerTermQuota> LecturerTermQuotas => Set<LecturerTermQuota>();
    public DbSet<LecturerCampaignAssignment> LecturerCampaignAssignments => Set<LecturerCampaignAssignment>();
    public DbSet<Topic> Topics => Set<Topic>();
    public DbSet<TopicLecturer> TopicLecturers => Set<TopicLecturer>();
    public DbSet<TopicAttachment> TopicAttachments => Set<TopicAttachment>();
    public DbSet<TopicProposal> TopicProposals => Set<TopicProposal>();
    public DbSet<InternshipPlace> InternshipPlaces => Set<InternshipPlace>();
    public DbSet<InternshipRegistration> InternshipRegistrations => Set<InternshipRegistration>();
    public DbSet<InternshipRegistrationReview> InternshipRegistrationReviews => Set<InternshipRegistrationReview>();
    public DbSet<InternshipChangeRequest> InternshipChangeRequests => Set<InternshipChangeRequest>();
    public DbSet<InternshipPosition> InternshipPositions => Set<InternshipPosition>();
    public DbSet<DoanhNghiep> DoanhNghieps => Set<DoanhNghiep>();
    public DbSet<HoSoUngTuyen> HoSoUngTuyens => Set<HoSoUngTuyen>();
    public DbSet<TaiLieuThucTap> TaiLieuThucTaps => Set<TaiLieuThucTap>();
    public DbSet<SyncLog> SyncLogs => Set<SyncLog>();

    public DbSet<TopicStudentAssignment> TopicStudentAssignments => Set<TopicStudentAssignment>();
    public DbSet<TopicAssignmentHistory> TopicAssignmentHistories => Set<TopicAssignmentHistory>();
    public DbSet<TopicAssignmentGroup> TopicAssignmentGroups => Set<TopicAssignmentGroup>();
    public DbSet<StudentTopicPreference> StudentTopicPreferences => Set<StudentTopicPreference>();
    public DbSet<CampaignParticipant> CampaignParticipants => Set<CampaignParticipant>();
    public DbSet<CompanyMentor> CompanyMentors => Set<CompanyMentor>();
    public DbSet<ChangeRequest> ChangeRequests => Set<ChangeRequest>();
    public DbSet<InternshipMilestone> InternshipMilestones => Set<InternshipMilestone>();
    public DbSet<InternshipProgressReport> InternshipProgressReports => Set<InternshipProgressReport>();
    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);
        builder.ConfigureParticipation();
        builder.ConfigureMatchingPublication();
        builder.ConfigureSupervision();
        builder.ConfigureWorkPlanning();

        // Map ASP.NET Core Identity tables
        builder.Entity<ApplicationUser>(b =>
        {
            b.ToTable("AspNetUsers");
            b.Property(u => u.FullName).HasMaxLength(180).IsRequired();
            b.Property(u => u.IsActive).HasDefaultValue(true);
            b.Property(u => u.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP(6)");
            b.Property(u => u.ClassName).HasColumnName("class_name");
            b.Property(u => u.StudentCode).HasMaxLength(30);
            b.Property(u => u.Gpa).HasPrecision(4, 2);
            b.Property(u => u.GpaSource).HasMaxLength(50);
            b.HasIndex(u => u.StudentCode).IsUnique();
            b.Property(u => u.MajorId).HasColumnName("major_id");
            b.Property(u => u.Skills).HasColumnName("skills");
            b.Property(u => u.Interests).HasColumnName("interests");
            b.Property(u => u.Gpa4).HasColumnName("gpa4").HasPrecision(3, 2);
            b.Property(u => u.CvStoredFileName).HasColumnName("cv_stored_file_name");
            b.Property(u => u.LecturerSpecialty).HasColumnName("lecturer_specialty");
            b.HasOne(u => u.Major)
             .WithMany()
             .HasForeignKey(u => u.MajorId)
             .OnDelete(DeleteBehavior.SetNull);
            b.HasOne(u => u.DoanhNghiep)
             .WithMany()
             .HasForeignKey(u => u.DoanhNghiepId)
             .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<SyncLog>(b =>
        {
            b.ToTable("sync_logs");
            b.HasKey(x => x.Id);
            b.Property(x => x.FileName).HasMaxLength(255).IsRequired();
            b.Property(x => x.RunByUserId).HasMaxLength(255).IsRequired();
            b.Property(x => x.ErrorDetails).HasColumnType("longtext");
        });

        builder.Entity<IdentityRole>(b =>
        {
            b.ToTable("AspNetRoles");
        });

        builder.Entity<IdentityUserRole<string>>(b =>
        {
            b.ToTable("AspNetUserRoles");
        });

        builder.Entity<IdentityUserClaim<string>>(b =>
        {
            b.ToTable("AspNetUserClaims");
        });

        builder.Entity<IdentityRoleClaim<string>>(b =>
        {
            b.ToTable("AspNetRoleClaims");
        });

        builder.Entity<IdentityUserLogin<string>>(b =>
        {
            b.ToTable("AspNetUserLogins");
        });

        builder.Entity<IdentityUserToken<string>>(b =>
        {
            b.ToTable("AspNetUserTokens");
        });

        // Business Tables
        builder.Entity<Faculty>(b =>
        {
            b.ToTable("faculties");
            b.HasIndex(f => f.Code).IsUnique();
        });

        builder.Entity<Major>(b =>
        {
            b.ToTable("majors");
            b.HasIndex(m => m.Code).IsUnique();
            b.HasOne(m => m.Faculty)
             .WithMany(f => f.Majors)
             .HasForeignKey(m => m.FacultyId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<AcademicYear>(b =>
        {
            b.ToTable("academic_years");
            b.HasIndex(y => y.Code).IsUnique();
        });

        builder.Entity<Term>(b =>
        {
            b.ToTable("terms");
            b.HasIndex(t => new { t.AcademicYearId, t.TermNo }).IsUnique();
            b.HasOne(t => t.AcademicYear)
             .WithMany(y => y.Terms)
             .HasForeignKey(t => t.AcademicYearId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<Campaign>(b =>
        {
            b.ToTable("campaigns");
            b.Property(c => c.NoPreferencePolicy)
                .HasDefaultValue(NoPreferencePolicy.ManualByAdmin)
                .HasSentinel((NoPreferencePolicy)(-1));
            b.HasIndex(c => c.Code).IsUnique();
            b.HasOne(c => c.Term)
             .WithMany(t => t.Campaigns)
             .HasForeignKey(c => c.TermId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(c => c.Major)
             .WithMany(m => m.Campaigns)
             .HasForeignKey(c => c.MajorId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(c => c.CreatedByUser)
             .WithMany(u => u.CreatedCampaigns)
             .HasForeignKey(c => c.CreatedByUserId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<UserRoleScope>(b =>
        {
            b.ToTable("user_role_scopes");

            // Ignore generated/computed column ScopeTargetId from INSERT/UPDATE
            b.Property(e => e.ScopeTargetId)
             .ValueGeneratedOnAddOrUpdate();
            b.Property(e => e.ScopeTargetId)
             .Metadata.SetBeforeSaveBehavior(PropertySaveBehavior.Ignore);
            b.Property(e => e.ScopeTargetId)
             .Metadata.SetAfterSaveBehavior(PropertySaveBehavior.Ignore);

            b.HasOne(s => s.User)
             .WithMany(u => u.RoleScopes)
             .HasForeignKey(s => s.UserId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(s => s.Role)
             .WithMany()
             .HasForeignKey(s => s.RoleId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(s => s.Faculty)
             .WithMany(f => f.RoleScopes)
             .HasForeignKey(s => s.FacultyId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(s => s.Major)
             .WithMany(m => m.RoleScopes)
             .HasForeignKey(s => s.MajorId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(s => s.Campaign)
             .WithMany(c => c.RoleScopes)
             .HasForeignKey(s => s.CampaignId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(s => s.GrantedByUser)
             .WithMany(u => u.GrantedRoleScopes)
             .HasForeignKey(s => s.GrantedByUserId)
             .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<LecturerTermQuota>(b =>
        {
            b.ToTable("lecturer_term_quotas");

            b.HasIndex(q => new { q.TermId, q.LecturerUserId })
            .IsUnique();

            b.HasOne(q => q.Term)
            .WithMany(t => t.LecturerTermQuotas)
            .HasForeignKey(q => q.TermId)
            .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(q => q.Lecturer)
            .WithMany(u => u.LecturerTermQuotas)
            .HasForeignKey(q => q.LecturerUserId)
            .OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<LecturerCampaignAssignment>(b =>
        {
            b.ToTable("lecturer_campaign_assignments");
            b.HasIndex(a => new { a.CampaignId, a.StudentUserId, a.Status });
            b.HasIndex(a => new { a.CampaignId, a.LecturerUserId, a.Status });
            b.HasOne(a => a.Campaign)
             .WithMany()
             .HasForeignKey(a => a.CampaignId)
             .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(a => a.Lecturer)
             .WithMany()
             .HasForeignKey(a => a.LecturerUserId)
             .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(a => a.Student)
             .WithMany()
             .HasForeignKey(a => a.StudentUserId)
             .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(a => a.ReviewedByUser)
             .WithMany()
             .HasForeignKey(a => a.ReviewedByUserId)
             .OnDelete(DeleteBehavior.SetNull);
        });
        // Topic
        builder.Entity<Topic>(b =>
        {
            b.Property(t => t.RecommendedGpa4).HasPrecision(3, 2);
            b.ToTable("topics");
            b.Property(t => t.ApprovalStatus)
            .HasDefaultValue(TopicApprovalStatuses.Pending);

            b.HasIndex(t => new { t.CampaignId, t.Status });
            b.HasIndex(t => t.CreatedByUserId);
            b.HasIndex(t => t.SourceTopicId);

            b.HasOne(t => t.Campaign)
            .WithMany(c => c.Topics)
            .HasForeignKey(t => t.CampaignId)
            .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(t => t.CreatedByUser)
            .WithMany(u => u.CreatedTopics)
            .HasForeignKey(t => t.CreatedByUserId)
            .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(t => t.SourceTopic)
            .WithMany(t => t.DerivedTopics)
            .HasForeignKey(t => t.SourceTopicId)
            .OnDelete(DeleteBehavior.Restrict);
        });

        // Topic Lecturer
        builder.Entity<TopicLecturer>(b =>
        {
            b.ToTable("topic_lecturers");

            b.HasIndex(t => new { t.TopicId, t.LecturerUserId })
            .IsUnique();

            b.HasIndex(t => new { t.TopicId, t.IsPrimary });

            b.HasOne(t => t.Topic)
            .WithMany(t => t.Lecturers)
            .HasForeignKey(t => t.TopicId)
            .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(t => t.Lecturer)
            .WithMany(u => u.TopicLectures)
            .HasForeignKey(t => t.LecturerUserId)
            .OnDelete(DeleteBehavior.Restrict);
        });

        // Topic Attachment
        builder.Entity<TopicAttachment>(b =>
        {
            b.ToTable("topic_attachments");

            b.HasIndex(a => a.TopicId);

            b.HasOne(a => a.Topic)
            .WithMany(t => t.Attachments)
            .HasForeignKey(a => a.TopicId)
            .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(a => a.UploadedByUser)
            .WithMany(u => u.UploadedTopicAttachments)
            .HasForeignKey(a => a.UploadedByUserId)
            .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<TopicStudentAssignment>(e =>
        {
            e.Property(x => x.Status).HasDefaultValue(MatchStatus.Matched);
            e.HasIndex(x => new { x.TopicId, x.StudentUserId }).IsUnique();

            e.HasOne(x => x.Topic)
                .WithMany()
                .HasForeignKey(x => x.TopicId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.StudentUser)
                .WithMany()
                .HasForeignKey(x => x.StudentUserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Group)
                .WithMany()
                .HasForeignKey(x => x.GroupId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<TopicStudentAssignment>(e =>
        {
            e.HasIndex(x => new { x.TopicId, x.StudentUserId }).IsUnique();

            e.HasOne(x => x.Topic)
                .WithMany()
                .HasForeignKey(x => x.TopicId)
                .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(x => x.StudentUser)
                .WithMany()
                .HasForeignKey(x => x.StudentUserId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(x => x.Group)
                .WithMany()
                .HasForeignKey(x => x.GroupId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<TopicAssignmentGroup>(e =>
        {
            e.HasOne(x => x.Topic)
                .WithMany()
                .HasForeignKey(x => x.TopicId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<StudentTopicPreference>(e =>
        {
            e.ToTable("student_topic_preferences");
            e.HasIndex(x => new { x.StudentId, x.TopicId }).IsUnique();
            e.HasIndex(x => new { x.StudentId, x.Priority }).IsUnique();
            e.HasOne(x => x.Student).WithMany().HasForeignKey(x => x.StudentId).OnDelete(DeleteBehavior.Cascade);
            e.HasOne(x => x.Topic).WithMany().HasForeignKey(x => x.TopicId).OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<TopicProposal>(b =>
        {
            b.ToTable("topic_proposals");
            b.HasIndex(p => new { p.LecturerUserId, p.Status });
            b.HasIndex(p => new { p.StudentUserId, p.CreatedAt });
            b.HasIndex(p => new { p.CampaignId, p.Status });

            b.HasOne(p => p.Campaign)
             .WithMany()
             .HasForeignKey(p => p.CampaignId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(p => p.Student)
             .WithMany()
             .HasForeignKey(p => p.StudentUserId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(p => p.Lecturer)
             .WithMany()
             .HasForeignKey(p => p.LecturerUserId)
             .OnDelete(DeleteBehavior.Restrict);
        });
        builder.Entity<InternshipPlace>(b =>
        {
            b.ToTable("internship_places");
            b.HasIndex(p => p.Name);
            b.HasIndex(p => p.IsActive);

            b.HasOne(p => p.CreatedByUser)
             .WithMany()
             .HasForeignKey(p => p.CreatedByUserId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<InternshipRegistration>(b =>
        {
            b.ToTable("internship_registrations");
            b.Property(r => r.ApprovalStatus)
             .HasDefaultValue(InternshipRegistrationStatuses.Pending);

            b.HasIndex(r => new { r.CampaignId, r.StudentUserId });
            b.HasIndex(r => new { r.CampaignId, r.ApprovalStatus });
            b.HasIndex(r => r.InternshipPlaceId);

            b.HasOne(r => r.Campaign)
             .WithMany()
             .HasForeignKey(r => r.CampaignId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(r => r.StudentUser)
             .WithMany()
             .HasForeignKey(r => r.StudentUserId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(r => r.InternshipPlace)
             .WithMany(p => p.Registrations)
             .HasForeignKey(r => r.InternshipPlaceId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(r => r.ReviewedByUser)
             .WithMany()
             .HasForeignKey(r => r.ReviewedByUserId)
             .OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<InternshipRegistrationReview>(b =>
        {
            b.ToTable("internship_registration_reviews");
            b.HasIndex(rv => new { rv.RegistrationId, rv.CreatedAt });

            b.HasOne(rv => rv.Registration)
            .WithMany(r => r.Reviews)
            .HasForeignKey(rv => rv.RegistrationId)
            .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(rv => rv.ActorUser)
            .WithMany()
            .HasForeignKey(rv => rv.ActorUserId)
            .OnDelete(DeleteBehavior.Restrict);
        });

        builder.Entity<InternshipChangeRequest>(b =>
        {
            b.ToTable("internship_change_requests");
            b.HasIndex(r => new { r.CampaignId, r.Status });
            b.HasIndex(r => new { r.StudentUserId, r.CreatedAt });
            b.HasIndex(r => new { r.ChangeType, r.SourceId, r.Status });
            b.HasIndex(r => r.PendingSourceKey).IsUnique();

            b.HasOne(r => r.Campaign)
             .WithMany()
             .HasForeignKey(r => r.CampaignId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(r => r.StudentUser)
             .WithMany()
             .HasForeignKey(r => r.StudentUserId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(r => r.ReviewedByUser)
             .WithMany()
             .HasForeignKey(r => r.ReviewedByUserId)
             .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<DoanhNghiep>(b =>
        {
            b.HasIndex(d => d.MaSoThue).IsUnique();
        });
        builder.Entity<InternshipPosition>(b =>
        {
            b.ToTable("internship_positions");
            b.Property(p => p.ApprovalStatus)
             .HasDefaultValue(InternshipPositionApprovalStatuses.Pending);

            b.HasIndex(p => new { p.CampaignId, p.ApprovalStatus });
            b.HasIndex(p => p.InternshipPlaceId);

            b.HasOne(p => p.Campaign)
             .WithMany()
             .HasForeignKey(p => p.CampaignId)
             .OnDelete(DeleteBehavior.Cascade);

            b.HasOne(p => p.InternshipPlace)
             .WithMany()
             .HasForeignKey(p => p.InternshipPlaceId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(p => p.CreatedByUser)
             .WithMany()
             .HasForeignKey(p => p.CreatedByUserId)
             .OnDelete(DeleteBehavior.Restrict);

            b.HasOne(p => p.ReviewedByUser)
             .WithMany()
             .HasForeignKey(p => p.ReviewedByUserId)
             .OnDelete(DeleteBehavior.SetNull);
        });
        builder.Entity<HoSoUngTuyen>(b =>
        {
            b.HasIndex(h => new { h.ViTriThucTapId, h.SinhVienId }).IsUnique();
            b.HasOne(h => h.ViTriThucTap)
             .WithMany()
             .HasForeignKey(h => h.ViTriThucTapId)
             .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(h => h.SinhVien)
             .WithMany(u => u.HoSoUngTuyens)
             .HasForeignKey(h => h.SinhVienId)
             .OnDelete(DeleteBehavior.Restrict);
        });
builder.Entity<CompanyMentor>(entity =>
        {
            entity.HasOne(m => m.InternshipPlace)
                .WithMany()
                .HasForeignKey(m => m.InternshipPlaceId)
                .OnDelete(DeleteBehavior.Restrict);

            entity.HasOne(m => m.User)
                .WithMany()
                .HasForeignKey(m => m.UserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<InternshipRegistration>(entity =>
        {
            entity.HasOne(r => r.AdvisorUser)
                .WithMany()
                .HasForeignKey(r => r.AdvisorUserId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(r => r.CompanyMentor)
                .WithMany()
                .HasForeignKey(r => r.CompanyMentorId)
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(r => r.SupervisionAssignedByUser)
                .WithMany()
                .HasForeignKey(r => r.SupervisionAssignedByUserId)
                .OnDelete(DeleteBehavior.SetNull);
        });

        builder.Entity<TaiLieuThucTap>(b =>
        {
            b.ToTable("tai_lieu_thuc_tap");
            b.HasIndex(t => t.SinhVienId);
            b.HasOne(t => t.SinhVien)
             .WithMany()
             .HasForeignKey(t => t.SinhVienId)
             .OnDelete(DeleteBehavior.Restrict);
            b.HasOne(t => t.NguoiDuyet)
             .WithMany()
             .HasForeignKey(t => t.NguoiDuyetId)
             .OnDelete(DeleteBehavior.SetNull);
        });
    }
}
