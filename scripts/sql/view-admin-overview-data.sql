USE [NexusWorkspaceCodeFirstDb];
GO
-- Read-only checks for the administrator overview; no passwords or token values.
SELECT role,status,COUNT(*) AS accounts FROM dbo.users GROUP BY role,status ORDER BY role,status;
SELECT status,COUNT(*) AS bookings FROM dbo.bookings GROUP BY status;
SELECT status,COUNT(*) AS sessions FROM dbo.consultations GROUP BY status;
SELECT COUNT(*) AS active_workspaces FROM dbo.spaces WHERE status='active';
SELECT COUNT(*) AS pending_approvals FROM dbo.approval_requests WHERE status='pending';
SELECT COUNT(*) AS pending_payouts FROM dbo.payouts WHERE status='requested';
SELECT COUNT(*) AS open_support FROM dbo.support_tickets WHERE status='open';
SELECT TOP (8) id,action,created_at FROM dbo.audit_log ORDER BY created_at DESC;
-- Volume/revenue reflect recognized PAID transactions, including cancellation
-- penalties, provider commissions and provider-funded offers. They are not
-- equal to SUM(total_fee) over every booking or pending payment reference.
