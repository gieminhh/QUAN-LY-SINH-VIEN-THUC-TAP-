-- Run once on the deployment schema already upgraded through Issue36TaiLieuThucTap.
-- GPA values are optional; existing data remains unknown (NULL), never fabricated.
ALTER TABLE AspNetUsers ADD gpa4 decimal(3,2) NULL;
ALTER TABLE topics ADD recommended_gpa4 decimal(3,2) NULL;
INSERT INTO __EFMigrationsHistory (MigrationId, ProductVersion)
VALUES ('20261130090000_AddTopicFitGpa', '10.0.14');
