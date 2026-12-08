USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace with the company representative's sign-in email, then execute all statements.
DECLARE @Email nvarchar(254) = N'company@example.com';
DECLARE @UserId int, @CompanyId int;
SELECT @UserId=id, @CompanyId=company_id FROM dbo.users WHERE email=@Email AND role='company' AND status='active';
SELECT id,name,email,phone,city,bio,row_version FROM dbo.users WHERE id=@UserId;
SELECT id,name,contact_email,industry,size_range,city,tax_id,website,monthly_budget,status
FROM dbo.companies WHERE id=@CompanyId;
-- Identity changes on an approved company require review again. Contact/budget edits do not.
SELECT id,kind,status,submitted_at,decided_at FROM dbo.approval_requests
WHERE company_id=@CompanyId AND kind='company' ORDER BY id DESC;
SELECT id,name,job_title FROM dbo.company_members WHERE company_id=@CompanyId AND user_id=@UserId;
-- Never display password hashes, security stamps, protected profile tokens or image bytes.
