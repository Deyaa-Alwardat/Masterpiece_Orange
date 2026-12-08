-- Read only. Use the application's SQL Server instance and database.
USE [NexusWorkspaceCodeFirstDb];
GO
SELECT name,value,updated_at FROM dbo.settings
WHERE name IN ('workspace_user_fee','workspace_commission','consultation_user_fee','consultation_commission',
'min_payout','cancel_hours','pay_hours','booking_window_days','allow_signups','maintenance','points_per_jod','coupon_valid_days')
ORDER BY name;
-- Missing rows use the documented platform defaults; they are not demo data.
SELECT TOP (30) id,actor_id,action,detail,created_at FROM dbo.audit_log
WHERE action='platform_settings_updated' ORDER BY id DESC;
-- Snapshot examples: previous booking prices/deadlines remain unchanged.
SELECT TOP (10) id,booking_date,base_fee,service_fee,owner_commission,total_fee,pay_by
FROM dbo.bookings ORDER BY id DESC;
SELECT TOP (10) id,session_date,base_fee,service_fee,expert_commission,total_fee,pay_by
FROM dbo.consultations ORDER BY id DESC;
