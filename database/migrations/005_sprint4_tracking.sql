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
CALL sp4_add_column('work_milestones','is_weekly_plan',
  'ALTER TABLE work_milestones ADD is_weekly_plan tinyint(1) NOT NULL DEFAULT 0');
CALL sp4_add_column('work_milestones','expected_result',
  'ALTER TABLE work_milestones ADD expected_result text NULL');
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
