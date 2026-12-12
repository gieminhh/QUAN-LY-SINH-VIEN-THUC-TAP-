-- Migration 009: tracking, assessment, plagiarism and notification module on the main schema.
-- Apply after the EF migrations of main. Idempotent. Requires MySQL 8.0.16+.
-- student_profiles, lecturer_profiles, companies, placement_mentors and student_assignments are read models
-- filled by DomainSync from AspNetUsers, internship_places, company_mentors, lecturer_campaign_assignments and
-- internship_registrations; they are never edited by hand.
SET NAMES utf8mb4;

CREATE TABLE IF NOT EXISTS `student_profiles` (

  `id` bigint unsigned NOT NULL AUTO_INCREMENT,

  `user_id` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,

  `student_code` varchar(40) COLLATE utf8mb4_unicode_ci NOT NULL,

  `major_id` bigint unsigned NOT NULL,


  `skills` text COLLATE utf8mb4_unicode_ci COMMENT 'MVP: mo ta van ban, co the chuan hoa Sprint sau',

  `interests` text COLLATE utf8mb4_unicode_ci COMMENT 'Linh vuc quan tam',

  `created_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),

  `updated_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6) ON UPDATE CURRENT_TIMESTAMP(6),

  PRIMARY KEY (`id`),

  UNIQUE KEY `uq_s2_student_profiles_user` (`user_id`),

  UNIQUE KEY `uq_s2_student_profiles_code` (`student_code`),

  KEY `ix_s2_student_profiles_major` (`major_id`),



  CONSTRAINT `fk_s2_student_profiles_major` FOREIGN KEY (`major_id`) REFERENCES `majors` (`id`) ON DELETE RESTRICT ON UPDATE RESTRICT,

  CONSTRAINT `fk_s2_student_profiles_user` FOREIGN KEY (`user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT

) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `lecturer_profiles` (

  `id` bigint unsigned NOT NULL AUTO_INCREMENT,

  `user_id` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,

  `lecturer_code` varchar(40) COLLATE utf8mb4_unicode_ci NOT NULL,

  `faculty_id` bigint unsigned NOT NULL,

  `department_name` varchar(180) COLLATE utf8mb4_unicode_ci DEFAULT NULL,

  `academic_degree` varchar(100) COLLATE utf8mb4_unicode_ci DEFAULT NULL COMMENT 'Hoc vi',

  `academic_title` varchar(100) COLLATE utf8mb4_unicode_ci DEFAULT NULL COMMENT 'Hoc ham',

  `expertise` text COLLATE utf8mb4_unicode_ci COMMENT 'Chuyen mon',

  `research_interests` text COLLATE utf8mb4_unicode_ci COMMENT 'Huong nghien cuu',

  `created_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),

  `updated_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6) ON UPDATE CURRENT_TIMESTAMP(6),

  PRIMARY KEY (`id`),

  UNIQUE KEY `uq_s2_lecturer_profiles_user` (`user_id`),

  UNIQUE KEY `uq_s2_lecturer_profiles_code` (`lecturer_code`),

  KEY `ix_s2_lecturer_profiles_faculty` (`faculty_id`),

  CONSTRAINT `fk_s2_lecturer_profiles_faculty` FOREIGN KEY (`faculty_id`) REFERENCES `faculties` (`id`) ON DELETE RESTRICT ON UPDATE RESTRICT,

  CONSTRAINT `fk_s2_lecturer_profiles_user` FOREIGN KEY (`user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT

) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `campaign_windows` (Id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY, CampaignId BIGINT UNSIGNED NOT NULL, Stage VARCHAR(30) NOT NULL, OpensAt DATETIME(6) NOT NULL, ClosesAt DATETIME(6) NOT NULL, UNIQUE KEY uq_window (CampaignId,Stage), FOREIGN KEY(CampaignId) REFERENCES campaigns(id), CHECK(ClosesAt>=OpensAt)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `campaign_exceptions` (Id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY, CampaignId BIGINT UNSIGNED NOT NULL, UserId VARCHAR(255) NOT NULL, Stage VARCHAR(30) NOT NULL, ExpiresAt DATETIME(6) NOT NULL, Reason VARCHAR(1000) NOT NULL, ApprovedBy VARCHAR(255) NOT NULL, FOREIGN KEY(CampaignId) REFERENCES campaigns(id), FOREIGN KEY(UserId) REFERENCES AspNetUsers(Id), FOREIGN KEY(ApprovedBy) REFERENCES AspNetUsers(Id)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `companies` (Id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY, OwnerUserId VARCHAR(255) NOT NULL, MajorId BIGINT UNSIGNED NOT NULL DEFAULT 0, Name VARCHAR(200) NOT NULL, RegistrationCode VARCHAR(60) NOT NULL UNIQUE, Email VARCHAR(256) NOT NULL, ContactName VARCHAR(180) NOT NULL, Address VARCHAR(255) NOT NULL, Status VARCHAR(20) NOT NULL, ReviewReason VARCHAR(1000) NULL, ReviewedBy VARCHAR(255) NULL, ReviewedAt DATETIME(6) NULL, FOREIGN KEY(OwnerUserId) REFERENCES AspNetUsers(Id), FOREIGN KEY(ReviewedBy) REFERENCES AspNetUsers(Id), CHECK(Status IN ('PENDING','APPROVED','REJECTED','SUSPENDED'))) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `placement_mentors` (Id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY, CompanyId BIGINT UNSIGNED NOT NULL, UserId VARCHAR(255) NOT NULL, Name VARCHAR(180) NOT NULL, UNIQUE KEY uq_mentor(CompanyId,UserId), FOREIGN KEY(CompanyId) REFERENCES companies(Id), FOREIGN KEY(UserId) REFERENCES AspNetUsers(Id)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS `student_assignments` (Id BIGINT UNSIGNED NOT NULL AUTO_INCREMENT PRIMARY KEY, CampaignId BIGINT UNSIGNED NOT NULL, StudentProfileId BIGINT UNSIGNED NOT NULL, LecturerProfileId BIGINT UNSIGNED NOT NULL, CompanyMentorId BIGINT UNSIGNED NULL, QuotaOverrideReason VARCHAR(1000) NULL, AssignedBy VARCHAR(255) NOT NULL, AssignedAt DATETIME(6) NOT NULL, UNIQUE KEY uq_assignment(CampaignId,StudentProfileId), FOREIGN KEY(CampaignId) REFERENCES campaigns(id), FOREIGN KEY(StudentProfileId) REFERENCES student_profiles(id), FOREIGN KEY(LecturerProfileId) REFERENCES lecturer_profiles(id), FOREIGN KEY(CompanyMentorId) REFERENCES placement_mentors(Id), FOREIGN KEY(AssignedBy) REFERENCES AspNetUsers(Id)) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ---- from 004_sprint3_milestones_tasks_reports.sql ----
-- ======================================================================
-- CNPM - SPRINT 3: UPDATE TIEN DO / BAO CAO / DUYET BAO CAO
-- Migration 004: Milestones, Tasks, Status History, Reports, Attachments, Reviews, Progress View
-- MySQL 8.0.16+; utf8mb4_unicode_ci; InnoDB.
-- Bao phu: US-07, US-08, US-09, US-14
-- ======================================================================

-- [A] Nhom cot moc (assignment_milestones).
CREATE TABLE IF NOT EXISTS `assignment_milestones` (
  `id` bigint unsigned NOT NULL AUTO_INCREMENT,
  `assignment_id` bigint unsigned NOT NULL,
  `title` varchar(250) COLLATE utf8mb4_unicode_ci NOT NULL,
  `description` text COLLATE utf8mb4_unicode_ci NULL,
  `starts_on` date NULL,
  `due_on` date NOT NULL,
  `created_by_user_id` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  `created_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  `updated_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6) ON UPDATE CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`id`),
  UNIQUE KEY `uq_s3_milestone_assignment_id` (`assignment_id`, `id`),
  KEY `ix_s3_milestone_due` (`assignment_id`, `due_on`),
  KEY `ix_s3_milestone_creator` (`created_by_user_id`),
  CONSTRAINT `fk_s3_milestone_assignment`
    FOREIGN KEY (`assignment_id`) REFERENCES `student_assignments` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `fk_s3_milestone_creator`
    FOREIGN KEY (`created_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `chk_s3_milestone_dates` CHECK (`starts_on` IS NULL OR `due_on` >= `starts_on`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- [B] US-07 - Nhiem vu va trang thai hien tai (assignment_tasks).
CREATE TABLE IF NOT EXISTS `assignment_tasks` (
  `id` bigint unsigned NOT NULL AUTO_INCREMENT,
  `assignment_id` bigint unsigned NOT NULL,
  `milestone_id` bigint unsigned NULL,
  `title` varchar(250) COLLATE utf8mb4_unicode_ci NOT NULL,
  `description` text COLLATE utf8mb4_unicode_ci NULL,
  `expected_result` text COLLATE utf8mb4_unicode_ci NULL,
  `due_at` datetime(6) NOT NULL,
  `status` enum('TODO','IN_PROGRESS','PENDING_REVIEW','COMPLETED') NOT NULL DEFAULT 'TODO',
  `completed_at` datetime(6) NULL,
  `created_by_user_id` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  `created_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  `updated_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6) ON UPDATE CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`id`),
  KEY `ix_s3_task_assignment_status` (`assignment_id`, `status`),
  KEY `ix_s3_task_due` (`assignment_id`, `due_at`),
  KEY `ix_s3_task_assignment_milestone` (`assignment_id`, `milestone_id`),
  KEY `ix_s3_task_creator` (`created_by_user_id`),
  CONSTRAINT `fk_s3_task_assignment`
    FOREIGN KEY (`assignment_id`) REFERENCES `student_assignments` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `fk_s3_task_milestone`
    FOREIGN KEY (`assignment_id`, `milestone_id`)
    REFERENCES `assignment_milestones` (`assignment_id`, `id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `fk_s3_task_creator`
    FOREIGN KEY (`created_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `chk_s3_task_completed`
    CHECK ((`status` = 'COMPLETED' AND `completed_at` IS NOT NULL)
        OR (`status` <> 'COMPLETED' AND `completed_at` IS NULL))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- [C] US-07 - Lich su doi trang thai (task_status_history).
CREATE TABLE IF NOT EXISTS `task_status_history` (
  `id` bigint unsigned NOT NULL AUTO_INCREMENT,
  `task_id` bigint unsigned NOT NULL,
  `from_status` enum('TODO','IN_PROGRESS','PENDING_REVIEW','COMPLETED') NULL,
  `to_status` enum('TODO','IN_PROGRESS','PENDING_REVIEW','COMPLETED') NOT NULL,
  `changed_by_user_id` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  `note` varchar(1000) COLLATE utf8mb4_unicode_ci NULL,
  `changed_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`id`),
  KEY `ix_s3_task_history_task_time` (`task_id`, `changed_at`),
  KEY `ix_s3_task_history_actor` (`changed_by_user_id`),
  CONSTRAINT `fk_s3_task_history_task`
    FOREIGN KEY (`task_id`) REFERENCES `assignment_tasks` (`id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `fk_s3_task_history_actor`
    FOREIGN KEY (`changed_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `chk_s3_task_history_change`
    CHECK (`from_status` IS NULL OR `from_status` <> `to_status`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- [D] US-08 - Bao cao tien do / nhat ky thuc tap (progress_reports).
CREATE TABLE IF NOT EXISTS `progress_reports` (
  `id` bigint unsigned NOT NULL AUTO_INCREMENT,
  `assignment_id` bigint unsigned NOT NULL,
  `milestone_id` bigint unsigned NULL,
  `report_type` enum('PROJECT_PROGRESS','INTERNSHIP_DIARY') NOT NULL,
  `title` varchar(250) COLLATE utf8mb4_unicode_ci NOT NULL,
  `period_start` date NOT NULL,
  `period_end` date NOT NULL,
  `work_done` text COLLATE utf8mb4_unicode_ci NOT NULL,
  `result_summary` text COLLATE utf8mb4_unicode_ci NULL,
  `difficulties` text COLLATE utf8mb4_unicode_ci NULL,
  `next_plan` text COLLATE utf8mb4_unicode_ci NULL,
  `status` enum('SUBMITTED','REVISION_REQUESTED','APPROVED') NOT NULL DEFAULT 'SUBMITTED',
  `submitted_by_user_id` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  `submitted_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  `updated_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6) ON UPDATE CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`id`),
  KEY `ix_s3_report_assignment_time` (`assignment_id`, `submitted_at`),
  KEY `ix_s3_report_assignment_status` (`assignment_id`, `status`),
  KEY `ix_s3_report_assignment_milestone` (`assignment_id`, `milestone_id`),
  KEY `ix_s3_report_student` (`submitted_by_user_id`),
  CONSTRAINT `fk_s3_report_assignment`
    FOREIGN KEY (`assignment_id`) REFERENCES `student_assignments` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `fk_s3_report_milestone`
    FOREIGN KEY (`assignment_id`, `milestone_id`)
    REFERENCES `assignment_milestones` (`assignment_id`, `id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `fk_s3_report_student`
    FOREIGN KEY (`submitted_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `chk_s3_report_period` CHECK (`period_end` >= `period_start`)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- [E] US-08 - File dinh kem bao cao (report_attachments).
CREATE TABLE IF NOT EXISTS `report_attachments` (
  `id` bigint unsigned NOT NULL AUTO_INCREMENT,
  `report_id` bigint unsigned NOT NULL,
  `original_file_name` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  `storage_key` varchar(500) COLLATE utf8mb4_unicode_ci NOT NULL,
  `content_type` enum('application/pdf','application/vnd.openxmlformats-officedocument.wordprocessingml.document') NOT NULL,
  `size_bytes` bigint unsigned NOT NULL,
  `uploaded_by_user_id` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  `uploaded_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`id`),
  KEY `ix_s3_report_attachment_report` (`report_id`),
  KEY `ix_s3_report_attachment_uploader` (`uploaded_by_user_id`),
  CONSTRAINT `fk_s3_report_attachment_report`
    FOREIGN KEY (`report_id`) REFERENCES `progress_reports` (`id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `fk_s3_report_attachment_uploader`
    FOREIGN KEY (`uploaded_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `chk_s3_report_file_size` CHECK (`size_bytes` > 0)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- [F] US-09 - Nhan xet va danh gia cua GV (report_reviews).
CREATE TABLE IF NOT EXISTS `report_reviews` (
  `id` bigint unsigned NOT NULL AUTO_INCREMENT,
  `report_id` bigint unsigned NOT NULL,
  `reviewer_user_id` varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  `action` enum('COMMENT','APPROVE','REQUEST_REVISION') NOT NULL,
  `comment_text` text COLLATE utf8mb4_unicode_ci NULL,
  `reviewed_at` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (`id`),
  KEY `ix_s3_review_report_time` (`report_id`, `reviewed_at`),
  KEY `ix_s3_review_reviewer` (`reviewer_user_id`),
  CONSTRAINT `fk_s3_review_report`
    FOREIGN KEY (`report_id`) REFERENCES `progress_reports` (`id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `fk_s3_review_reviewer`
    FOREIGN KEY (`reviewer_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
  CONSTRAINT `chk_s3_review_reason`
    CHECK (`action` <> 'REQUEST_REVISION' OR (LENGTH(TRIM(COALESCE(`comment_text`, ''))) > 0))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- [G] US-14 - View tinh ty le phan tram hoan thanh.
CREATE OR REPLACE SQL SECURITY INVOKER VIEW `v_s3_assignment_progress` AS
SELECT
  a.`Id` AS `assignment_id`,
  a.`CampaignId` AS `campaign_id`,
  a.`StudentProfileId` AS `student_profile_id`,
  a.`LecturerProfileId` AS `lecturer_profile_id`,
  COUNT(t.`id`) AS `total_tasks`,
  SUM(CASE WHEN t.`status` = 'COMPLETED' THEN 1 ELSE 0 END) AS `completed_tasks`,
  CASE
    WHEN COUNT(t.`id`) = 0 THEN CAST(0.00 AS DECIMAL(5,2))
    ELSE ROUND(100.00 * SUM(CASE WHEN t.`status` = 'COMPLETED' THEN 1 ELSE 0 END)
                            / COUNT(t.`id`), 2)
  END AS `progress_percent`
FROM `student_assignments` AS a
LEFT JOIN `assignment_tasks` AS t ON t.`assignment_id` = a.`Id`
GROUP BY a.`Id`, a.`CampaignId`, a.`StudentProfileId`, a.`LecturerProfileId`;

-- ---- from 005_sprint4_tracking.sql ----
-- Sprint 4: additive upgrade from migration 004. MySQL 8.0.16+.
-- Back up the database and App_Data first. Safe to run again; no old rows are deleted.
DELIMITER $$
DROP PROCEDURE IF EXISTS sp4_add_column$$
CREATE PROCEDURE sp4_add_column(IN tab VARCHAR(64), IN col VARCHAR(64), IN ddl TEXT)
BEGIN
  IF NOT EXISTS (SELECT 1 FROM information_schema.COLUMNS
                 WHERE TABLE_SCHEMA=DATABASE() AND TABLE_NAME=tab AND COLUMN_NAME=col) THEN
    SET @sp4_ddl = ddl;
    PREPARE stmt FROM @sp4_ddl;
    EXECUTE stmt;
    DEALLOCATE PREPARE stmt;
  END IF;
END$$
DELIMITER ;
CALL sp4_add_column('assignment_milestones','is_weekly_plan',
  'ALTER TABLE assignment_milestones ADD is_weekly_plan tinyint(1) NOT NULL DEFAULT 0');
CALL sp4_add_column('assignment_milestones','expected_result',
  'ALTER TABLE assignment_milestones ADD expected_result text NULL');
CALL sp4_add_column('progress_reports','mentor_status',
  'ALTER TABLE progress_reports ADD mentor_status varchar(30) NOT NULL DEFAULT ''PENDING''');
CALL sp4_add_column('report_reviews','reviewer_role',
  'ALTER TABLE report_reviews ADD reviewer_role varchar(20) NOT NULL DEFAULT ''LECTURER''');
DROP PROCEDURE sp4_add_column;

ALTER TABLE progress_reports MODIFY status
  enum('DRAFT','SUBMITTED','REVISION_REQUESTED','APPROVED') NOT NULL DEFAULT 'SUBMITTED';

CREATE TABLE IF NOT EXISTS guidance_meetings (
  id bigint unsigned NOT NULL AUTO_INCREMENT,
  assignment_id bigint unsigned NOT NULL,
  title varchar(250) COLLATE utf8mb4_unicode_ci NOT NULL,
  starts_at datetime(6) NOT NULL,
  ends_at datetime(6) NOT NULL,
  location varchar(500) COLLATE utf8mb4_unicode_ci NOT NULL,
  agenda text COLLATE utf8mb4_unicode_ci NOT NULL,
  outcome text COLLATE utf8mb4_unicode_ci NULL,
  next_actions text COLLATE utf8mb4_unicode_ci NULL,
  created_by_user_id varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  confirmed_by_user_id varchar(255) COLLATE utf8mb4_unicode_ci NULL,
  confirmed_at datetime(6) NULL,
  updated_at datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
  PRIMARY KEY (id),
  KEY ix_s4_meeting_assignment_time (assignment_id, starts_at),
  CONSTRAINT fk_s4_meeting_assignment FOREIGN KEY (assignment_id) REFERENCES student_assignments(Id),
  CONSTRAINT fk_s4_meeting_creator FOREIGN KEY (created_by_user_id) REFERENCES AspNetUsers(Id),
  CONSTRAINT fk_s4_meeting_confirmer FOREIGN KEY (confirmed_by_user_id) REFERENCES AspNetUsers(Id),
  CONSTRAINT chk_s4_meeting_time CHECK (ends_at > starts_at),
  CONSTRAINT chk_s4_meeting_confirmation CHECK
    ((confirmed_at IS NULL AND confirmed_by_user_id IS NULL) OR
     (confirmed_at IS NOT NULL AND confirmed_by_user_id IS NOT NULL))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ---- from 006_plagiarism_copyleaks.sql ----
-- Optional Copyleaks integration. Run after 005. Additive, repeatable migration.
CREATE TABLE IF NOT EXISTS plagiarism_scans (
  id varchar(32) COLLATE utf8mb4_unicode_ci NOT NULL,
  attachment_id bigint unsigned NOT NULL,
  requested_by_user_id varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  status varchar(20) COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT 'SUBMITTING',
  is_sandbox tinyint(1) NOT NULL,
  similarity_percent decimal(5,2) NULL,
  sources_json longtext COLLATE utf8mb4_unicode_ci NOT NULL,
  error_message varchar(500) COLLATE utf8mb4_unicode_ci NULL,
  created_at datetime(6) NOT NULL,
  updated_at datetime(6) NOT NULL,
  PRIMARY KEY(id),
  UNIQUE KEY uq_plagiarism_attachment(attachment_id),
  CONSTRAINT fk_plagiarism_attachment FOREIGN KEY(attachment_id) REFERENCES report_attachments(id),
  CONSTRAINT fk_plagiarism_requester FOREIGN KEY(requested_by_user_id) REFERENCES AspNetUsers(Id),
  CONSTRAINT chk_plagiarism_score CHECK (similarity_percent IS NULL OR (similarity_percent >= 0 AND similarity_percent <= 100))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ---- from 007_outcomes.sql ----
ALTER TABLE progress_reports MODIFY report_type ENUM('PROJECT_PROGRESS','INTERNSHIP_DIARY','FINAL','INTERNSHIP_PROGRESS') NOT NULL;

CREATE TABLE IF NOT EXISTS prj_rubric (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `CampaignId` BIGINT UNSIGNED NOT NULL,
    `Name` VARCHAR(255) NOT NULL,
    `Audience` VARCHAR(255) NOT NULL,
    `Criteria` LONGTEXT NOT NULL,
    UNIQUE(CampaignId,Audience,Name),
    FOREIGN KEY (CampaignId) REFERENCES campaigns(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_evaluation (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `AssignmentId` BIGINT UNSIGNED NOT NULL,
    `RubricId` BIGINT UNSIGNED NOT NULL,
    `Author` VARCHAR(255) NOT NULL,
    `Audience` VARCHAR(255) NOT NULL,
    `Marks` LONGTEXT NOT NULL,
    `Score` DECIMAL(6,3) NOT NULL,
    `Feedback` LONGTEXT NOT NULL,
    `UpdatedAt` DATETIME(6) NOT NULL,
    UNIQUE(AssignmentId,Audience),
    FOREIGN KEY (AssignmentId) REFERENCES student_assignments(id),
    FOREIGN KEY (RubricId) REFERENCES prj_rubric(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_grade (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `AssignmentId` BIGINT UNSIGNED NOT NULL,
    `LecturerWeight` INT NOT NULL,
    `Score` DECIMAL(6,3) NOT NULL,
    `Status` VARCHAR(255) NOT NULL,
    `Appeal` LONGTEXT NULL,
    `Resolution` LONGTEXT NULL,
    `UpdatedAt` DATETIME(6) NOT NULL,
    UNIQUE(AssignmentId),
    FOREIGN KEY (AssignmentId) REFERENCES student_assignments(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_placementreview (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `AssignmentId` BIGINT UNSIGNED NOT NULL,
    `CompanyId` BIGINT UNSIGNED NOT NULL,
    `Rating` INT NOT NULL,
    `Employment` VARCHAR(255) NOT NULL,
    `Comment` LONGTEXT NOT NULL,
    UNIQUE(AssignmentId),
    FOREIGN KEY (AssignmentId) REFERENCES student_assignments(id),
    FOREIGN KEY (CompanyId) REFERENCES companies(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_attendance (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `AssignmentId` BIGINT UNSIGNED NOT NULL,
    `Day` DATETIME(6) NOT NULL,
    `Present` BOOLEAN NOT NULL,
    `Note` LONGTEXT NOT NULL,
    UNIQUE(AssignmentId,Day),
    FOREIGN KEY (AssignmentId) REFERENCES student_assignments(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_placementchange (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `AssignmentId` BIGINT UNSIGNED NOT NULL,
    `Reason` LONGTEXT NOT NULL,
    `PreviousMentor` BIGINT UNSIGNED NULL,
    `NewMentor` BIGINT UNSIGNED NULL,
    `CreatedAt` DATETIME(6) NOT NULL,
    FOREIGN KEY (AssignmentId) REFERENCES student_assignments(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_defense (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `AssignmentId` BIGINT UNSIGNED NOT NULL,
    `Reviewer` BIGINT UNSIGNED NOT NULL,
    `Chair` BIGINT UNSIGNED NOT NULL,
    `Secretary` BIGINT UNSIGNED NOT NULL,
    `StartsAt` DATETIME(6) NOT NULL,
    `Room` VARCHAR(255) NOT NULL,
    `Minutes` LONGTEXT NULL,
    UNIQUE(AssignmentId), UNIQUE(StartsAt,Room),
    FOREIGN KEY (AssignmentId) REFERENCES student_assignments(id),
    FOREIGN KEY (Reviewer) REFERENCES lecturer_profiles(id),
    FOREIGN KEY (Chair) REFERENCES lecturer_profiles(id),
    FOREIGN KEY (Secretary) REFERENCES lecturer_profiles(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_discussion (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `ReportId` BIGINT UNSIGNED NOT NULL,
    `Version` BIGINT NOT NULL,
    `Author` VARCHAR(255) NOT NULL,
    `Message` LONGTEXT NOT NULL,
    `CreatedAt` DATETIME(6) NOT NULL,
    INDEX(ReportId,Version),
    FOREIGN KEY (ReportId) REFERENCES progress_reports(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_notice (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `Recipient` VARCHAR(255) NOT NULL,
    `Dedup` VARCHAR(255) NOT NULL,
    `Message` LONGTEXT NOT NULL,
    `CreatedAt` DATETIME(6) NOT NULL,
    `Seen` BOOLEAN NOT NULL,
    `SentAt` DATETIME(6) NULL,
    UNIQUE(Recipient,Dedup), INDEX(Recipient,CreatedAt)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_auditevent (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `Actor` VARCHAR(255) NOT NULL,
    `Entity` VARCHAR(255) NOT NULL,
    `RecordKey` VARCHAR(255) NOT NULL,
    `Action` VARCHAR(255) NOT NULL,
    `Fields` LONGTEXT NOT NULL,
    `CreatedAt` DATETIME(6) NOT NULL,
    INDEX(CreatedAt)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_matchingrun (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `CampaignId` BIGINT UNSIGNED NOT NULL,
    `Actor` VARCHAR(255) NOT NULL,
    `Algorithm` VARCHAR(255) NOT NULL,
    `Input` LONGTEXT NOT NULL,
    `Output` LONGTEXT NOT NULL,
    `CreatedAt` DATETIME(6) NOT NULL,
    `Published` BOOLEAN NOT NULL,
    INDEX(CampaignId),
    FOREIGN KEY (CampaignId) REFERENCES campaigns(id)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_gitlink (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `UserId` VARCHAR(255) NOT NULL,
    `GithubId` BIGINT NOT NULL,
    `Login` VARCHAR(255) NOT NULL,
    UNIQUE(UserId), UNIQUE(GithubId)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

CREATE TABLE IF NOT EXISTS prj_pushcommit (
    Id BIGINT UNSIGNED AUTO_INCREMENT PRIMARY KEY,
    `Repository` VARCHAR(255) NOT NULL,
    `Sha` VARCHAR(255) NOT NULL,
    `GithubId` BIGINT NULL,
    `Login` VARCHAR(255) NOT NULL,
    `Delivery` VARCHAR(255) NOT NULL,
    `PushedAt` DATETIME(6) NOT NULL,
    UNIQUE(Repository,Sha), INDEX(Delivery)
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;

-- ---- from 008_logic_fixes.sql ----
-- Apply after 007. Idempotent: safe to run more than once.
-- 1) One rubric per campaign and audience. Unused duplicates are removed; a duplicate already used by an evaluation is kept and blocks the index.
DELETE r FROM prj_rubric r
JOIN prj_rubric keep ON keep.CampaignId=r.CampaignId AND keep.Audience=r.Audience AND keep.Id<r.Id
LEFT JOIN prj_evaluation e ON e.RubricId=r.Id
WHERE e.Id IS NULL;

SET @has := (SELECT COUNT(*) FROM information_schema.statistics WHERE table_schema=DATABASE() AND table_name='prj_rubric' AND index_name='UX_prj_rubric_campaign_audience');
SET @sql := IF(@has=0,'ALTER TABLE prj_rubric ADD UNIQUE INDEX UX_prj_rubric_campaign_audience (CampaignId,Audience)','SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

-- 2) Credit commits pushed before the GitHub account was linked.
UPDATE prj_pushcommit c JOIN prj_gitlink g ON g.Login=c.Login SET c.GithubId=g.GithubId WHERE c.GithubId IS NULL;
