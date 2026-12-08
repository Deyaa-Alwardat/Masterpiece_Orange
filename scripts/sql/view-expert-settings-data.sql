USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @Email nvarchar(254) = N'expert@example.com';
DECLARE @UserId int;
SELECT @UserId = id FROM dbo.users WHERE email = @Email AND role = 'expert';

-- A first GET does not create defaults. This row appears after saving or enabling push.
SELECT user_id, email_notifications, booking_alerts, marketing_emails,
       push_notifications, time_zone, row_version
FROM dbo.user_preferences WHERE user_id = @UserId;

SELECT TOP (10) id, category, subject, message, status, reply, created_at
FROM dbo.support_tickets WHERE user_id = @UserId ORDER BY created_at DESC, id DESC;

-- Device state only: never select the encrypted subscription, endpoint or security stamp.
SELECT id, enabled, locale, created_at, updated_at
FROM dbo.browser_push_devices WHERE user_id = @UserId ORDER BY updated_at DESC;

SELECT TOP (10) id, title, body, is_read, created_at
FROM dbo.notifications WHERE user_id = @UserId ORDER BY id DESC;
