CREATE TABLE `academic_years` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `code` varchar(15) NOT NULL,
    `start_date` date NOT NULL,
    `end_date` date NOT NULL,
    PRIMARY KEY (`id`)
);


CREATE TABLE `AspNetRoles` (
    `Id` varchar(255) NOT NULL,
    `Name` varchar(256) NULL,
    `NormalizedName` varchar(256) NULL,
    `ConcurrencyStamp` longtext NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `DoanhNghieps` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `Ten` longtext NOT NULL,
    `MaSoThue` varchar(255) NOT NULL,
    `LinhVuc` longtext NULL,
    `DiaChi` longtext NULL,
    `NguoiLienHe` longtext NULL,
    `SoDienThoai` longtext NULL,
    `Email` longtext NULL,
    `TrangThai` int NOT NULL,
    `FileHopTac` longtext NULL,
    PRIMARY KEY (`Id`)
);


CREATE TABLE `faculties` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `code` varchar(30) NOT NULL,
    `name` varchar(200) NOT NULL,
    `is_active` tinyint(1) NOT NULL,
    PRIMARY KEY (`id`)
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


CREATE TABLE `terms` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `academic_year_id` bigint unsigned NOT NULL,
    `term_no` tinyint unsigned NOT NULL,
    `start_date` date NOT NULL,
    `end_date` date NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_terms_academic_years_academic_year_id` FOREIGN KEY (`academic_year_id`) REFERENCES `academic_years` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `AspNetRoleClaims` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `RoleId` varchar(255) NOT NULL,
    `ClaimType` longtext NULL,
    `ClaimValue` longtext NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_AspNetRoleClaims_AspNetRoles_RoleId` FOREIGN KEY (`RoleId`) REFERENCES `AspNetRoles` (`Id`) ON DELETE CASCADE
);


CREATE TABLE `majors` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `faculty_id` bigint unsigned NOT NULL,
    `code` varchar(30) NOT NULL,
    `name` varchar(200) NOT NULL,
    `is_active` tinyint(1) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_majors_faculties_faculty_id` FOREIGN KEY (`faculty_id`) REFERENCES `faculties` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `AspNetUsers` (
    `Id` varchar(255) NOT NULL,
    `FullName` varchar(180) NOT NULL,
    `IsActive` tinyint(1) NOT NULL DEFAULT TRUE,
    `CreatedAt` datetime(6) NOT NULL DEFAULT CURRENT_TIMESTAMP(6),
    `class_name` varchar(100) NULL,
    `major_id` bigint unsigned NULL,
    `DoanhNghiepId` bigint unsigned NULL,
    `skills` varchar(2000) NULL,
    `interests` varchar(2000) NULL,
    `cv_stored_file_name` varchar(255) NULL,
    `lecturer_specialty` varchar(1000) NULL,
    `UserName` varchar(256) NULL,
    `NormalizedUserName` varchar(256) NULL,
    `Email` varchar(256) NULL,
    `NormalizedEmail` varchar(256) NULL,
    `EmailConfirmed` tinyint(1) NOT NULL,
    `PasswordHash` longtext NULL,
    `SecurityStamp` longtext NULL,
    `ConcurrencyStamp` longtext NULL,
    `PhoneNumber` longtext NULL,
    `PhoneNumberConfirmed` tinyint(1) NOT NULL,
    `TwoFactorEnabled` tinyint(1) NOT NULL,
    `LockoutEnd` datetime NULL,
    `LockoutEnabled` tinyint(1) NOT NULL,
    `AccessFailedCount` int NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_AspNetUsers_DoanhNghieps_DoanhNghiepId` FOREIGN KEY (`DoanhNghiepId`) REFERENCES `DoanhNghieps` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_AspNetUsers_majors_major_id` FOREIGN KEY (`major_id`) REFERENCES `majors` (`id`) ON DELETE SET NULL
);


CREATE TABLE `AspNetUserClaims` (
    `Id` int NOT NULL AUTO_INCREMENT,
    `UserId` varchar(255) NOT NULL,
    `ClaimType` longtext NULL,
    `ClaimValue` longtext NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_AspNetUserClaims_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
);


CREATE TABLE `AspNetUserLogins` (
    `LoginProvider` varchar(255) NOT NULL,
    `ProviderKey` varchar(255) NOT NULL,
    `ProviderDisplayName` longtext NULL,
    `UserId` varchar(255) NOT NULL,
    PRIMARY KEY (`LoginProvider`, `ProviderKey`),
    CONSTRAINT `FK_AspNetUserLogins_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
);


CREATE TABLE `AspNetUserRoles` (
    `UserId` varchar(255) NOT NULL,
    `RoleId` varchar(255) NOT NULL,
    PRIMARY KEY (`UserId`, `RoleId`),
    CONSTRAINT `FK_AspNetUserRoles_AspNetRoles_RoleId` FOREIGN KEY (`RoleId`) REFERENCES `AspNetRoles` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_AspNetUserRoles_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
);


CREATE TABLE `AspNetUserTokens` (
    `UserId` varchar(255) NOT NULL,
    `LoginProvider` varchar(255) NOT NULL,
    `Name` varchar(255) NOT NULL,
    `Value` longtext NULL,
    PRIMARY KEY (`UserId`, `LoginProvider`, `Name`),
    CONSTRAINT `FK_AspNetUserTokens_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE
);


CREATE TABLE `campaigns` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `code` varchar(50) NOT NULL,
    `name` varchar(250) NOT NULL,
    `term_id` bigint unsigned NOT NULL,
    `major_id` bigint unsigned NOT NULL,
    `kind` longtext NOT NULL,
    `training_system` varchar(80) NOT NULL,
    `start_date` date NOT NULL,
    `end_date` date NOT NULL,
    `status` longtext NOT NULL,
    `no_preference_policy` int NOT NULL DEFAULT 1,
    `matching_order` int NOT NULL,
    `random_seed` int NULL,
    `created_by_user_id` varchar(255) NOT NULL,
    `created_at` datetime(6) NOT NULL,
    `updated_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_campaigns_AspNetUsers_created_by_user_id` FOREIGN KEY (`created_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_campaigns_majors_major_id` FOREIGN KEY (`major_id`) REFERENCES `majors` (`id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_campaigns_terms_term_id` FOREIGN KEY (`term_id`) REFERENCES `terms` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `internship_places` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `name` varchar(250) NOT NULL,
    `tax_code` varchar(50) NULL,
    `address` varchar(500) NULL,
    `website` varchar(250) NULL,
    `contact_person` varchar(180) NULL,
    `contact_phone` varchar(50) NULL,
    `contact_email` varchar(180) NULL,
    `default_position` varchar(200) NULL,
    `cooperation_status` varchar(40) NOT NULL,
    `cooperation_note` varchar(1000) NULL,
    `is_active` tinyint(1) NOT NULL,
    `created_by_user_id` varchar(255) NOT NULL,
    `created_at` datetime(6) NOT NULL,
    `updated_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_internship_places_AspNetUsers_created_by_user_id` FOREIGN KEY (`created_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT
);


CREATE TABLE `lecturer_term_quotas` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `term_id` bigint unsigned NOT NULL,
    `lecturer_user_id` varchar(255) NOT NULL,
    `capacity` int NOT NULL,
    `updated_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_lecturer_term_quotas_AspNetUsers_lecturer_user_id` FOREIGN KEY (`lecturer_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_lecturer_term_quotas_terms_term_id` FOREIGN KEY (`term_id`) REFERENCES `terms` (`id`) ON DELETE CASCADE
);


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


CREATE TABLE `campaign_participation_policies` (
    `CampaignId` bigint unsigned NOT NULL,
    `GroupsAllowed` tinyint(1) NOT NULL,
    `MaxGroupSize` int NOT NULL,
    `RegistrationOpensAt` datetime(6) NOT NULL,
    `RegistrationClosesAt` datetime(6) NOT NULL,
    `LecturerRankingEnabled` tinyint(1) NOT NULL,
    `RankingOpensAt` datetime(6) NOT NULL,
    `RankingClosesAt` datetime(6) NOT NULL,
    PRIMARY KEY (`CampaignId`),
    CONSTRAINT `chk_participation_group_size` CHECK (`MaxGroupSize` BETWEEN 2 AND 20),
    CONSTRAINT `FK_campaign_participation_policies_campaigns_CampaignId` FOREIGN KEY (`CampaignId`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `lecturer_campaign_assignments` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `campaign_id` bigint unsigned NOT NULL,
    `lecturer_user_id` varchar(255) NOT NULL,
    `student_user_id` varchar(255) NOT NULL,
    `status` varchar(30) NOT NULL,
    `exception_reason` varchar(1000) NULL,
    `reviewed_by_user_id` varchar(255) NULL,
    `reviewed_at` datetime(6) NULL,
    `created_at` datetime(6) NOT NULL,
    `revision` int NOT NULL,
    `ActiveStudentId` varchar(255) AS (CASE WHEN `status` IN ('ASSIGNED', 'PENDING_EXCEPTION', 'APPROVED_EXCEPTION') THEN `student_user_id` ELSE NULL END) NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_lecturer_campaign_assignments_AspNetUsers_lecturer_user_id` FOREIGN KEY (`lecturer_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_lecturer_campaign_assignments_AspNetUsers_reviewed_by_user_id` FOREIGN KEY (`reviewed_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_lecturer_campaign_assignments_AspNetUsers_student_user_id` FOREIGN KEY (`student_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_lecturer_campaign_assignments_campaigns_campaign_id` FOREIGN KEY (`campaign_id`) REFERENCES `campaigns` (`id`) ON DELETE CASCADE
);


CREATE TABLE `matching_rounds` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `CampaignId` bigint unsigned NOT NULL,
    `Number` int NOT NULL,
    `State` int NOT NULL,
    `OpenedAt` datetime(6) NOT NULL,
    `ClosesAt` datetime(6) NULL,
    `OpenedBy` varchar(255) NOT NULL,
    `PublishedAt` datetime(6) NULL,
    `PublishedBy` varchar(255) NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_matching_rounds_AspNetUsers_OpenedBy` FOREIGN KEY (`OpenedBy`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_matching_rounds_AspNetUsers_PublishedBy` FOREIGN KEY (`PublishedBy`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_matching_rounds_campaigns_CampaignId` FOREIGN KEY (`CampaignId`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `project_registration_groups` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `CampaignId` bigint unsigned NOT NULL,
    `LeaderId` varchar(255) NOT NULL,
    `Name` varchar(100) NOT NULL,
    `CreatedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `AK_project_registration_groups_CampaignId_Id` UNIQUE (`CampaignId`, `Id`),
    CONSTRAINT `FK_project_registration_groups_AspNetUsers_LeaderId` FOREIGN KEY (`LeaderId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_project_registration_groups_campaigns_CampaignId` FOREIGN KEY (`CampaignId`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `supervision_policies` (
    `CampaignId` bigint unsigned NOT NULL,
    `PreferTopicAuthor` tinyint(1) NOT NULL,
    `RequireSpecialtyMatch` tinyint(1) NOT NULL,
    `Revision` int NOT NULL,
    PRIMARY KEY (`CampaignId`),
    CONSTRAINT `FK_supervision_policies_campaigns_CampaignId` FOREIGN KEY (`CampaignId`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `topic_proposals` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `campaign_id` bigint unsigned NOT NULL,
    `student_user_id` varchar(255) NOT NULL,
    `lecturer_user_id` varchar(255) NOT NULL,
    `title` varchar(250) NOT NULL,
    `description` longtext NOT NULL,
    `objectives` longtext NULL,
    `student_note` longtext NULL,
    `status` varchar(30) NOT NULL,
    `review_feedback` longtext NULL,
    `reviewed_at` datetime(6) NULL,
    `created_at` datetime(6) NOT NULL,
    `updated_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_topic_proposals_AspNetUsers_lecturer_user_id` FOREIGN KEY (`lecturer_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_topic_proposals_AspNetUsers_student_user_id` FOREIGN KEY (`student_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_topic_proposals_campaigns_campaign_id` FOREIGN KEY (`campaign_id`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `topics` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `campaign_id` bigint unsigned NOT NULL,
    `title` varchar(250) NOT NULL,
    `description` longtext NOT NULL,
    `objectives` longtext NULL,
    `specialty` varchar(1000) NULL,
    `technologies` varchar(1000) NULL,
    `requirements` longtext NULL,
    `major_id` bigint unsigned NOT NULL,
    `topic_type` varchar(20) NOT NULL,
    `max_students` int NULL,
    `max_groups` int NULL,
    `status` varchar(30) NOT NULL,
    `approval_status` varchar(20) NOT NULL DEFAULT 'PENDING',
    `reviewed_by_user_id` varchar(255) NULL,
    `reviewed_at` datetime(6) NULL,
    `rejection_reason` longtext NULL,
    `created_by_user_id` varchar(255) NOT NULL,
    `source_topic_id` bigint unsigned NULL,
    `created_at` datetime(6) NOT NULL,
    `updated_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_topics_AspNetUsers_created_by_user_id` FOREIGN KEY (`created_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_topics_campaigns_campaign_id` FOREIGN KEY (`campaign_id`) REFERENCES `campaigns` (`id`) ON DELETE CASCADE,
    CONSTRAINT `FK_topics_majors_major_id` FOREIGN KEY (`major_id`) REFERENCES `majors` (`id`) ON DELETE CASCADE,
    CONSTRAINT `FK_topics_topics_source_topic_id` FOREIGN KEY (`source_topic_id`) REFERENCES `topics` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `user_role_scopes` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `UserId` varchar(255) NOT NULL,
    `RoleId` varchar(255) NOT NULL,
    `scope_type` longtext NOT NULL,
    `faculty_id` bigint unsigned NULL,
    `major_id` bigint unsigned NULL,
    `campaign_id` bigint unsigned NULL,
    `ScopeTargetId` bigint unsigned NULL,
    `granted_at` datetime(6) NOT NULL,
    `granted_by_user_id` varchar(255) NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_user_role_scopes_AspNetRoles_RoleId` FOREIGN KEY (`RoleId`) REFERENCES `AspNetRoles` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_user_role_scopes_AspNetUsers_UserId` FOREIGN KEY (`UserId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_user_role_scopes_AspNetUsers_granted_by_user_id` FOREIGN KEY (`granted_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_user_role_scopes_campaigns_campaign_id` FOREIGN KEY (`campaign_id`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_user_role_scopes_faculties_faculty_id` FOREIGN KEY (`faculty_id`) REFERENCES `faculties` (`id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_user_role_scopes_majors_major_id` FOREIGN KEY (`major_id`) REFERENCES `majors` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `internship_positions` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `campaign_id` bigint unsigned NOT NULL,
    `internship_place_id` bigint unsigned NOT NULL,
    `title` varchar(250) NOT NULL,
    `description` longtext NOT NULL,
    `requirements` longtext NULL,
    `benefits` longtext NULL,
    `skills` varchar(500) NULL,
    `slots` int NOT NULL,
    `deadline` datetime(6) NULL,
    `approval_status` varchar(30) NOT NULL DEFAULT 'PENDING',
    `review_note` varchar(1000) NULL,
    `reviewed_by_user_id` varchar(255) NULL,
    `reviewed_at` datetime(6) NULL,
    `is_open` tinyint(1) NOT NULL,
    `created_by_user_id` varchar(255) NOT NULL,
    `created_at` datetime(6) NOT NULL,
    `updated_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_internship_positions_AspNetUsers_created_by_user_id` FOREIGN KEY (`created_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_internship_positions_AspNetUsers_reviewed_by_user_id` FOREIGN KEY (`reviewed_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_internship_positions_campaigns_campaign_id` FOREIGN KEY (`campaign_id`) REFERENCES `campaigns` (`id`) ON DELETE CASCADE,
    CONSTRAINT `FK_internship_positions_internship_places_internship_place_id` FOREIGN KEY (`internship_place_id`) REFERENCES `internship_places` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `internship_registrations` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `campaign_id` bigint unsigned NOT NULL,
    `student_user_id` varchar(255) NOT NULL,
    `internship_place_id` bigint unsigned NOT NULL,
    `position_title` varchar(200) NULL,
    `start_date` date NULL,
    `end_date` date NULL,
    `note` longtext NULL,
    `original_file_name` varchar(255) NULL,
    `stored_file_name` varchar(255) NULL,
    `content_type` varchar(120) NULL,
    `file_size` bigint NULL,
    `approval_status` varchar(20) NOT NULL DEFAULT 'PENDING',
    `rejection_reason` longtext NULL,
    `reviewed_by_user_id` varchar(255) NULL,
    `reviewed_at` datetime(6) NULL,
    `submitted_at` datetime(6) NOT NULL,
    `created_at` datetime(6) NOT NULL,
    `updated_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_internship_registrations_AspNetUsers_reviewed_by_user_id` FOREIGN KEY (`reviewed_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE SET NULL,
    CONSTRAINT `FK_internship_registrations_AspNetUsers_student_user_id` FOREIGN KEY (`student_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_internship_registrations_campaigns_campaign_id` FOREIGN KEY (`campaign_id`) REFERENCES `campaigns` (`id`) ON DELETE CASCADE,
    CONSTRAINT `FK_internship_registrations_internship_places_internship_place_~` FOREIGN KEY (`internship_place_id`) REFERENCES `internship_places` (`id`) ON DELETE RESTRICT
);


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


CREATE TABLE `campaign_participants` (
    `CampaignId` bigint unsigned NOT NULL,
    `StudentId` varchar(255) NOT NULL,
    `GroupId` bigint unsigned NULL,
    `ConfirmedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`CampaignId`, `StudentId`),
    CONSTRAINT `FK_campaign_participants_AspNetUsers_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_campaign_participants_campaigns_CampaignId` FOREIGN KEY (`CampaignId`) REFERENCES `campaigns` (`id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_campaign_participants_project_registration_groups_CampaignId~` FOREIGN KEY (`CampaignId`, `GroupId`) REFERENCES `project_registration_groups` (`CampaignId`, `Id`) ON DELETE RESTRICT
);


CREATE TABLE `project_group_invitations` (
    `GroupId` bigint unsigned NOT NULL,
    `StudentId` varchar(255) NOT NULL,
    `Status` varchar(20) NOT NULL,
    `InvitedAt` datetime(6) NOT NULL,
    `RespondedAt` datetime(6) NULL,
    PRIMARY KEY (`GroupId`, `StudentId`),
    CONSTRAINT `FK_project_group_invitations_AspNetUsers_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_project_group_invitations_project_registration_groups_GroupId` FOREIGN KEY (`GroupId`) REFERENCES `project_registration_groups` (`Id`) ON DELETE CASCADE
);


CREATE TABLE `lecturer_priority_lists` (
    `TopicId` bigint unsigned NOT NULL,
    `LecturerId` varchar(255) NOT NULL,
    `Version` varchar(32) NOT NULL,
    `Reason` varchar(1000) NOT NULL,
    `SavedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`TopicId`, `LecturerId`),
    CONSTRAINT `FK_lecturer_priority_lists_AspNetUsers_LecturerId` FOREIGN KEY (`LecturerId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_lecturer_priority_lists_topics_TopicId` FOREIGN KEY (`TopicId`) REFERENCES `topics` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `matching_published_results` (
    `RoundId` bigint unsigned NOT NULL,
    `StudentId` varchar(255) NOT NULL,
    `TopicId` bigint unsigned NULL,
    `TopicTitle` varchar(250) NULL,
    `Status` int NOT NULL,
    `ConfirmedAt` datetime(6) NULL,
    PRIMARY KEY (`RoundId`, `StudentId`),
    CONSTRAINT `FK_matching_published_results_AspNetUsers_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_matching_published_results_matching_rounds_RoundId` FOREIGN KEY (`RoundId`) REFERENCES `matching_rounds` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_matching_published_results_topics_TopicId` FOREIGN KEY (`TopicId`) REFERENCES `topics` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `matching_round_preferences` (
    `RoundId` bigint unsigned NOT NULL,
    `StudentId` varchar(255) NOT NULL,
    `TopicId` bigint unsigned NOT NULL,
    `Priority` int NOT NULL,
    `SubmittedAt` datetime(6) NOT NULL,
    PRIMARY KEY (`RoundId`, `StudentId`, `TopicId`),
    CONSTRAINT `FK_matching_round_preferences_AspNetUsers_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_matching_round_preferences_matching_rounds_RoundId` FOREIGN KEY (`RoundId`) REFERENCES `matching_rounds` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_matching_round_preferences_topics_TopicId` FOREIGN KEY (`TopicId`) REFERENCES `topics` (`id`) ON DELETE RESTRICT
);


CREATE TABLE `student_topic_preferences` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `student_id` varchar(255) NOT NULL,
    `topic_id` bigint unsigned NOT NULL,
    `priority` int NOT NULL,
    `created_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_student_topic_preferences_AspNetUsers_student_id` FOREIGN KEY (`student_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE CASCADE,
    CONSTRAINT `FK_student_topic_preferences_topics_topic_id` FOREIGN KEY (`topic_id`) REFERENCES `topics` (`id`) ON DELETE CASCADE
);


CREATE TABLE `topic_assignment_groups` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `topic_id` bigint unsigned NOT NULL,
    `group_name` varchar(100) NOT NULL,
    `is_locked` tinyint(1) NOT NULL,
    `created_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_topic_assignment_groups_topics_topic_id` FOREIGN KEY (`topic_id`) REFERENCES `topics` (`id`) ON DELETE CASCADE
);


CREATE TABLE `topic_attachments` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `topic_id` bigint unsigned NOT NULL,
    `original_file_name` varchar(255) NOT NULL,
    `stored_file_name` varchar(255) NOT NULL,
    `content_type` varchar(100) NULL,
    `file_size` bigint NOT NULL,
    `uploaded_by_user_id` varchar(255) NOT NULL,
    `uploaded_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_topic_attachments_AspNetUsers_uploaded_by_user_id` FOREIGN KEY (`uploaded_by_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_topic_attachments_topics_topic_id` FOREIGN KEY (`topic_id`) REFERENCES `topics` (`id`) ON DELETE CASCADE
);


CREATE TABLE `topic_lecturers` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `topic_id` bigint unsigned NOT NULL,
    `lecturer_user_id` varchar(255) NOT NULL,
    `is_primary` tinyint(1) NOT NULL,
    `joined_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_topic_lecturers_AspNetUsers_lecturer_user_id` FOREIGN KEY (`lecturer_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_topic_lecturers_topics_topic_id` FOREIGN KEY (`topic_id`) REFERENCES `topics` (`id`) ON DELETE CASCADE
);


CREATE TABLE `ho_so_ung_tuyen` (
    `Id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `ViTriThucTapId` bigint unsigned NOT NULL,
    `SinhVienId` varchar(255) NOT NULL,
    `NgayNop` datetime(6) NOT NULL,
    `TrangThai` int NOT NULL,
    `GhiChuPhanHoi` longtext NULL,
    `FileCV` varchar(500) NULL,
    PRIMARY KEY (`Id`),
    CONSTRAINT `FK_ho_so_ung_tuyen_AspNetUsers_SinhVienId` FOREIGN KEY (`SinhVienId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_ho_so_ung_tuyen_internship_positions_ViTriThucTapId` FOREIGN KEY (`ViTriThucTapId`) REFERENCES `internship_positions` (`id`) ON DELETE CASCADE
);


CREATE TABLE `internship_registration_reviews` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `registration_id` bigint unsigned NOT NULL,
    `attempt_no` int NOT NULL,
    `action` varchar(30) NOT NULL,
    `comment` longtext NULL,
    `place_name_snapshot` varchar(250) NULL,
    `position_snapshot` varchar(200) NULL,
    `actor_user_id` varchar(255) NOT NULL,
    `created_at` datetime(6) NOT NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_internship_registration_reviews_AspNetUsers_actor_user_id` FOREIGN KEY (`actor_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_internship_registration_reviews_internship_registrations_reg~` FOREIGN KEY (`registration_id`) REFERENCES `internship_registrations` (`id`) ON DELETE CASCADE
);


CREATE TABLE `lecturer_student_priorities` (
    `TopicId` bigint unsigned NOT NULL,
    `LecturerId` varchar(255) NOT NULL,
    `StudentId` varchar(255) NOT NULL,
    `Rank` int NOT NULL,
    PRIMARY KEY (`TopicId`, `LecturerId`, `StudentId`),
    CONSTRAINT `chk_lecturer_priority_rank` CHECK (`Rank` > 0),
    CONSTRAINT `FK_lecturer_student_priorities_AspNetUsers_StudentId` FOREIGN KEY (`StudentId`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_lecturer_student_priorities_lecturer_priority_lists_TopicId_~` FOREIGN KEY (`TopicId`, `LecturerId`) REFERENCES `lecturer_priority_lists` (`TopicId`, `LecturerId`) ON DELETE CASCADE
);


CREATE TABLE `topic_student_assignments` (
    `id` bigint unsigned NOT NULL AUTO_INCREMENT,
    `topic_id` bigint unsigned NULL,
    `campaign_id` bigint unsigned NOT NULL,
    `student_user_id` varchar(255) NOT NULL,
    `group_id` bigint unsigned NULL,
    `status` int NOT NULL DEFAULT 0,
    `assigned_at` datetime(6) NOT NULL,
    `is_locked` tinyint(1) NOT NULL,
    `adjustment_reason` varchar(1000) NULL,
    `adjusted_by` varchar(255) NULL,
    `adjusted_at` datetime(6) NULL,
    PRIMARY KEY (`id`),
    CONSTRAINT `FK_topic_student_assignments_AspNetUsers_student_user_id` FOREIGN KEY (`student_user_id`) REFERENCES `AspNetUsers` (`Id`) ON DELETE RESTRICT,
    CONSTRAINT `FK_topic_student_assignments_campaigns_campaign_id` FOREIGN KEY (`campaign_id`) REFERENCES `campaigns` (`id`) ON DELETE CASCADE,
    CONSTRAINT `FK_topic_student_assignments_topic_assignment_groups_group_id` FOREIGN KEY (`group_id`) REFERENCES `topic_assignment_groups` (`id`) ON DELETE SET NULL,
    CONSTRAINT `FK_topic_student_assignments_topics_topic_id` FOREIGN KEY (`topic_id`) REFERENCES `topics` (`id`) ON DELETE CASCADE
);


CREATE UNIQUE INDEX `IX_academic_years_code` ON `academic_years` (`code`);


CREATE INDEX `IX_AspNetRoleClaims_RoleId` ON `AspNetRoleClaims` (`RoleId`);


CREATE UNIQUE INDEX `RoleNameIndex` ON `AspNetRoles` (`NormalizedName`);


CREATE INDEX `IX_AspNetUserClaims_UserId` ON `AspNetUserClaims` (`UserId`);


CREATE INDEX `IX_AspNetUserLogins_UserId` ON `AspNetUserLogins` (`UserId`);


CREATE INDEX `IX_AspNetUserRoles_RoleId` ON `AspNetUserRoles` (`RoleId`);


CREATE INDEX `EmailIndex` ON `AspNetUsers` (`NormalizedEmail`);


CREATE INDEX `IX_AspNetUsers_DoanhNghiepId` ON `AspNetUsers` (`DoanhNghiepId`);


CREATE INDEX `IX_AspNetUsers_major_id` ON `AspNetUsers` (`major_id`);


CREATE UNIQUE INDEX `UserNameIndex` ON `AspNetUsers` (`NormalizedUserName`);


CREATE INDEX `IX_campaign_participants_CampaignId_GroupId` ON `campaign_participants` (`CampaignId`, `GroupId`);


CREATE INDEX `IX_campaign_participants_StudentId` ON `campaign_participants` (`StudentId`);


CREATE UNIQUE INDEX `IX_campaigns_code` ON `campaigns` (`code`);


CREATE INDEX `IX_campaigns_created_by_user_id` ON `campaigns` (`created_by_user_id`);


CREATE INDEX `IX_campaigns_major_id` ON `campaigns` (`major_id`);


CREATE INDEX `IX_campaigns_term_id` ON `campaigns` (`term_id`);


CREATE UNIQUE INDEX `IX_DoanhNghieps_MaSoThue` ON `DoanhNghieps` (`MaSoThue`);


CREATE UNIQUE INDEX `IX_faculties_code` ON `faculties` (`code`);


CREATE INDEX `IX_ho_so_ung_tuyen_SinhVienId` ON `ho_so_ung_tuyen` (`SinhVienId`);


CREATE UNIQUE INDEX `IX_ho_so_ung_tuyen_ViTriThucTapId_SinhVienId` ON `ho_so_ung_tuyen` (`ViTriThucTapId`, `SinhVienId`);


CREATE INDEX `IX_internship_places_created_by_user_id` ON `internship_places` (`created_by_user_id`);


CREATE INDEX `IX_internship_places_is_active` ON `internship_places` (`is_active`);


CREATE INDEX `IX_internship_places_name` ON `internship_places` (`name`);


CREATE INDEX `IX_internship_positions_campaign_id_approval_status` ON `internship_positions` (`campaign_id`, `approval_status`);


CREATE INDEX `IX_internship_positions_created_by_user_id` ON `internship_positions` (`created_by_user_id`);


CREATE INDEX `IX_internship_positions_internship_place_id` ON `internship_positions` (`internship_place_id`);


CREATE INDEX `IX_internship_positions_reviewed_by_user_id` ON `internship_positions` (`reviewed_by_user_id`);


CREATE INDEX `IX_internship_registration_reviews_actor_user_id` ON `internship_registration_reviews` (`actor_user_id`);


CREATE INDEX `IX_internship_registration_reviews_registration_id_created_at` ON `internship_registration_reviews` (`registration_id`, `created_at`);


CREATE INDEX `IX_internship_registrations_campaign_id_approval_status` ON `internship_registrations` (`campaign_id`, `approval_status`);


CREATE INDEX `IX_internship_registrations_campaign_id_student_user_id` ON `internship_registrations` (`campaign_id`, `student_user_id`);


CREATE INDEX `IX_internship_registrations_internship_place_id` ON `internship_registrations` (`internship_place_id`);


CREATE INDEX `IX_internship_registrations_reviewed_by_user_id` ON `internship_registrations` (`reviewed_by_user_id`);


CREATE INDEX `IX_internship_registrations_student_user_id` ON `internship_registrations` (`student_user_id`);


CREATE UNIQUE INDEX `IX_lecturer_campaign_assignments_campaign_id_ActiveStudentId` ON `lecturer_campaign_assignments` (`campaign_id`, `ActiveStudentId`);


CREATE INDEX `IX_lecturer_campaign_assignments_campaign_id_lecturer_user_id_s~` ON `lecturer_campaign_assignments` (`campaign_id`, `lecturer_user_id`, `status`);


CREATE INDEX `IX_lecturer_campaign_assignments_campaign_id_student_user_id_st~` ON `lecturer_campaign_assignments` (`campaign_id`, `student_user_id`, `status`);


CREATE INDEX `IX_lecturer_campaign_assignments_lecturer_user_id` ON `lecturer_campaign_assignments` (`lecturer_user_id`);


CREATE INDEX `IX_lecturer_campaign_assignments_reviewed_by_user_id` ON `lecturer_campaign_assignments` (`reviewed_by_user_id`);


CREATE INDEX `IX_lecturer_campaign_assignments_student_user_id` ON `lecturer_campaign_assignments` (`student_user_id`);


CREATE INDEX `IX_lecturer_priority_lists_LecturerId` ON `lecturer_priority_lists` (`LecturerId`);


CREATE INDEX `IX_lecturer_student_priorities_StudentId` ON `lecturer_student_priorities` (`StudentId`);


CREATE UNIQUE INDEX `IX_lecturer_student_priorities_TopicId_LecturerId_Rank` ON `lecturer_student_priorities` (`TopicId`, `LecturerId`, `Rank`);


CREATE INDEX `IX_lecturer_term_quotas_lecturer_user_id` ON `lecturer_term_quotas` (`lecturer_user_id`);


CREATE UNIQUE INDEX `IX_lecturer_term_quotas_term_id_lecturer_user_id` ON `lecturer_term_quotas` (`term_id`, `lecturer_user_id`);


CREATE UNIQUE INDEX `IX_majors_code` ON `majors` (`code`);


CREATE INDEX `IX_majors_faculty_id` ON `majors` (`faculty_id`);


CREATE INDEX `IX_matching_published_results_StudentId` ON `matching_published_results` (`StudentId`);


CREATE INDEX `IX_matching_published_results_TopicId` ON `matching_published_results` (`TopicId`);


CREATE UNIQUE INDEX `IX_matching_round_preferences_RoundId_StudentId_Priority` ON `matching_round_preferences` (`RoundId`, `StudentId`, `Priority`);


CREATE INDEX `IX_matching_round_preferences_StudentId` ON `matching_round_preferences` (`StudentId`);


CREATE INDEX `IX_matching_round_preferences_TopicId` ON `matching_round_preferences` (`TopicId`);


CREATE UNIQUE INDEX `IX_matching_rounds_CampaignId_Number` ON `matching_rounds` (`CampaignId`, `Number`);


CREATE INDEX `IX_matching_rounds_OpenedBy` ON `matching_rounds` (`OpenedBy`);


CREATE INDEX `IX_matching_rounds_PublishedBy` ON `matching_rounds` (`PublishedBy`);


CREATE INDEX `IX_project_group_invitations_StudentId` ON `project_group_invitations` (`StudentId`);


CREATE INDEX `IX_project_registration_groups_LeaderId` ON `project_registration_groups` (`LeaderId`);


CREATE UNIQUE INDEX `IX_student_topic_preferences_student_id_priority` ON `student_topic_preferences` (`student_id`, `priority`);


CREATE UNIQUE INDEX `IX_student_topic_preferences_student_id_topic_id` ON `student_topic_preferences` (`student_id`, `topic_id`);


CREATE INDEX `IX_student_topic_preferences_topic_id` ON `student_topic_preferences` (`topic_id`);


CREATE INDEX `IX_supervision_assignment_audits_ActorId` ON `supervision_assignment_audits` (`ActorId`);


CREATE INDEX `IX_supervision_assignment_audits_AssignmentId` ON `supervision_assignment_audits` (`AssignmentId`);


CREATE INDEX `IX_tai_lieu_thuc_tap_nguoi_duyet_id` ON `tai_lieu_thuc_tap` (`nguoi_duyet_id`);


CREATE INDEX `IX_tai_lieu_thuc_tap_sinh_vien_id` ON `tai_lieu_thuc_tap` (`sinh_vien_id`);


CREATE UNIQUE INDEX `IX_terms_academic_year_id_term_no` ON `terms` (`academic_year_id`, `term_no`);


CREATE INDEX `IX_topic_assignment_groups_topic_id` ON `topic_assignment_groups` (`topic_id`);


CREATE INDEX `IX_topic_attachments_topic_id` ON `topic_attachments` (`topic_id`);


CREATE INDEX `IX_topic_attachments_uploaded_by_user_id` ON `topic_attachments` (`uploaded_by_user_id`);


CREATE INDEX `IX_topic_lecturers_lecturer_user_id` ON `topic_lecturers` (`lecturer_user_id`);


CREATE INDEX `IX_topic_lecturers_topic_id_is_primary` ON `topic_lecturers` (`topic_id`, `is_primary`);


CREATE UNIQUE INDEX `IX_topic_lecturers_topic_id_lecturer_user_id` ON `topic_lecturers` (`topic_id`, `lecturer_user_id`);


CREATE INDEX `IX_topic_proposals_campaign_id_status` ON `topic_proposals` (`campaign_id`, `status`);


CREATE INDEX `IX_topic_proposals_lecturer_user_id_status` ON `topic_proposals` (`lecturer_user_id`, `status`);


CREATE INDEX `IX_topic_proposals_student_user_id_created_at` ON `topic_proposals` (`student_user_id`, `created_at`);


CREATE INDEX `IX_topic_student_assignments_campaign_id` ON `topic_student_assignments` (`campaign_id`);


CREATE INDEX `IX_topic_student_assignments_group_id` ON `topic_student_assignments` (`group_id`);


CREATE INDEX `IX_topic_student_assignments_student_user_id` ON `topic_student_assignments` (`student_user_id`);


CREATE UNIQUE INDEX `IX_topic_student_assignments_topic_id_student_user_id` ON `topic_student_assignments` (`topic_id`, `student_user_id`);


CREATE INDEX `IX_topics_campaign_id_status` ON `topics` (`campaign_id`, `status`);


CREATE INDEX `IX_topics_created_by_user_id` ON `topics` (`created_by_user_id`);


CREATE INDEX `IX_topics_major_id` ON `topics` (`major_id`);


CREATE INDEX `IX_topics_source_topic_id` ON `topics` (`source_topic_id`);


CREATE INDEX `IX_user_role_scopes_campaign_id` ON `user_role_scopes` (`campaign_id`);


CREATE INDEX `IX_user_role_scopes_faculty_id` ON `user_role_scopes` (`faculty_id`);


CREATE INDEX `IX_user_role_scopes_granted_by_user_id` ON `user_role_scopes` (`granted_by_user_id`);


CREATE INDEX `IX_user_role_scopes_major_id` ON `user_role_scopes` (`major_id`);


CREATE INDEX `IX_user_role_scopes_RoleId` ON `user_role_scopes` (`RoleId`);


CREATE INDEX `IX_user_role_scopes_UserId` ON `user_role_scopes` (`UserId`);


