-- Connect in SSMS to localhost using Windows Authentication.
-- These queries only read data. No rows are changed.
USE [NexusWorkspaceCodeFirstDb];
GO

SELECT @@SERVERNAME AS server_name, DB_NAME() AS database_name;

-- Optional: enter your registered email. NULL shows all regular members.
DECLARE @Email nvarchar(150) = NULL;

SELECT u.id, u.name, u.email,
       p.email_notifications, p.booking_alerts, p.marketing_emails,
       p.push_notifications, p.time_zone,
       CONVERT(varchar(18), p.row_version, 1) AS settings_version
FROM dbo.users AS u
LEFT JOIN dbo.user_preferences AS p ON p.user_id = u.id
WHERE u.role = 'user' AND (@Email IS NULL OR u.email = @Email)
ORDER BY u.id DESC;

SELECT s.id AS request_number, u.email, s.category, s.subject, s.message,
       s.status, s.reply, s.created_at AS created_at_utc
FROM dbo.support_tickets AS s
INNER JOIN dbo.users AS u ON u.id = s.user_id
WHERE u.role = 'user' AND (@Email IS NULL OR u.email = @Email)
ORDER BY s.id DESC;

-- Boolean columns: 1 = enabled, 0 = disabled.
-- A missing preference row is created on the member's first Save changes.
-- Browser push is enabled per device from Settings > Browser notifications.
