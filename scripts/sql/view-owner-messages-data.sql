USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @Email nvarchar(254)=N'owner@example.com';
DECLARE @OwnerId int;
SELECT @OwnerId=id FROM dbo.users WHERE email=@Email AND role='owner';
-- A conversation is visible only through this account's participant row.
SELECT t.id,t.space_id,t.subject,t.created_at,p.last_read_at
FROM dbo.threads t JOIN dbo.thread_participants p ON p.thread_id=t.id
WHERE p.user_id=@OwnerId ORDER BY t.id DESC;
SELECT TOP (100) m.id,m.thread_id,m.sender_id,m.body,m.sent_at,m.client_request_id
FROM dbo.messages m JOIN dbo.thread_participants p ON p.thread_id=m.thread_id AND p.user_id=@OwnerId
ORDER BY m.id DESC;
SELECT p.thread_id,p.user_id,u.name,p.last_read_at
FROM dbo.thread_participants p JOIN dbo.users u ON u.id=p.user_id
WHERE EXISTS(SELECT 1 FROM dbo.thread_participants own WHERE own.thread_id=p.thread_id AND own.user_id=@OwnerId)
ORDER BY p.thread_id,p.user_id;
SELECT b.id AS booking_id,s.name AS workspace,u.name AS guest,b.status
FROM dbo.bookings b JOIN dbo.spaces s ON s.id=b.space_id JOIN dbo.users u ON u.id=b.user_id
WHERE s.owner_id=@OwnerId AND u.status='active' AND u.role IN ('user','company') ORDER BY b.id DESC;
