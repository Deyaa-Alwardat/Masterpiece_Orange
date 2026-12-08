USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace this with the expert's registered email.
DECLARE @Email nvarchar(254) = N'expert@example.com';
DECLARE @UserId int, @ExpertId int;
SELECT @UserId = u.id, @ExpertId = e.id FROM dbo.users u JOIN dbo.experts e ON e.user_id = u.id
WHERE u.email = @Email AND u.role = 'expert';

-- A repeated confirmation has the same client_request_id and produces one row.
SELECT id, user_id, amount, status, requested_at, resolved_at, client_request_id
FROM dbo.payouts WHERE user_id = @UserId ORDER BY id DESC;

-- Source financial records. The application also applies funded discounts,
-- retained cancellation ratios, completion times and already reserved payouts.
SELECT id, session_date, session_time, status, payment_status, base_fee,
       expert_commission, total_fee, cancel_penalty
FROM dbo.consultations WHERE expert_id = @ExpertId ORDER BY session_date DESC, id DESC;
