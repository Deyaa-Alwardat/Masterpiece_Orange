-- Read-only. Select the same database used by the running website in SSMS.
SELECT DB_NAME() AS database_name, @@SERVERNAME AS server_name;

SELECT s.id AS space_id, s.name AS space_name, s.status,
       p.image_id, p.width, p.depth, p.updated_at
FROM dbo.spaces AS s
LEFT JOIN dbo.space_floor_plans AS p ON p.space_id = s.id
ORDER BY s.id;

SELECT u.space_id, s.name AS space_name, u.id AS unit_id, u.code,
       u.unit_type, u.capacity, u.plan_x, u.plan_y,
       CASE WHEN u.plan_x IS NULL OR u.plan_y IS NULL
            THEN 'Not placed' ELSE 'Placed' END AS layout_status
FROM dbo.units AS u
JOIN dbo.spaces AS s ON s.id = u.space_id
ORDER BY u.space_id, u.id;
