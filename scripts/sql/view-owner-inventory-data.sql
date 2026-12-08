USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @Email nvarchar(254)=N'owner@example.com';
DECLARE @OwnerId int;
SELECT @OwnerId=id FROM dbo.users WHERE email=@Email AND role='owner';
SELECT id,name,area,city,address,opening_hours,daily_price,hourly_price,instant_approval,status,row_version
FROM dbo.spaces WHERE owner_id=@OwnerId ORDER BY id DESC;
SELECT u.id,u.space_id,u.code,u.name,u.unit_type,u.zone,u.capacity,u.daily_price,u.hourly_price,u.is_blocked,u.row_version
FROM dbo.units u JOIN dbo.spaces s ON s.id=u.space_id WHERE s.owner_id=@OwnerId ORDER BY u.space_id,u.code;
SELECT s.name AS workspace,a.label AS amenity FROM dbo.space_amenities sa
JOIN dbo.spaces s ON s.id=sa.space_id JOIN dbo.amenities a ON a.id=sa.amenity_id WHERE s.owner_id=@OwnerId;
SELECT s.name AS workspace,sv.name AS service,ss.price FROM dbo.space_services ss
JOIN dbo.spaces s ON s.id=ss.space_id JOIN dbo.services sv ON sv.id=ss.service_id WHERE s.owner_id=@OwnerId;
-- Inspect metadata and storage size, rather than displaying image bytes.
SELECT i.id,i.space_id,i.kind,DATALENGTH(i.content) AS stored_bytes,i.created_at
FROM dbo.space_images i JOIN dbo.spaces s ON s.id=i.space_id WHERE s.owner_id=@OwnerId ORDER BY i.id;
SELECT id,space_id,kind,status,submitted_at FROM dbo.approval_requests
WHERE submitted_by=@OwnerId AND kind='space' ORDER BY id DESC;
