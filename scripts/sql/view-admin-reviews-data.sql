USE [NexusWorkspaceCodeFirstDb];
GO
-- Read-only checks. Use the SQL Server instance configured for the application.
-- Enter the REVIEW AUTHOR email to inspect their saved feedback.
DECLARE @Email varchar(150) = 'YOUR_REGISTERED_EMAIL';
DECLARE @UserId int = (SELECT id FROM dbo.users WHERE email=@Email);
IF @UserId IS NULL THROW 50001, 'No reviewer with this email exists in the selected database.', 1;
DECLARE @Now datetime2 = CAST(SYSUTCDATETIME() AT TIME ZONE 'UTC' AT TIME ZONE 'Jordan Standard Time' AS datetime2);
DECLARE @Today date = CAST(@Now AS date), @Time time = CAST(@Now AS time);
DECLARE @SessionCutoff datetime2 = DATEADD(hour,-1,@Now);
SELECT DB_NAME() AS database_name;

-- This is the original review data. Opening the admin page does not update it.
SELECT r.id,r.author_id,r.booking_id,r.consultation_id,r.rating,r.comment,r.tags,r.created_at
FROM dbo.reviews r WHERE r.author_id=@UserId ORDER BY r.created_at DESC,r.id DESC;

-- Eligibility uses the same completed/paid/author/end-time rules as the application.
SELECT r.id,r.rating,
 CASE WHEN b.id IS NOT NULL THEN 'spaces' ELSE 'sessions' END AS review_kind,
 CASE WHEN b.id IS NOT NULL THEN b.status ELSE c.status END AS reservation_status,
 CASE WHEN b.id IS NOT NULL THEN b.payment_status ELSE c.payment_status END AS payment_status,
 CASE WHEN
  (b.id IS NOT NULL AND b.user_id=r.author_id AND b.status='completed' AND b.payment_status IN ('paid','refunded')
   AND (b.booking_date<@Today OR (b.booking_date=@Today AND b.duration_type='hourly' AND b.end_time<=@Time)))
  OR
  (c.id IS NOT NULL AND c.user_id=r.author_id AND c.status='completed' AND c.payment_status IN ('paid','refunded')
   AND (c.session_date<CAST(@SessionCutoff AS date) OR (c.session_date=CAST(@SessionCutoff AS date) AND c.session_time<=CAST(@SessionCutoff AS time))))
  THEN 1 ELSE 0 END AS included_in_rating
FROM dbo.reviews r
LEFT JOIN dbo.bookings b ON b.id=r.booking_id
LEFT JOIN dbo.consultations c ON c.id=r.consultation_id
WHERE r.author_id=@UserId ORDER BY r.id DESC;

-- Current provider averages include ALL eligible authors, not only the selected reviewer.
SELECT s.id,s.name,COUNT(*) AS eligible_reviews,AVG(CAST(r.rating AS decimal(9,4))) AS calculated_average
FROM dbo.reviews r JOIN dbo.bookings b ON b.id=r.booking_id JOIN dbo.spaces s ON s.id=b.space_id
WHERE r.consultation_id IS NULL AND b.user_id=r.author_id AND b.status='completed' AND b.payment_status IN ('paid','refunded')
 AND (b.booking_date<@Today OR (b.booking_date=@Today AND b.duration_type='hourly' AND b.end_time<=@Time))
 AND EXISTS (SELECT 1 FROM dbo.reviews mine JOIN dbo.bookings mb ON mb.id=mine.booking_id WHERE mine.author_id=@UserId AND mb.space_id=s.id)
GROUP BY s.id,s.name;
SELECT e.id,u.name,COUNT(*) AS eligible_reviews,AVG(CAST(r.rating AS decimal(9,4))) AS calculated_average
FROM dbo.reviews r JOIN dbo.consultations c ON c.id=r.consultation_id JOIN dbo.experts e ON e.id=c.expert_id JOIN dbo.users u ON u.id=e.user_id
WHERE r.booking_id IS NULL AND c.user_id=r.author_id AND c.status='completed' AND c.payment_status IN ('paid','refunded')
 AND (c.session_date<CAST(@SessionCutoff AS date) OR (c.session_date=CAST(@SessionCutoff AS date) AND c.session_time<=CAST(@SessionCutoff AS time)))
 AND EXISTS (SELECT 1 FROM dbo.reviews mine JOIN dbo.consultations mc ON mc.id=mine.consultation_id WHERE mine.author_id=@UserId AND mc.expert_id=e.id)
GROUP BY e.id,u.name;
