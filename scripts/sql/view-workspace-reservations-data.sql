-- SSMS: localhost / Windows Authentication. Run the whole script.
-- Read-only: this script does not create spaces, users, reservations or wallet credit.
USE [NexusWorkspaceCodeFirstDb];
GO

SELECT @@SERVERNAME AS server_name, DB_NAME() AS database_name;
DECLARE @Email nvarchar(150) = NULL; -- Replace NULL with 'your-registered-email' to filter bookings.

-- A workspace is public only when BOTH it and its owner are active.
SELECT s.id AS workspace_id, s.name, s.city, s.area,
       s.status AS workspace_status, owner.status AS owner_status,
       s.instant_approval, s.daily_price, s.hourly_price, s.opening_hours,
       (SELECT COUNT(*) FROM dbo.units AS unit WHERE unit.space_id = s.id) AS unit_count
FROM dbo.spaces AS s
JOIN dbo.users AS owner ON owner.id = s.owner_id
ORDER BY s.id DESC;

-- A workspace needs units before a member can reserve it.
SELECT unit.id AS unit_id, s.name AS workspace, unit.code, unit.name,
       unit.unit_type, unit.zone, unit.capacity, unit.is_blocked,
       COALESCE(unit.daily_price, s.daily_price) AS daily_price,
       COALESCE(unit.hourly_price, s.hourly_price) AS hourly_price
FROM dbo.units AS unit
JOIN dbo.spaces AS s ON s.id = unit.space_id
ORDER BY unit.space_id, unit.code;

-- Review alone creates no row. Confirming the review creates a reservation here.
SELECT b.id AS booking_id, u.email, s.name AS workspace,
       b.booking_date, b.duration_type, b.start_time, b.end_time, b.people,
       b.status, b.payment_status, b.payer, b.company_id,
       b.base_fee, b.service_fee, b.addons_fee, b.total_fee,
       b.request_id, b.pay_by AS pay_by_utc, b.created_at AS created_at_utc
FROM dbo.bookings AS b
JOIN dbo.users AS u ON u.id = b.user_id
JOIN dbo.spaces AS s ON s.id = b.space_id
WHERE @Email IS NULL OR u.email = @Email
ORDER BY b.id DESC;

SELECT link.booking_id, unit.code, unit.name, unit.unit_type
FROM dbo.booking_units AS link
JOIN dbo.units AS unit ON unit.id = link.unit_id
JOIN dbo.bookings AS b ON b.id = link.booking_id
JOIN dbo.users AS u ON u.id = b.user_id
WHERE @Email IS NULL OR u.email = @Email
ORDER BY link.booking_id DESC, unit.code;

SELECT link.booking_id, service.name AS addon, link.price
FROM dbo.booking_services AS link
JOIN dbo.services AS service ON service.id = link.service_id
JOIN dbo.bookings AS b ON b.id = link.booking_id
JOIN dbo.users AS u ON u.id = b.user_id
WHERE @Email IS NULL OR u.email = @Email
ORDER BY link.booking_id DESC;

SELECT t.id AS transaction_id, u.email, t.booking_id,
       t.type, t.amount, t.method, t.created_at AS created_at_utc
FROM dbo.wallet_transactions AS t
JOIN dbo.users AS u ON u.id = t.user_id
WHERE t.booking_id IS NOT NULL AND (@Email IS NULL OR u.email = @Email)
ORDER BY t.id DESC;

-- Instant approval: approved + unpaid, then confirmed + paid after wallet payment.
-- Manual approval: pending, then approved by the workspace owner before payment.
-- The protected request_id prevents one submitted review from creating duplicates.
-- A 0-row result is valid when no real records have been created yet.
-- Booking dates/times are Jordan local time. *_utc values are UTC.
