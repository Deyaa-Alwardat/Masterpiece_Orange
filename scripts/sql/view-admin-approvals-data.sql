USE [NexusWorkspaceCodeFirstDb];
GO
-- Read-only checks. Use the SQL Server instance configured for the application.
-- Enter the APPLICANT email whose application was reviewed.
DECLARE @Email varchar(150) = 'YOUR_REGISTERED_EMAIL';
DECLARE @UserId int = (SELECT id FROM dbo.users WHERE email=@Email);
IF @UserId IS NULL THROW 50001, 'No applicant with this email exists in the selected database.', 1;
SELECT DB_NAME() AS database_name;
SELECT id,name,email,role,status,company_id FROM dbo.users WHERE id=@UserId;
SELECT id,kind,status,submitted_by,space_id,expert_id,company_id,note AS submission_note,
       submitted_at,decided_by,decided_at
FROM dbo.approval_requests WHERE submitted_by=@UserId ORDER BY id DESC;

-- Metadata only: private storage paths and file bytes are deliberately excluded.
SELECT d.id,d.approval_id,d.file_name,d.mime_type,d.size_bytes
FROM dbo.approval_documents d JOIN dbo.approval_requests a ON a.id=d.approval_id
WHERE a.submitted_by=@UserId ORDER BY d.id DESC;

-- Compare the reviewed provider's status with the application decision.
SELECT s.id,s.owner_id,s.name,s.status FROM dbo.spaces s
WHERE EXISTS (SELECT 1 FROM dbo.approval_requests a WHERE a.space_id=s.id AND a.submitted_by=@UserId);
SELECT e.id,e.user_id,e.title,e.status FROM dbo.experts e WHERE e.user_id=@UserId;
SELECT c.id,c.name,c.status FROM dbo.companies c
WHERE EXISTS (SELECT 1 FROM dbo.approval_requests a WHERE a.company_id=c.id AND a.submitted_by=@UserId);

-- Decision notes live in the audit summary; the original submission note stays unchanged.
SELECT TOP (20) id,actor_id,action,detail,created_at FROM dbo.audit_log
WHERE action IN ('admin_approval_approved','admin_approval_rejected') ORDER BY id DESC;
SELECT TOP (20) id,type,title,body,created_at FROM dbo.notifications
WHERE user_id=@UserId AND title LIKE 'Application #% reviewed' ORDER BY id DESC;
