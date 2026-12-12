-- ======================================================================
-- CNPM - SPRINT 3: UPDATE TIEN DO / BAO CAO / DUYET BAO CAO
-- Migration 004: Milestones, Tasks, Status History, Reports, Attachments, Reviews, Progress View
-- MySQL 8.0.16+; utf8mb4_unicode_ci; InnoDB.
-- Bao phu: US-07, US-08, US-09, US-14
-- ======================================================================

-- [A] Nhom cot moc (work_milestones).
CREATE TABLE IF NOT EXISTS `work_milestones` (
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

-- [B] US-07 - Nhiem vu va trang thai hien tai (work_tasks).
CREATE TABLE IF NOT EXISTS `work_tasks` (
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
    REFERENCES `work_milestones` (`assignment_id`, `id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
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
    FOREIGN KEY (`task_id`) REFERENCES `work_tasks` (`id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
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
    REFERENCES `work_milestones` (`assignment_id`, `id`) ON DELETE RESTRICT ON UPDATE RESTRICT,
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
LEFT JOIN `work_tasks` AS t ON t.`assignment_id` = a.`Id`
GROUP BY a.`Id`, a.`CampaignId`, a.`StudentProfileId`, a.`LecturerProfileId`;
