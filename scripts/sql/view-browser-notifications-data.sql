-- In SQL Server Management Studio: connect to localhost with Windows Authentication.
-- Read-only: no endpoint, browser encryption key, authentication cookie or private VAPID key is exposed.
USE [NexusWorkspaceCodeFirstDb];
GO

SELECT @@SERVERNAME AS server_name, DB_NAME() AS database_name;

-- Enter your registered email, or leave NULL to see all regular members.
DECLARE @Email nvarchar(150) = NULL;

SELECT u.id AS user_id, u.name, u.email, p.push_notifications,
       d.id AS device_id, d.enabled AS device_enabled, d.locale,
       d.created_at AS registered_at_utc, d.updated_at AS updated_at_utc,
       CASE WHEN d.enabled = 1 AND u.status = 'active' AND d.security_stamp = u.security_stamp
            THEN 'Active' ELSE 'Off or sign-in required' END AS delivery_status
FROM dbo.users AS u
LEFT JOIN dbo.user_preferences AS p ON p.user_id = u.id
LEFT JOIN dbo.browser_push_devices AS d ON d.user_id = u.id
WHERE u.role = 'user' AND (@Email IS NULL OR u.email = @Email)
ORDER BY u.id DESC, d.updated_at DESC;

SELECT TOP (50) u.email, n.id AS notification_id, n.title,
       r.attempts, r.status_code, r.completed_at AS completed_at_utc, r.retry_at AS retry_at_utc,
       CASE WHEN r.completed_at IS NOT NULL AND r.status_code = 201 THEN 'Accepted by push provider'
            WHEN r.completed_at IS NOT NULL OR r.attempts >= 5 THEN 'Stopped'
            ELSE 'Waiting to retry' END AS delivery_status
FROM dbo.browser_push_deliveries AS r
INNER JOIN dbo.browser_push_devices AS d ON d.id = r.device_id
INNER JOIN dbo.users AS u ON u.id = d.user_id
INNER JOIN dbo.notifications AS n ON n.id = r.notification_id
WHERE @Email IS NULL OR u.email = @Email
ORDER BY n.id DESC;

-- Manual Send test checks the transport and is not stored as a business notification.
-- The receipts above record real notification rows created AFTER a device was enabled.
-- A provider acceptance is not proof that the operating system displayed a popup.
