-- Select the database used by your running site (NexusWorkspace_TestData for the seed site on 7284).
-- Read-only: planning records do not create bookings, payments or wallet transactions.
DECLARE @MemberEmail nvarchar(255) = N'member.lina@example.test';

SELECT TOP (30) q.id, q.purpose, q.prompt, q.provider, q.model, q.status,
       q.created_at, q.completed_at,
       JSON_VALUE(q.input_json, '$.Date') AS visit_date,
       JSON_VALUE(q.input_json, '$.People') AS people,
       JSON_VALUE(q.input_json, '$.City') AS governorate,
       JSON_VALUE(q.input_json, '$.MaxBudget') AS total_budget,
       JSON_VALUE(q.input_json, '$.NeedExpert') AS needs_expert,
       JSON_VALUE(q.input_json, '$.ExpertTopic') AS expertise
FROM dbo.ai_queries AS q
JOIN dbo.users AS u ON u.id = q.user_id
WHERE u.email = @MemberEmail AND q.purpose IN ('day_plan_intent', 'day_plan')
ORDER BY q.id DESC;
