USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace with the space owner's registered email. Run the whole script.
DECLARE @Email nvarchar(254) = N'owner@example.com';
DECLARE @OwnerId int;
SELECT @OwnerId = id FROM dbo.users WHERE email = @Email AND role = 'owner';
DECLARE @Now datetime2 = CAST(SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'Jordan Standard Time' AS datetime2);

-- Same eligibility as the owner page: actual guest, completed booking,
-- paid/refunded, service already ended. Today's daily bookings are not over yet.
SELECT r.id AS review_id, b.id AS booking_id, s.name AS workspace,
       u.name AS guest, r.rating, r.comment, r.tags, r.created_at
FROM dbo.reviews r
JOIN dbo.bookings b ON r.booking_id = b.id AND r.author_id = b.user_id
JOIN dbo.spaces s ON b.space_id = s.id
JOIN dbo.users u ON r.author_id = u.id
WHERE s.owner_id = @OwnerId AND r.consultation_id IS NULL
  AND b.status = 'completed' AND b.payment_status IN ('paid', 'refunded')
  AND (b.booking_date < CAST(@Now AS date) OR
       (b.booking_date = CAST(@Now AS date) AND b.duration_type = 'hourly' AND b.end_time <= CAST(@Now AS time)))
ORDER BY r.created_at DESC, r.id DESC;
