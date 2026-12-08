USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @Email nvarchar(254)=N'owner@example.com';
DECLARE @OwnerId int;
SELECT @OwnerId=id FROM dbo.users WHERE email=@Email AND role='owner';
SELECT b.id,s.name AS workspace,b.booking_date,b.start_time,b.end_time,b.status,b.payment_status,
       b.base_fee,b.addons_fee,b.service_fee,b.total_fee,b.cancel_penalty,b.cancel_reason,b.pay_by,b.row_version
FROM dbo.bookings b JOIN dbo.spaces s ON s.id=b.space_id WHERE s.owner_id=@OwnerId ORDER BY b.id DESC;
SELECT r.id,r.booking_id,s.name AS workspace,u.code,sv.name AS service,r.note,r.status,r.created_at
FROM dbo.service_requests r JOIN dbo.bookings b ON b.id=r.booking_id JOIN dbo.spaces s ON s.id=b.space_id
JOIN dbo.units u ON u.id=r.unit_id JOIN dbo.services sv ON sv.id=r.service_id
WHERE s.owner_id=@OwnerId ORDER BY r.id DESC;
-- A cancellation or no-show may create one member-wallet refund. This is a simulation ledger.
SELECT w.id,w.booking_id,w.type,w.amount,w.created_at
FROM dbo.wallet_transactions w JOIN dbo.bookings b ON b.id=w.booking_id JOIN dbo.spaces s ON s.id=b.space_id
WHERE s.owner_id=@OwnerId AND w.type='refund' ORDER BY w.id DESC;
SELECT a.id,a.action,a.detail,a.created_at FROM dbo.audit_log a WHERE a.actor_id=@OwnerId ORDER BY a.id DESC;
