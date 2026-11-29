-- Read-only check before applying issue27_supervision.sql.
-- Resolve any returned duplicate rows through the approved administrative process first.
-- This script does not delete, merge or modify assignments.
SELECT campaign_id, student_user_id, COUNT(*) AS active_assignments
FROM lecturer_campaign_assignments
WHERE status IN ('ASSIGNED', 'PENDING_EXCEPTION', 'APPROVED_EXCEPTION')
GROUP BY campaign_id, student_user_id
HAVING COUNT(*) > 1;
