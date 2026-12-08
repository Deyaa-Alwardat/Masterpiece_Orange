USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @Email nvarchar(150) = NULL; -- Set your member email to filter.
SELECT u.email,COALESCE(SUM(p.points),0) AS points_balance FROM dbo.users u LEFT JOIN dbo.points_ledger p ON p.user_id=u.id WHERE u.role='user' AND (@Email IS NULL OR u.email=@Email) GROUP BY u.id,u.email;
SELECT TOP(100) u.email,p.id,p.booking_id,p.consultation_id,p.offer_id,p.points,p.reason,p.created_at FROM dbo.points_ledger p JOIN dbo.users u ON u.id=p.user_id WHERE @Email IS NULL OR u.email=@Email ORDER BY p.id DESC;
SELECT TOP(100) u.email,c.id,c.offer_id,c.code,c.status,c.expires_at,c.used_at FROM dbo.coupons c JOIN dbo.users u ON u.id=c.user_id WHERE @Email IS NULL OR u.email=@Email ORDER BY c.id DESC;
SELECT id,title,audience,points_cost,per_user_limit,total_limit,min_completed_bookings,is_active,expires_at FROM dbo.offers ORDER BY id DESC;
