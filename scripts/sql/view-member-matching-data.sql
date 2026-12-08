USE [NexusWorkspaceCodeFirstDb];
GO
DECLARE @Email nvarchar(150)=NULL; -- Optionally enter your registered email.
SELECT TOP(50) q.id,u.email,q.purpose,q.prompt,q.provider,q.model,q.status,q.created_at,q.completed_at FROM dbo.ai_queries q JOIN dbo.users u ON u.id=q.user_id WHERE @Email IS NULL OR u.email=@Email ORDER BY q.id DESC;
SELECT TOP(100) r.query_id,r.expert_id,r.rank,r.score,r.reason FROM dbo.ai_recommendations r JOIN dbo.ai_queries q ON q.id=r.query_id JOIN dbo.users u ON u.id=q.user_id WHERE @Email IS NULL OR u.email=@Email ORDER BY r.query_id DESC,r.rank;
SELECT TOP(50) c.id,u.email,c.expert_id,c.session_date,c.session_time,c.topic,c.status,c.payment_status,c.total_fee FROM dbo.consultations c JOIN dbo.users u ON u.id=c.user_id WHERE @Email IS NULL OR u.email=@Email ORDER BY c.id DESC;
