-- Issue #37: run once on the deployment schema upgraded through AddTopicApprovalStatus.
-- Requires existing EF migration history. Adds only the three assignment-change tables.
-- Tested on disposable MySQL 8; never applied to the original CNPM database.

START TRANSACTION;
CREATE TABLE `assignment_change_requests` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `CampaignId` bigint unsigned NOT NULL,
    `StudentId` varchar(255) NOT NULL,
    `Kind` varchar(30) NOT NULL,
    `SourceId` bigint unsigned NOT NULL,
    `PreviousValueId` bigint unsigned NOT NULL,
    `TargetValueId` bigint unsigned NOT NULL,
    `TargetGroupId` bigint unsigned NULL,
    `PreviousLabel` varchar(250) NOT NULL,
    `TargetLabel` varchar(250) NOT NULL,
    `Reason` varchar(2000) NOT NULL,
    `BeforeSnapshot` longtext NOT NULL,
    `AfterSnapshot` longtext NULL,
    `Status` varchar(20) NOT NULL,
    `Revision` int NOT NULL,
    `SubmittedAt` datetime(6) NOT NULL,
    `ReviewedById` varchar(255) NULL,
    `ReviewComment` varchar(2000) NULL,
    `ReviewedAt` datetime(6) NULL,
    `EffectiveAt` datetime(6) NULL,
    `PendingStudentId` varchar(255) AS (CASE WHEN `Status` = 'PENDING' THEN `StudentId` ELSE NULL END) NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_assignment_change_requests_AspNetUsers_ReviewedById` FOREIGN KEY (`ReviewedById`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_assignment_change_requests_AspNetUsers_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_assignment_change_requests_campaigns_CampaignId` FOREIGN KEY (`CampaignId`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT
);

CREATE TABLE `assignment_change_documents` (
    `RequestId` bigint unsigned NOT NULL,
    `FileName` varchar(255) NOT NULL,
    `ContentType` varchar(120) NOT NULL,
    `Data` longblob NOT NULL,
    PRIMARY KEY (`RequestId`),
    CONSTRAINT `FK_assignment_change_documents_assignment_change_requests_Reque~` FOREIGN KEY (`RequestId`) REFERENCES `assignment_change_requests` (`Id`) ON DELETE RESTRICT
);

CREATE TABLE `assignment_change_events` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `RequestId` bigint unsigned NOT NULL,
    `Action` varchar(30) NOT NULL,
    `ActorId` varchar(255) NOT NULL,
    `ActorName` varchar(180) NOT NULL,
    `Comment` varchar(2000) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_assignment_change_events_AspNetUsers_ActorId` FOREIGN KEY (`ActorId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_assignment_change_events_assignment_change_requests_RequestId` FOREIGN KEY (`RequestId`) REFERENCES `assignment_change_requests` (`Id`) ON DELETE RESTRICT
);

CREATE INDEX `IX_assignment_change_events_ActorId` ON `assignment_change_events` (`ActorId`);

CREATE INDEX `IX_assignment_change_events_RequestId` ON `assignment_change_events` (`RequestId`);

CREATE UNIQUE INDEX `IX_assignment_change_requests_CampaignId_Kind_PendingStudentId` ON `assignment_change_requests` (`CampaignId`, `Kind`, `PendingStudentId`);

CREATE INDEX `IX_assignment_change_requests_CampaignId_Status` ON `assignment_change_requests` (`CampaignId`, `Status`);

CREATE INDEX `IX_assignment_change_requests_ReviewedById` ON `assignment_change_requests` (`ReviewedById`);

CREATE INDEX `IX_assignment_change_requests_StudentId_SubmittedAt` ON `assignment_change_requests` (`StudentId`, `SubmittedAt`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261203033917_AddAssignmentChangeRequests', '10.0.14');

COMMIT;
