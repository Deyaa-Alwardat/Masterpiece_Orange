USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace this with the company account email, then run the complete script.
DECLARE @Email nvarchar(254) = N'company@example.com';
DECLARE @UserId int, @CompanyId int;
SELECT @UserId = u.id, @CompanyId = c.id
FROM dbo.users u JOIN dbo.companies c ON c.id = u.company_id
WHERE u.email = @Email AND u.role = 'company' AND u.status = 'active' AND c.status = 'approved';

SELECT id, name, monthly_budget, status FROM dbo.companies WHERE id = @CompanyId;
SELECT b.id, b.booking_date, b.status, b.payment_status, b.total_fee, b.cancel_penalty, s.name AS workspace
FROM dbo.bookings b JOIN dbo.spaces s ON b.space_id = s.id
WHERE b.company_id = @CompanyId AND b.payer = 'company' ORDER BY b.booking_date DESC, b.id DESC;
SELECT id, session_date, session_time, status, payment_status, total_fee, cancel_penalty
FROM dbo.consultations WHERE company_id = @CompanyId AND payer = 'company' ORDER BY session_date DESC, id DESC;
SELECT id, invoice_number, currency, total, status, due_at
FROM dbo.company_invoices WHERE company_id = @CompanyId ORDER BY id DESC;
SELECT id, name, job_title FROM dbo.company_members WHERE company_id = @CompanyId ORDER BY name, id;

-- Dashboard commitments use the SERVICE month, not the payment or invoice month.
-- Confirmed/completed paid or invoiced services count at total_fee.
-- Cancelled paid/invoiced services count only at cancel_penalty.
-- Refunds, pending requests, unpaid approvals and personal bookings are excluded.
-- Invoice totals are displayed separately; do not add them to booking spend again.
