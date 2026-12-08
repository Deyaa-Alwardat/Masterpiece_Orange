-- Run in SSMS on server: localhost (Windows Authentication).
-- This script only reads data; it never changes a user.
USE [NexusWorkspaceCodeFirstDb];
GO

-- Confirm which server and database you are viewing.
SELECT @@SERVERNAME AS server_name, DB_NAME() AS database_name;

-- Change the optional email value to see one account.
-- Leave it NULL to see all regular members.
DECLARE @Email nvarchar(254) = NULL;

SELECT id, name, email, phone, city, bio,
       CASE WHEN avatar_image IS NULL THEN 'No photo' ELSE 'Photo saved' END AS photo_status,
       DATALENGTH(avatar_image) AS photo_bytes,
       created_at
FROM dbo.users
WHERE role = 'user' AND (@Email IS NULL OR email = @Email)
ORDER BY id DESC;

-- Password hashes, security stamps and reset tokens are intentionally excluded.
