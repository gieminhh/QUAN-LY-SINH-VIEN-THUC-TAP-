-- Optional Copyleaks integration. Run after 005. Additive, repeatable migration.
CREATE TABLE IF NOT EXISTS plagiarism_scans (
  id varchar(32) COLLATE utf8mb4_unicode_ci NOT NULL,
  attachment_id bigint unsigned NOT NULL,
  requested_by_user_id varchar(255) COLLATE utf8mb4_unicode_ci NOT NULL,
  status varchar(20) COLLATE utf8mb4_unicode_ci NOT NULL DEFAULT 'SUBMITTING',
  is_sandbox tinyint(1) NOT NULL,
  similarity_percent decimal(5,2) NULL,
  sources_json longtext COLLATE utf8mb4_unicode_ci NOT NULL,
  error_message varchar(500) COLLATE utf8mb4_unicode_ci NULL,
  created_at datetime(6) NOT NULL,
  updated_at datetime(6) NOT NULL,
  PRIMARY KEY(id),
  UNIQUE KEY uq_plagiarism_attachment(attachment_id),
  CONSTRAINT fk_plagiarism_attachment FOREIGN KEY(attachment_id) REFERENCES report_attachments(id),
  CONSTRAINT fk_plagiarism_requester FOREIGN KEY(requested_by_user_id) REFERENCES AspNetUsers(Id),
  CONSTRAINT chk_plagiarism_score CHECK (similarity_percent IS NULL OR (similarity_percent >= 0 AND similarity_percent <= 100))
) ENGINE=InnoDB DEFAULT CHARSET=utf8mb4 COLLATE=utf8mb4_unicode_ci;
