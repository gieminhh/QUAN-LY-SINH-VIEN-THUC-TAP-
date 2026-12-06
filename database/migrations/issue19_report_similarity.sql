-- Issue #19: run once after Issue37InternshipChangeRequests on the deployment schema.
-- Requires existing EF migration history. Adds only the four report-similarity tables.
-- Tested on disposable MySQL 8; not applied to the original CNPM database.

START TRANSACTION;
CREATE TABLE `similarity_reports` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `CampaignId` bigint unsigned NOT NULL,
    `OwnerId` varchar(255) NOT NULL,
    `Title` varchar(250) NOT NULL,
    `FileName` varchar(255) NOT NULL,
    `ContentType` varchar(150) NOT NULL,
    `Sha256` varchar(64) NOT NULL,
    `SizeBytes` bigint NOT NULL,
    `UploadedAt` datetime(6) NOT NULL,
    `AllowExternalScan` tinyint(1) NOT NULL,
    `PermissionRevision` int NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_similarity_reports_AspNetUsers_OwnerId` FOREIGN KEY (`OwnerId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_similarity_reports_campaigns_CampaignId` FOREIGN KEY (`CampaignId`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT
);

CREATE TABLE `report_similarity_scans` (
    `Id` varchar(32) NOT NULL,
    `ReportId` bigint unsigned NOT NULL,
    `RequestedById` varchar(255) NOT NULL,
    `OwnerPermissionRevision` int NOT NULL,
    `IsSandbox` tinyint(1) NOT NULL,
    `Status` varchar(20) NOT NULL,
    `SimilarityPercent` decimal(5,2) NULL,
    `SourcesJson` longtext NOT NULL,
    `ErrorMessage` varchar(500) NULL,
    `CreatedAt` datetime(6) NOT NULL,
    `UpdatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_report_similarity_scans_AspNetUsers_RequestedById` FOREIGN KEY (`RequestedById`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_report_similarity_scans_similarity_reports_ReportId` FOREIGN KEY (`ReportId`) REFERENCES `similarity_reports` (`Id`) ON DELETE RESTRICT
);

CREATE TABLE `similarity_permission_audits` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `ReportId` bigint unsigned NOT NULL,
    `ActorId` varchar(255) NOT NULL,
    `Allowed` tinyint(1) NOT NULL,
    `Revision` int NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_similarity_permission_audits_AspNetUsers_ActorId` FOREIGN KEY (`ActorId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_similarity_permission_audits_similarity_reports_ReportId` FOREIGN KEY (`ReportId`) REFERENCES `similarity_reports` (`Id`) ON DELETE RESTRICT
);

CREATE TABLE `similarity_report_contents` (
    `ReportId` bigint unsigned NOT NULL,
    `Data` longblob NOT NULL,
    PRIMARY KEY (`ReportId`),
    CONSTRAINT `FK_similarity_report_contents_similarity_reports_ReportId` FOREIGN KEY (`ReportId`) REFERENCES `similarity_reports` (`Id`) ON DELETE RESTRICT
);

CREATE UNIQUE INDEX `IX_report_similarity_scans_ReportId` ON `report_similarity_scans` (`ReportId`);

CREATE INDEX `IX_report_similarity_scans_RequestedById` ON `report_similarity_scans` (`RequestedById`);

CREATE INDEX `IX_similarity_permission_audits_ActorId` ON `similarity_permission_audits` (`ActorId`);

CREATE INDEX `IX_similarity_permission_audits_ReportId` ON `similarity_permission_audits` (`ReportId`);

CREATE INDEX `IX_similarity_reports_CampaignId_UploadedAt` ON `similarity_reports` (`CampaignId`, `UploadedAt`);

CREATE UNIQUE INDEX `IX_similarity_reports_OwnerId_CampaignId_Sha256` ON `similarity_reports` (`OwnerId`, `CampaignId`, `Sha256`);

INSERT INTO `__EFMigrationsHistory` (`MigrationId`, `ProductVersion`)
VALUES ('20261204023649_AddReportSimilarity', '10.0.14');

COMMIT;
