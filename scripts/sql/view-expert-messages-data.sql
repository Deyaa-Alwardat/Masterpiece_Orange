USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace this with the expert's registered sign-in email.
DECLARE @Email nvarchar(254) = N'expert@example.com';
DECLARE @UserId int;
SELECT @UserId = id FROM dbo.users WHERE email = @Email AND role = 'expert';

-- Only conversations in which this expert participates.
SELECT t.id, t.subject, t.created_at, own.last_read_at,
       (SELECT COUNT(*) FROM dbo.messages m
        WHERE m.thread_id = t.id AND m.sender_id <> @UserId
          AND (own.last_read_at IS NULL OR m.sent_at > own.last_read_at)) AS unread_messages
FROM dbo.threads t JOIN dbo.thread_participants own ON own.thread_id = t.id
WHERE own.user_id = @UserId ORDER BY t.id DESC;

-- Messages stay plain text; passwords and reset tokens are never selected here.
SELECT TOP (100) m.id, m.thread_id, sender.name AS sender_name, m.body, m.sent_at
FROM dbo.messages m JOIN dbo.users sender ON sender.id = m.sender_id
WHERE EXISTS (SELECT 1 FROM dbo.thread_participants p
              WHERE p.thread_id = m.thread_id AND p.user_id = @UserId)
ORDER BY m.id DESC;
