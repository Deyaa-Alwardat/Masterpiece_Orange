USE [NexusWorkspaceCodeFirstDb];
GO
-- Set the representative's registered email, then execute the complete script.
DECLARE @Email nvarchar(254)=N'company@example.com';
DECLARE @CompanyId int;
SELECT @CompanyId=company_id FROM dbo.users WHERE email=@Email AND role='company' AND status='active';
SELECT id,name,status FROM dbo.companies WHERE id=@CompanyId;
SELECT b.id,b.booked_by,s.name AS workspace,b.booking_date,b.start_time,b.end_time,
       b.status,b.payment_status,b.total_fee,b.pay_by
FROM dbo.bookings b JOIN dbo.spaces s ON s.id=b.space_id
WHERE b.company_id=@CompanyId AND b.payer='company' ORDER BY b.id DESC;
SELECT c.id,c.booked_by,u.name AS expert,c.session_date,c.session_time,c.topic,c.mode,
       c.status,c.payment_status,c.total_fee,c.pay_by
FROM dbo.consultations c JOIN dbo.experts e ON e.id=c.expert_id JOIN dbo.users u ON u.id=e.user_id
WHERE c.company_id=@CompanyId AND c.payer='company' ORDER BY c.id DESC;
SELECT i.id,i.invoice_number,i.status,i.total,l.booking_id,l.consultation_id,l.amount
FROM dbo.company_invoices i LEFT JOIN dbo.company_invoice_lines l ON l.invoice_id=i.id
WHERE i.company_id=@CompanyId ORDER BY i.id DESC;
-- After unpaid cancellation the reservation stays in history, and the invoice line is removed.
-- A now-empty invoice has total 0 and status cancelled. Paid invoices require administrator credit.
