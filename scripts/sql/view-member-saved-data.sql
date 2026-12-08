USE [NexusWorkspaceCodeFirstDb];
GO
SELECT u.email, f.space_id, s.name, f.saved_at FROM dbo.favorite_spaces f JOIN dbo.users u ON u.id=f.user_id JOIN dbo.spaces s ON s.id=f.space_id ORDER BY f.saved_at DESC;
SELECT u.email, f.expert_id, e.title, f.saved_at FROM dbo.favorite_experts f JOIN dbo.users u ON u.id=f.user_id JOIN dbo.experts e ON e.id=f.expert_id ORDER BY f.saved_at DESC;
