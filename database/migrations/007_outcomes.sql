-- Apply after 006. Existing reports retain their type and attachments.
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
