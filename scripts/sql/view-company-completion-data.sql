USE [NexusWorkspaceCodeFirstDb];
GO
-- Run on the SQL Server instance used by the application.
-- Replace the email with your registered COMPANY account email.
DECLARE @Email varchar(150) = 'YOUR_REGISTERED_EMAIL';
DECLARE @UserId int, @CompanyId int;
SELECT @UserId=id, @CompanyId=company_id FROM dbo.users WHERE email=@Email AND role='company';
IF @UserId IS NULL THROW 50001, 'No company account with this email exists in the selected database.', 1;
SELECT DB_NAME() AS database_name, @UserId AS user_id, @CompanyId AS company_id;

-- Settings: change a preference in the website and rerun.
SELECT user_id,email_notifications,push_notifications,booking_alerts,marketing_emails,time_zone
FROM dbo.user_preferences WHERE user_id=@UserId;

-- Team contacts do not create login accounts. is_admin is never granted by the contact form.
SELECT id,company_id,user_id,name,email,job_title,is_admin
FROM dbo.company_members WHERE company_id=@CompanyId ORDER BY id DESC;

-- Invoices: submitting a reference leaves the invoice unpaid until administrator review.
SELECT id,company_id,invoice_number,total,currency,status,issued_at,due_at,paid_at
FROM dbo.company_invoices WHERE company_id=@CompanyId ORDER BY id DESC;
SELECT attempt.id,attempt.invoice_id,attempt.provider,attempt.external_payment_id,
       attempt.amount,attempt.currency,attempt.status,attempt.created_at
FROM dbo.payment_attempts attempt JOIN dbo.company_invoices invoice ON invoice.id=attempt.invoice_id
WHERE invoice.company_id=@CompanyId ORDER BY attempt.id DESC;

-- Private messages: list only threads in which this account participates.
SELECT TOP (20) message.id,message.thread_id,message.sender_id,message.body,message.sent_at
FROM dbo.messages message JOIN dbo.thread_participants participant ON participant.thread_id=message.thread_id
WHERE participant.user_id=@UserId ORDER BY message.id DESC;

-- Expert requests: one double-click must produce one session, priced on the server.
SELECT id,user_id,company_id,expert_id,payer,session_date,session_time,status,total_fee,payment_status,payment_method
FROM dbo.consultations WHERE user_id=@UserId AND company_id=@CompanyId AND payer='company' ORDER BY id DESC;
SELECT TOP (10) id,user_id,purpose,status,created_at FROM dbo.ai_queries
WHERE user_id=@UserId AND purpose='experts' ORDER BY id DESC;
