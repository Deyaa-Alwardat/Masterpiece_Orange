-- NEXUS main database — read-only location and health check.
-- SSMS: Database Engine > lpc:localhost > Windows Authentication.
-- The application profile "NEXUS Masterpiece Orange" uses this database.
-- Demo and QA databases are intentionally separate. This script does not modify any data.
USE [NexusWorkspaceCodeFirstDb];
GO
SET NOCOUNT ON;
SELECT DB_NAME() AS [Main database], SERVERPROPERTY('ServerName') AS [SQL Server];
SELECT COUNT(*) AS [Applied migrations], MAX(MigrationId) AS [Latest migration] FROM dbo.__EFMigrationsHistory;
SELECT name AS [Table] FROM sys.tables
WHERE schema_id = SCHEMA_ID(N'dbo')
  AND name IN (N'users',N'spaces',N'experts',N'bookings',N'consultations',N'company_invoices',N'company_venue_requests',N'company_venue_offers',N'points_ledger',N'coupons',N'support_tickets')
ORDER BY name;