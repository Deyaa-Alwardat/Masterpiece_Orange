USE [NexusWorkspaceCodeFirstDb];
GO
-- Choose the same SQL Server instance as the running application.
DECLARE @Email nvarchar(150) = N'YOUR_REGISTERED_EMAIL';
DECLARE @UserId int = (
    SELECT u.id FROM dbo.users u JOIN dbo.companies company ON company.id = u.company_id
    WHERE u.email = @Email AND u.role = 'company' AND u.status = 'active' AND company.status = 'approved'
);

SELECT favorite.user_id, favorite.space_id, space.name, space.city, space.area,
       space.status AS listing_status, owner.status AS owner_status, favorite.saved_at
FROM dbo.favorite_spaces favorite JOIN dbo.spaces space ON space.id = favorite.space_id
JOIN dbo.users owner ON owner.id = space.owner_id
WHERE favorite.user_id = @UserId ORDER BY favorite.saved_at DESC, favorite.space_id DESC;

SELECT favorite.user_id, favorite.expert_id, expert_user.name, expert.title,
       expert.status AS listing_status, expert_user.status AS expert_account_status, favorite.saved_at
FROM dbo.favorite_experts favorite JOIN dbo.experts expert ON expert.id = favorite.expert_id
JOIN dbo.users expert_user ON expert_user.id = expert.user_id
WHERE favorite.user_id = @UserId ORDER BY favorite.saved_at DESC, favorite.expert_id DESC;

SELECT (SELECT COUNT(*) FROM dbo.favorite_spaces WHERE user_id = @UserId) AS saved_workspaces,
       (SELECT COUNT(*) FROM dbo.favorite_experts WHERE user_id = @UserId) AS saved_experts;
