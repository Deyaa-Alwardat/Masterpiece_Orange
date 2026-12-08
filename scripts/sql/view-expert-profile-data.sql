USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace this with the expert's registered sign-in email.
DECLARE @Email nvarchar(254) = N'expert@example.com';
DECLARE @UserId int;
DECLARE @ExpertId int;
SELECT @UserId = id FROM dbo.users WHERE email = @Email AND role = 'expert';
SELECT @ExpertId = id FROM dbo.experts WHERE user_id = @UserId;

-- Personal details. Never select password hashes or security stamps.
SELECT id, name, email, phone, city, bio, role, status,
       CASE WHEN avatar_image IS NULL THEN 0 ELSE 1 END AS has_photo
FROM dbo.users WHERE id = @UserId;

-- Public expert details. Ratings/approval are not editable by the expert.
SELECT id, user_id, title, bio, hourly_rate, status, rating_avg, sessions_count
FROM dbo.experts WHERE id = @ExpertId;

SELECT s.id, s.name FROM dbo.expert_skills es
JOIN dbo.skills s ON s.id = es.skill_id WHERE es.expert_id = @ExpertId ORDER BY s.name;

-- Session formats are derived from availability, not manufactured by the profile form.
SELECT id, weekday, start_time, end_time, mode, space_id
FROM dbo.expert_availability WHERE expert_id = @ExpertId ORDER BY weekday, start_time;

-- A rejected application is a review state; the expert row remains suspended
-- until an explicit resubmission changes it to pending, or an admin approves it.
SELECT id, kind, status, submitted_at, decided_at
FROM dbo.approval_requests WHERE expert_id = @ExpertId ORDER BY submitted_at DESC, id DESC;
