USE [NexusWorkspaceCodeFirstDb];
GO
-- Read-only verification. Choose the SAME SQL Server instance used by the app.
-- Replace with the email of the account whose status/reservations you are checking.
DECLARE @Email varchar(150) = 'YOUR_REGISTERED_EMAIL';
DECLARE @UserId int = (SELECT id FROM dbo.users WHERE email=@Email);
IF @UserId IS NULL THROW 50001, 'No account with this email exists in the selected database.', 1;
SELECT DB_NAME() AS database_name;

-- Change an account through Admin > Users & bookings, then rerun this SELECT.
-- Password hashes, security stamps, reset tokens and avatar bytes are deliberately excluded.
SELECT id,name,email,role,status,company_id,created_at FROM dbo.users WHERE id=@UserId;

-- Approve/decline/cancel/complete a reservation and compare status/payment fields.
SELECT id,user_id,company_id,space_id,booking_date,status,total_fee,payment_status,payment_method,cancel_penalty
FROM dbo.bookings WHERE user_id=@UserId ORDER BY id DESC;
SELECT id,user_id,company_id,expert_id,session_date,status,total_fee,payment_status,payment_method,cancel_penalty
FROM dbo.consultations WHERE user_id=@UserId ORDER BY id DESC;

-- A cancellation/no-show creates at most one refund; no real bank/card refund is performed.
SELECT TOP (30) id,booking_id,consultation_id,type,amount,method,created_at
FROM dbo.wallet_transactions WHERE user_id=@UserId ORDER BY id DESC;

-- Completion earns points once. Unique booking/session + reason indexes prevent duplicates.
SELECT TOP (30) id,booking_id,consultation_id,points,reason,created_at
FROM dbo.points_ledger WHERE user_id=@UserId ORDER BY id DESC;

-- Only the administration action summaries are returned here.
SELECT TOP (20) id,actor_id,action,detail,created_at FROM dbo.audit_log
WHERE action LIKE 'admin[_]management[_]%' ORDER BY id DESC;
