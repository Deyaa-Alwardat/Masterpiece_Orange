-- Select the same SQL Server instance used by the application.
USE [NexusWorkspaceCodeFirstDb];
GO
SELECT DB_NAME() AS current_database;
SELECT TOP (50) p.id,p.user_id,u.name,p.amount,p.status,p.requested_at,p.resolved_at
FROM dbo.payouts p JOIN dbo.users u ON u.id=p.user_id ORDER BY p.id DESC;
SELECT TOP (50) t.id,t.user_id,t.amount,t.reference,t.status,t.resolved_by,t.resolved_at
FROM dbo.wallet_top_ups t ORDER BY t.id DESC;
SELECT TOP (50) w.id,w.user_id,w.wallet_top_up_id,w.amount,w.type,w.created_at
FROM dbo.wallet_transactions w WHERE w.wallet_top_up_id IS NOT NULL ORDER BY w.id DESC;
SELECT TOP (50) a.id,a.invoice_id,a.amount,a.currency,a.status,a.external_payment_id,
 i.invoice_number,i.status AS invoice_status,i.paid_at
FROM dbo.payment_attempts a JOIN dbo.company_invoices i ON i.id=a.invoice_id
WHERE a.provider='bank_transfer' ORDER BY a.id DESC;
SELECT TOP (50) id,actor_id,action,detail,created_at FROM dbo.audit_log
WHERE action LIKE 'admin_finance_%' ORDER BY id DESC;
