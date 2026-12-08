START TRANSACTION;
ALTER TABLE `lecturer_campaign_assignments` ADD `revision` int NOT NULL DEFAULT 0;

ALTER TABLE `lecturer_campaign_assignments` ADD `ActiveStudentId` varchar(255) AS (CASE WHEN `status` IN ('ASSIGNED', 'PENDING_EXCEPTION', 'APPROVED_EXCEPTION') THEN `student_user_id` ELSE NULL END) NULL;

CREATE TABLE `supervision_assignment_audits` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `AssignmentId` bigint unsigned NOT NULL,
    `ActorId` varchar(255) NOT NULL,
    `PreviousLecturerId` varchar(255) NULL,
    `LecturerId` varchar(255) NOT NULL,
    `Action` varchar(30) NOT NULL,
    `Reason` varchar(1000) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_supervision_assignment_audits_AspNetUsers_ActorId` FOREIGN KEY (`ActorId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_supervision_assignment_audits_lecturer_campaign_assignments_~` FOREIGN KEY (`AssignmentId`) REFERENCES `lecturer_campaign_assignments` (`id`) ON DELETE RESTRICT
);

CREATE TABLE `supervision_policies` (
    `CampaignId` bigint unsigned NOT NULL,
    `PreferTopicAuthor` tinyint(1) NOT NULL,
    `RequireSpecialtyMatch` tinyint(1) NOT NULL,
    `Revision` int NOT NULL,
    PRIMARY KEY (`CampaignId`),
    CONSTRAINT `FK_supervision_policies_campaigns_CampaignId` FOREIGN KEY (`CampaignId`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX `IX_lecturer_campaign_assignments_campaign_id_ActiveStudentId` ON `lecturer_campaign_assignments` (`campaign_id`, `ActiveStudentId`);

CREATE INDEX `IX_supervision_assignment_audits_ActorId` ON `supervision_assignment_audits` (`ActorId`);

CREATE INDEX `IX_supervision_assignment_audits_AssignmentId` ON `supervision_assignment_audits` (`AssignmentId`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261129090000_AddSupervisionPolicyAndSafeguards', '10.0.14');

DROP INDEX IX_topic_student_assignments_campaign_id_status ON topic_student_assignments;

ALTER TABLE `topic_student_assignments` ADD `adjusted_at` datetime(6) NULL;

ALTER TABLE `topic_student_assignments` ADD `adjusted_by` varchar(255) NULL;

ALTER TABLE `topic_student_assignments` ADD `adjustment_reason` varchar(1000) NULL;

ALTER TABLE `topic_student_assignments` ADD `group_id` bigint unsigned NULL;

ALTER TABLE `topic_student_assignments` ADD `is_locked` tinyint(1) NOT NULL DEFAULT FALSE;

CREATE TABLE `topic_assignment_groups` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `topic_id` bigint unsigned NOT NULL,
    `group_name` varchar(100) NOT NULL,
    `is_locked` tinyint(1) NOT NULL,
    `created_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_topic_assignment_groups_topics_topic_id` FOREIGN KEY (`topic_id`) REFERENCES `topics` (`id`) ON DELETE CASCADE
);

CREATE TABLE `topic_assignment_histories` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `assignment_id` bigint unsigned NULL,
    `topic_id` bigint unsigned NOT NULL,
    `student_user_id` varchar(255) NOT NULL,
    `group_id` bigint unsigned NULL,
    `action` varchar(50) NOT NULL,
    `reason` varchar(1000) NULL,
    `changed_by` varchar(255) NOT NULL,
    `changed_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`)
);

CREATE INDEX `IX_topic_student_assignments_campaign_id` ON `topic_student_assignments` (`campaign_id`);

CREATE INDEX `IX_topic_student_assignments_group_id` ON `topic_student_assignments` (`group_id`);

CREATE INDEX `IX_topic_assignment_groups_topic_id` ON `topic_assignment_groups` (`topic_id`);

ALTER TABLE `topic_student_assignments` ADD CONSTRAINT `FK_topic_student_assignments_topic_assignment_groups_group_id` FOREIGN KEY (`group_id`) REFERENCES `topic_assignment_groups` (`id`) ON DELETE SET NULL;

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130023302_AddDoanhNghiepIdToAspNetUsers', '10.0.14');

CREATE TABLE `tai_lieu_thuc_tap` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `sinh_vien_id` varchar(255) NOT NULL,
    `loai_tai_lieu` int NOT NULL,
    `trang_thai` int NOT NULL,
    `ten_file_goc` varchar(255) NOT NULL,
    `duong_dan_luu` varchar(500) NOT NULL,
    `ngay_tai` datetime(6) NOT NULL,
    `nguoi_duyet_id` varchar(255) NULL,
    `ngay_duyet` datetime(6) NULL,
    `ghi_chu` longtext NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_tai_lieu_thuc_tap_AspNetUsers_nguoi_duyet_id` FOREIGN KEY (`nguoi_duyet_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_tai_lieu_thuc_tap_AspNetUsers_sinh_vien_id` FOREIGN KEY (`sinh_vien_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT
);

CREATE INDEX `IX_tai_lieu_thuc_tap_nguoi_duyet_id` ON `tai_lieu_thuc_tap` (`nguoi_duyet_id`);

CREATE INDEX `IX_tai_lieu_thuc_tap_sinh_vien_id` ON `tai_lieu_thuc_tap` (`sinh_vien_id`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130034405_Issue36TaiLieuThucTap', '10.0.14');

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261130040723_AddTopicApprovalStatus', '10.0.14');

COMMIT;

