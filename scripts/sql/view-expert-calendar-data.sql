USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace this with the expert's registered sign-in email.
DECLARE @Email nvarchar(254) = N'expert@example.com';
DECLARE @ExpertId int;
SELECT @ExpertId = e.id FROM dbo.experts e JOIN dbo.users u ON u.id = e.user_id
WHERE u.email = @Email AND u.role = 'expert';

-- Weekday: 0 Sunday, 1 Monday, ... 6 Saturday. Times use Amman time.
SELECT id, expert_id, weekday, start_time, end_time, mode, space_id
FROM dbo.expert_availability WHERE expert_id = @ExpertId ORDER BY weekday, start_time;

-- Existing bookings are retained when the weekly schedule is edited or paused.
SELECT c.id, c.session_date, c.session_time, c.mode, c.topic, c.status,
       c.payment_status, u.name AS member_name, s.name AS workspace
FROM dbo.consultations c JOIN dbo.users u ON u.id = c.user_id
LEFT JOIN dbo.spaces s ON s.id = c.space_id
WHERE c.expert_id = @ExpertId ORDER BY c.session_date DESC, c.session_time;
