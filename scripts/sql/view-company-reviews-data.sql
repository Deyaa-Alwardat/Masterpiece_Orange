-- Select the SQL Server instance configured for the running NEXUS application.
USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @Email nvarchar(150) = N'YOUR_REGISTERED_EMAIL';
DECLARE @UserId int, @CompanyId int;
SELECT @UserId = u.id, @CompanyId = u.company_id
FROM dbo.users u JOIN dbo.companies company ON company.id = u.company_id
WHERE u.email = @Email AND u.role = 'company' AND u.status = 'active' AND company.status = 'approved';

SELECT review.id AS review_id, review.booking_id, review.consultation_id,
       CASE WHEN review.booking_id IS NOT NULL THEN 'spaces' ELSE 'sessions' END AS kind,
       COALESCE(space.name, expert_user.name) AS target_name,
       review.rating, review.tags, review.comment, review.created_at,
       CASE WHEN review.booking_id IS NOT NULL THEN space.rating_avg ELSE expert.rating_avg END AS provider_rating_average
FROM dbo.reviews review
LEFT JOIN dbo.bookings booking ON booking.id = review.booking_id
LEFT JOIN dbo.spaces space ON space.id = booking.space_id
LEFT JOIN dbo.consultations session ON session.id = review.consultation_id
LEFT JOIN dbo.experts expert ON expert.id = session.expert_id
LEFT JOIN dbo.users expert_user ON expert_user.id = expert.user_id
WHERE review.author_id = @UserId AND (
    booking.company_id = @CompanyId AND booking.user_id = @UserId AND booking.payer = 'company'
    OR session.company_id = @CompanyId AND session.user_id = @UserId AND session.payer = 'company')
ORDER BY review.created_at DESC, review.id DESC;

SELECT id, actor_id, action, detail, created_at
FROM dbo.audit_log WHERE actor_id = @UserId AND action = 'company_review_published'
ORDER BY id DESC;
