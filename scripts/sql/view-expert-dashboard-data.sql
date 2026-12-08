-- Run in SSMS using the same SQL Server as the application.
USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace this with the email used to SIGN IN as an expert.
DECLARE @Email nvarchar(254) = N'expert@example.com';
DECLARE @ExpertId int;
DECLARE @UserId int;
SELECT @UserId = id FROM dbo.users WHERE email = @Email AND role = 'expert';
SELECT @ExpertId = id FROM dbo.experts WHERE user_id = @UserId;

SELECT id, name, email, role, status FROM dbo.users WHERE id = @UserId;
SELECT id, user_id, title, hourly_rate, status FROM dbo.experts WHERE id = @ExpertId;

-- Accept: requested -> approved + unpaid. Only payment confirms a session.
SELECT id, expert_id, user_id, session_date, session_time, mode, topic,
       status, payment_status, base_fee, expert_commission, approved_at, pay_by
FROM dbo.consultations WHERE expert_id = @ExpertId
ORDER BY session_date DESC, session_time DESC;

-- These payouts reserve/reduce available completed net earnings.
SELECT id, user_id, amount, status, requested_at
FROM dbo.payouts WHERE user_id = @UserId ORDER BY id DESC;

-- Only this expert's completed, paid sessions contribute to dashboard ratings.
SELECT r.id, r.consultation_id, r.rating, r.comment, r.created_at
FROM dbo.reviews r JOIN dbo.consultations c ON c.id = r.consultation_id
WHERE c.expert_id = @ExpertId AND c.status = 'completed' AND c.payment_status = 'paid'
ORDER BY r.created_at DESC;

-- Approval/decline notifications are stored for the requesting member.
SELECT n.id, n.consultation_id, n.type, n.title, n.created_at
FROM dbo.notifications n JOIN dbo.consultations c ON c.id = n.consultation_id
WHERE c.expert_id = @ExpertId ORDER BY n.id DESC;
