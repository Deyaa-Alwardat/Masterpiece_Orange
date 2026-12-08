-- SSMS: connect to localhost using Windows Authentication.
-- Run the WHOLE script. It reads data only and does not create sample reservations.
USE [NexusWorkspaceCodeFirstDb];
GO

SELECT @@SERVERNAME AS server_name, DB_NAME() AS database_name;
DECLARE @Email nvarchar(150) = NULL; -- Set to your registered email, or leave NULL.

SELECT b.id AS booking_id, u.email, s.name AS workspace, b.booking_date,
       b.duration_type, b.start_time, b.end_time, b.status, b.payment_status,
       b.base_fee, b.service_fee, b.addons_fee, b.discount_amount, b.total_fee,
       b.cancel_penalty, b.cancel_reason, b.pay_by AS pay_by_utc,
       CONVERT(varchar(18), b.row_version, 1) AS booking_version
FROM dbo.bookings AS b
JOIN dbo.users AS u ON u.id = b.user_id
JOIN dbo.spaces AS s ON s.id = b.space_id
WHERE @Email IS NULL OR u.email = @Email
ORDER BY b.id DESC;

SELECT c.id AS session_id, customer.email, expert.name AS expert_name,
       c.session_date, c.session_time, c.mode, c.status, c.payment_status,
       c.total_fee, c.cancel_penalty, c.cancel_reason,
       CONVERT(varchar(18), c.row_version, 1) AS session_version
FROM dbo.consultations AS c
JOIN dbo.users AS customer ON customer.id = c.user_id
JOIN dbo.experts AS e ON e.id = c.expert_id
JOIN dbo.users AS expert ON expert.id = e.user_id
WHERE @Email IS NULL OR customer.email = @Email
ORDER BY c.id DESC;

SELECT t.id AS transaction_id, u.email, t.booking_id, t.consultation_id,
       t.type, t.amount, t.method, t.created_at AS created_at_utc
FROM dbo.wallet_transactions AS t
JOIN dbo.users AS u ON u.id = t.user_id
WHERE @Email IS NULL OR u.email = @Email
ORDER BY t.id DESC;

-- A wallet payment is a NEGATIVE booking/consultation transaction.
-- An eligible cancellation adds ONE positive refund; it never deletes the payment.
-- Cancellation changes status, not the original total. A late cancellation keeps 50%.
-- Workspace/session dates and times are Jordan local time; *_utc fields are UTC.
