-- Run in SSMS against the same SQL Server instance configured for NEXUS.
USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @Email nvarchar(150) = N'YOUR_REGISTERED_EMAIL';
DECLARE @CompanyId int = (SELECT company_id FROM dbo.users WHERE email = @Email AND role = 'company');
SELECT id, company_id, created_by, title, meeting_date, meeting_time,
       duration_minutes, agenda, status, created_at
FROM dbo.meetings WHERE company_id = @CompanyId ORDER BY id DESC;
SELECT a.meeting_id, a.email
FROM dbo.meeting_attendees a JOIN dbo.meetings m ON m.id = a.meeting_id
WHERE m.company_id = @CompanyId ORDER BY a.meeting_id DESC, a.email;
SELECT id, user_id, expert_id, session_date, session_time, topic, status, payment_status
FROM dbo.consultations
WHERE company_id = @CompanyId AND payer = 'company' AND mode = 'online'
ORDER BY session_date DESC;
