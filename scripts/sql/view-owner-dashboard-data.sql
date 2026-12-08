USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace with the email used to register the space owner.
DECLARE @Email nvarchar(254) = N'owner@example.com';
DECLARE @OwnerId int;
SELECT @OwnerId = id FROM dbo.users WHERE email = @Email AND role = 'owner';
SELECT id, name, email, role, status FROM dbo.users WHERE id = @OwnerId;
SELECT id, name, city, status FROM dbo.spaces WHERE owner_id = @OwnerId ORDER BY id;
SELECT TOP (50) b.id, s.name AS workspace, b.booking_date, b.start_time, b.end_time,
       b.status, b.payment_status, b.total_fee, b.row_version
FROM dbo.bookings b JOIN dbo.spaces s ON s.id = b.space_id
WHERE s.owner_id = @OwnerId ORDER BY b.id DESC;
SELECT u.id, u.code, u.unit_type, u.is_blocked, s.name AS workspace
FROM dbo.units u JOIN dbo.spaces s ON s.id = u.space_id WHERE s.owner_id = @OwnerId;
SELECT TOP (20) r.id, r.booking_id, r.status, r.created_at
FROM dbo.service_requests r JOIN dbo.bookings b ON b.id = r.booking_id
JOIN dbo.spaces s ON s.id = b.space_id WHERE s.owner_id = @OwnerId ORDER BY r.id DESC;
SELECT id, amount, status, requested_at FROM dbo.payouts WHERE user_id = @OwnerId ORDER BY id DESC;
