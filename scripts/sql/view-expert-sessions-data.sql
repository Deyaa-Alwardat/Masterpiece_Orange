USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace this with the expert's registered sign-in email.
DECLARE @Email nvarchar(254) = N'expert@example.com';
DECLARE @ExpertId int;
SELECT @ExpertId = e.id FROM dbo.experts e JOIN dbo.users u ON u.id = e.user_id
WHERE u.email = @Email AND u.role = 'expert';

SELECT c.id, u.name AS client_name, c.session_date, c.session_time, c.mode, c.topic,
       c.status, c.payment_status, c.payment_method, c.base_fee, c.expert_commission,
       c.total_fee, c.cancel_penalty, c.cancel_reason, c.approved_at, c.pay_by
FROM dbo.consultations c JOIN dbo.users u ON u.id = c.user_id
WHERE c.expert_id = @ExpertId ORDER BY c.session_date DESC, c.session_time;

-- Provider cancellation returns an eligible wallet payment to the member, once.
SELECT w.id, w.user_id, w.consultation_id, w.type, w.amount, w.created_at
FROM dbo.wallet_transactions w JOIN dbo.consultations c ON c.id = w.consultation_id
WHERE c.expert_id = @ExpertId ORDER BY w.id DESC;

SELECT n.id, n.user_id, n.consultation_id, n.type, n.title, n.created_at
FROM dbo.notifications n JOIN dbo.consultations c ON c.id = n.consultation_id
WHERE c.expert_id = @ExpertId ORDER BY n.id DESC;
