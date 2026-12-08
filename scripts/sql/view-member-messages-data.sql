-- Connect to localhost in SSMS, then execute the whole script.
-- Read-only: no sample messages, accounts or bookings are inserted.
USE [NexusWorkspaceCodeFirstDb];
GO
SELECT @@SERVERNAME AS server_name, DB_NAME() AS database_name;
DECLARE @Email nvarchar(150) = NULL; -- Optionally enter your registered email.

-- Your conversations and the accounts allowed to read them.
SELECT TOP (50) t.id AS thread_id, t.subject, s.name AS workspace,
       u.name AS participant_name, u.email, p.last_read_at,
       (SELECT COUNT(*) FROM dbo.messages AS m WHERE m.thread_id = t.id) AS message_count
FROM dbo.threads AS t
JOIN dbo.thread_participants AS p ON p.thread_id = t.id
JOIN dbo.users AS u ON u.id = p.user_id
LEFT JOIN dbo.spaces AS s ON s.id = t.space_id
WHERE @Email IS NULL OR EXISTS (
    SELECT 1 FROM dbo.thread_participants AS own
    JOIN dbo.users AS me ON me.id = own.user_id
    WHERE own.thread_id = t.id AND me.email = @Email)
ORDER BY t.id DESC, u.id;

-- Real sent messages; timestamps are stored in UTC.
SELECT TOP (100) m.id, m.thread_id, sender.name AS sender_name,
       m.body, m.sent_at AS sent_at_utc, m.client_request_id
FROM dbo.messages AS m
JOIN dbo.users AS sender ON sender.id = m.sender_id
WHERE @Email IS NULL OR EXISTS (
    SELECT 1 FROM dbo.thread_participants AS p
    JOIN dbo.users AS me ON me.id = p.user_id
    WHERE p.thread_id = m.thread_id AND me.email = @Email)
ORDER BY m.id DESC;

-- Expected result: zero rows. The unique index also enforces this rule.
SELECT sender_id, client_request_id, COUNT(*) AS duplicate_count
FROM dbo.messages
WHERE client_request_id IS NOT NULL
GROUP BY sender_id, client_request_id
HAVING COUNT(*) > 1;
