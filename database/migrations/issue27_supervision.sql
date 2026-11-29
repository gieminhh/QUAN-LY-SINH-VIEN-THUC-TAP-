-- Issue #27: run issue27_supervision_preflight.sql first; it must return zero duplicate rows.
-- Select the deployment schema already upgraded through main migration Issue32Applications. Requires EF migration history.
-- Run once. This file has not been applied to the original CNPM local database.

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

COMMIT;
