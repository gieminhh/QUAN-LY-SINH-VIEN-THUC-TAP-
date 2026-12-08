-- Issue #38: run once after Issue37InternshipChangeRequests on the deployment schema.
-- Requires existing EF migration history. Adds only work_milestones, work_tasks and work_change_audits.
-- Tested on disposable MySQL 8; not applied to the original CNPM database.

START TRANSACTION;
CREATE TABLE `work_change_audits` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `CampaignId` bigint unsigned NOT NULL,
    `StudentId` varchar(255) NOT NULL,
    `EntityKind` varchar(20) NOT NULL,
    `EntityId` bigint unsigned NOT NULL,
    `ActorId` varchar(255) NOT NULL,
    `ActorName` varchar(180) NOT NULL,
    `Summary` varchar(2000) NOT NULL,
    `Reason` varchar(1000) NOT NULL,
    `BeforeJson` longtext NULL,
    `AfterJson` longtext NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_work_change_audits_AspNetUsers_ActorId` FOREIGN KEY (`ActorId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_work_change_audits_AspNetUsers_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_work_change_audits_campaigns_CampaignId` FOREIGN KEY (`CampaignId`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT
);

CREATE TABLE `work_milestones` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `CampaignId` bigint unsigned NOT NULL,
    `StudentId` varchar(255) NOT NULL,
    `IsWeeklyPlan` tinyint(1) NOT NULL,
    `Title` varchar(250) NOT NULL,
    `Description` varchar(4000) NULL,
    `ExpectedResult` varchar(2000) NOT NULL,
    `StartsOn` date NOT NULL,
    `DueOn` date NOT NULL,
    `Revision` int NOT NULL,
    `CreatedById` varchar(255) NOT NULL,
    `UpdatedById` varchar(255) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    `WeeklyStartsOn` date AS (CASE WHEN `IsWeeklyPlan` = 1 THEN `StartsOn` ELSE NULL END) NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `chk_work_milestone_dates` CHECK (`DueOn` >= `StartsOn`),
    CONSTRAINT `FK_work_milestones_AspNetUsers_CreatedById` FOREIGN KEY (`CreatedById`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_work_milestones_AspNetUsers_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_work_milestones_AspNetUsers_UpdatedById` FOREIGN KEY (`UpdatedById`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_work_milestones_campaigns_CampaignId` FOREIGN KEY (`CampaignId`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT
);

CREATE TABLE `work_tasks` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `MilestoneId` bigint unsigned NOT NULL,
    `Title` varchar(250) NOT NULL,
    `Description` varchar(4000) NULL,
    `ExpectedResult` varchar(2000) NOT NULL,
    `StartsOn` date NOT NULL,
    `DueOn` date NOT NULL,
    `Status` varchar(30) NOT NULL,
    `CompletedAt` datetime(6) NULL,
    `Revision` int NOT NULL,
    `CreatedById` varchar(255) NOT NULL,
    `UpdatedById` varchar(255) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `chk_work_task_completed` CHECK ((`Status` = 'COMPLETED' AND `CompletedAt` IS NOT NULL) OR (`Status` <> 'COMPLETED' AND `CompletedAt` IS NULL)),
    CONSTRAINT `chk_work_task_dates` CHECK (`DueOn` >= `StartsOn`),
    CONSTRAINT `chk_work_task_result` CHECK (CHAR_LENGTH(TRIM(`ExpectedResult`)) > 0),
    CONSTRAINT `chk_work_task_status` CHECK (`Status` IN ('TODO','IN_PROGRESS','PENDING_REVIEW','COMPLETED','CANCELLED')),
    CONSTRAINT `FK_work_tasks_AspNetUsers_CreatedById` FOREIGN KEY (`CreatedById`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_work_tasks_AspNetUsers_UpdatedById` FOREIGN KEY (`UpdatedById`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_work_tasks_work_milestones_MilestoneId` FOREIGN KEY (`MilestoneId`) REFERENCES `work_milestones` (`Id`) ON DELETE RESTRICT
);

CREATE INDEX `IX_work_change_audits_ActorId` ON `work_change_audits` (`ActorId`);

CREATE INDEX `IX_work_change_audits_CampaignId` ON `work_change_audits` (`CampaignId`);

CREATE INDEX `IX_work_change_audits_EntityKind_EntityId_CreatedAt` ON `work_change_audits` (`EntityKind`, `EntityId`, `CreatedAt`);

CREATE INDEX `IX_work_change_audits_StudentId` ON `work_change_audits` (`StudentId`);

CREATE UNIQUE INDEX `IX_work_milestones_CampaignId_StudentId_WeeklyStartsOn` ON `work_milestones` (`CampaignId`, `StudentId`, `WeeklyStartsOn`);

CREATE INDEX `IX_work_milestones_CreatedById` ON `work_milestones` (`CreatedById`);

CREATE INDEX `IX_work_milestones_StudentId` ON `work_milestones` (`StudentId`);

CREATE INDEX `IX_work_milestones_UpdatedById` ON `work_milestones` (`UpdatedById`);

CREATE INDEX `IX_work_tasks_CreatedById` ON `work_tasks` (`CreatedById`);

CREATE INDEX `IX_work_tasks_MilestoneId_Status_DueOn` ON `work_tasks` (`MilestoneId`, `Status`, `DueOn`);

CREATE INDEX `IX_work_tasks_UpdatedById` ON `work_tasks` (`UpdatedById`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261205022328_AddWeeklyWorkPlanning', '10.0.14');

COMMIT;
