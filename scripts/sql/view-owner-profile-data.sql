USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace this with the owner's registered email. Never select password_hash or security_stamp.
DECLARE @Email nvarchar(254) = N'owner@example.com';
SELECT id, name, email, phone, city, bio, role, status, created_at,
       CASE WHEN avatar_image IS NULL THEN 0 ELSE 1 END AS has_photo,
       DATALENGTH(avatar_image) AS photo_bytes, row_version
FROM dbo.users
WHERE email = @Email AND role = 'owner';
