-- Read-only: select the development database in SSMS. No passwords or reset tokens are displayed.
USE [NexusWorkspace_TestData];
GO
SELECT DB_NAME() AS database_name, @@SERVERNAME AS server_name;
SELECT id, name, email, role, status, city FROM dbo.users ORDER BY role, name;
SELECT id, name, city, status, instant_approval FROM dbo.spaces ORDER BY id;
SELECT id, user_id, space_id, booking_date, status, payment_status, total_fee FROM dbo.bookings ORDER BY id;
SELECT id, user_id, expert_id, topic, session_date, status, payment_status FROM dbo.consultations ORDER BY id;
SELECT user_id, SUM(amount) AS wallet_balance_jod FROM dbo.wallet_transactions GROUP BY user_id;
SELECT invoice_number, total, status FROM dbo.company_invoices ORDER BY id;
