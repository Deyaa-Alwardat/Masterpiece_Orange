USE [NexusWorkspaceCodeFirstDb];
GO
SELECT TOP(100) r.id,u.email,r.booking_id,r.consultation_id,r.rating,r.comment,r.created_at FROM dbo.reviews r JOIN dbo.users u ON u.id=r.author_id ORDER BY r.id DESC;
