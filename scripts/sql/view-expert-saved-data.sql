USE [NexusWorkspaceCodeFirstDb];
GO
-- Replace this with the expert's registered email. No password or token is selected.
DECLARE @Email nvarchar(254) = N'expert@example.com';
DECLARE @UserId int;
SELECT @UserId = id FROM dbo.users WHERE email = @Email AND role = 'expert';

SELECT f.user_id, f.space_id, f.saved_at,
       CASE WHEN s.status = 'active' AND owner.status = 'active' AND owner.role IN ('owner', 'admin')
            THEN s.name ELSE N'Unavailable workspace' END AS workspace_name,
       s.status AS listing_status
FROM dbo.favorite_spaces f
JOIN dbo.spaces s ON s.id = f.space_id
JOIN dbo.users owner ON owner.id = s.owner_id
WHERE f.user_id = @UserId
ORDER BY f.saved_at DESC, f.space_id DESC;
