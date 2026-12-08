USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace this with the expert's registered email. No password, phone or reset token is selected.
DECLARE @Email nvarchar(254) = N'expert@example.com';
DECLARE @ExpertId int;
SELECT @ExpertId = e.id FROM dbo.experts e JOIN dbo.users u ON u.id = e.user_id
WHERE u.email = @Email AND u.role = 'expert';
DECLARE @Cutoff datetime2 = DATEADD(hour, -1,
    CONVERT(datetime2, SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'Jordan Standard Time'));

-- The same eligibility checks used by the expert page and dashboard.
SELECT r.id, r.consultation_id, client.name AS client_name, r.rating, r.comment, r.tags, r.created_at
FROM dbo.reviews r
JOIN dbo.consultations c ON c.id = r.consultation_id
JOIN dbo.users client ON client.id = r.author_id
WHERE c.expert_id = @ExpertId AND r.booking_id IS NULL AND r.author_id = c.user_id
  AND c.status = 'completed' AND c.payment_status IN ('paid', 'refunded')
  AND (c.session_date < CONVERT(date, @Cutoff)
       OR c.session_date = CONVERT(date, @Cutoff) AND c.session_time <= CONVERT(time, @Cutoff))
ORDER BY r.created_at DESC, r.id DESC;
