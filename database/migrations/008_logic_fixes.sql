-- Apply after 007. Idempotent: safe to run more than once.
-- 1) One rubric per campaign and audience. Unused duplicates are removed; a duplicate already used by an evaluation is kept and blocks the index.
DELETE r FROM prj_rubric r
JOIN prj_rubric keep ON keep.CampaignId=r.CampaignId AND keep.Audience=r.Audience AND keep.Id<r.Id
LEFT JOIN prj_evaluation e ON e.RubricId=r.Id
WHERE e.Id IS NULL;

SET @has := (SELECT COUNT(*) FROM information_schema.statistics WHERE table_schema=DATABASE() AND table_name='prj_rubric' AND index_name='UX_prj_rubric_campaign_audience');
SET @sql := IF(@has=0,'ALTER TABLE prj_rubric ADD UNIQUE INDEX UX_prj_rubric_campaign_audience (CampaignId,Audience)','SELECT 1');
PREPARE stmt FROM @sql; EXECUTE stmt; DEALLOCATE PREPARE stmt;

-- 2) Credit commits pushed before the GitHub account was linked.
UPDATE prj_pushcommit c JOIN prj_gitlink g ON g.Login=c.Login SET c.GithubId=g.GithubId WHERE c.GithubId IS NULL;
