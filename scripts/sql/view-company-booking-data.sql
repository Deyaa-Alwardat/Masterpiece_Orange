USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace with the representative's registered email. Read-only inspection.
DECLARE @Email nvarchar(254) = N'company@example.com';
DECLARE @CompanyId int;
SELECT @CompanyId=company_id FROM dbo.users
WHERE email=@Email AND role='company' AND status='active';
SELECT id,name,status FROM dbo.companies WHERE id=@CompanyId;
SELECT b.id,b.user_id,b.booked_by,s.name AS workspace,b.booking_date,
       b.duration_type,b.start_time,b.end_time,b.people,b.status,
       b.base_fee,b.service_fee,b.addons_fee,b.total_fee,
       b.payment_status,b.payment_method,b.pay_by,b.created_at
FROM dbo.bookings b JOIN dbo.spaces s ON s.id=b.space_id
WHERE b.company_id=@CompanyId AND b.payer='company' ORDER BY b.id DESC;
SELECT link.booking_id,u.code,u.name,u.capacity
FROM dbo.booking_units link JOIN dbo.units u ON u.id=link.unit_id
JOIN dbo.bookings b ON b.id=link.booking_id
WHERE b.company_id=@CompanyId AND b.payer='company' ORDER BY b.id DESC;
SELECT link.booking_id,s.name,link.price
FROM dbo.booking_services link JOIN dbo.services s ON s.id=link.service_id
JOIN dbo.bookings b ON b.id=link.booking_id
WHERE b.company_id=@CompanyId AND b.payer='company' ORDER BY b.id DESC;
SELECT i.id,i.invoice_number,i.currency,i.status,i.total,l.booking_id,l.amount
FROM dbo.company_invoices i JOIN dbo.company_invoice_lines l ON l.invoice_id=i.id
WHERE i.company_id=@CompanyId ORDER BY i.id DESC;
-- Instant approval creates an unpaid invoice. Manual approval creates it later.
-- Approval is not a paid/confirmed visit; no wallet is debited by this page.
