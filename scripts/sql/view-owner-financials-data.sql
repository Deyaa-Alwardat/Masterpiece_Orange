USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace with the owner's registered email, then run the complete script.
DECLARE @Email nvarchar(254) = N'owner@example.com';
DECLARE @OwnerId int;
SELECT @OwnerId = id FROM dbo.users WHERE email = @Email AND role = 'owner';

-- Every confirmation ID creates at most one payout request for this account.
SELECT id, user_id, amount, method, status, requested_at, resolved_at, client_request_id
FROM dbo.payouts WHERE user_id = @OwnerId ORDER BY id DESC;

-- Source records: the application applies commission, funded discounts,
-- cancellation ratios, Jordan completion time, and previous payout reservations.
SELECT b.id, s.name AS workspace, b.booking_date, b.duration_type,
       b.start_time, b.end_time, b.status, b.payment_status, b.base_fee,
       b.addons_fee, b.owner_commission, b.total_fee, b.cancel_penalty
FROM dbo.bookings b JOIN dbo.spaces s ON b.space_id = s.id
WHERE s.owner_id = @OwnerId
ORDER BY b.booking_date DESC, b.id DESC;
