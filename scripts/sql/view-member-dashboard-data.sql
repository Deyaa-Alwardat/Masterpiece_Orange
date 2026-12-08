USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @Email nvarchar(150) = NULL; -- Enter your signed-in email.
SELECT u.id,u.email,COALESCE((SELECT SUM(w.amount) FROM dbo.wallet_transactions w WHERE w.user_id=u.id),0) AS wallet_balance,
(SELECT COUNT(*) FROM dbo.favorite_spaces f WHERE f.user_id=u.id)+(SELECT COUNT(*) FROM dbo.favorite_experts f WHERE f.user_id=u.id) AS saved_items,
(SELECT COUNT(*) FROM dbo.reviews r WHERE r.author_id=u.id) AS published_reviews
FROM dbo.users u WHERE u.role='user' AND (@Email IS NULL OR u.email=@Email);
SELECT TOP(50) b.id,u.email,b.booking_date,b.status,b.payment_status,b.pay_by FROM dbo.bookings b JOIN dbo.users u ON u.id=b.user_id WHERE @Email IS NULL OR u.email=@Email ORDER BY b.id DESC;
SELECT TOP(50) c.id,u.email,c.session_date,c.session_time,c.status,c.payment_status,c.pay_by FROM dbo.consultations c JOIN dbo.users u ON u.id=c.user_id WHERE @Email IS NULL OR u.email=@Email ORDER BY c.id DESC;
