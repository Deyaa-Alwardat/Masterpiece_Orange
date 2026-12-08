-- Read-only: connect to the same SQL Server instance as the application.
USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @email nvarchar(150)=N'YOUR_REGISTERED_EMAIL';
SELECT id,name,email,role,status,phone,city,bio,created_at,
 CASE WHEN avatar_image IS NULL THEN 0 ELSE 1 END AS has_photo,
 DATALENGTH(avatar_image) AS photo_bytes,row_version
FROM dbo.users WHERE email=@email;
SELECT TOP (20) a.id,a.action,a.created_at FROM dbo.audit_log a
JOIN dbo.users u ON u.id=a.actor_id WHERE u.email=@email
AND a.action IN ('admin_profile_updated','admin_password_changed') ORDER BY a.id DESC;
-- Show counts only: no passwords, reset tokens, security stamps or push subscriptions.
SELECT COUNT(*) AS unused_reset_links FROM dbo.password_reset_tokens t
JOIN dbo.users u ON u.id=t.user_id WHERE u.email=@email AND t.used_at IS NULL;
SELECT COUNT(*) AS enabled_browser_devices FROM dbo.browser_push_devices d
JOIN dbo.users u ON u.id=d.user_id WHERE u.email=@email AND d.enabled=1;
