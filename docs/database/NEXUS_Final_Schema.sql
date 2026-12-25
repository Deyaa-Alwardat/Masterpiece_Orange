-- NEXUS final database schema for Microsoft SQL Server
-- Generated from the 40 EF Core migrations. Contains no live accounts or
-- business records. Migrations may add built-in lookup/configuration rows.
-- Each generated idempotent operation has a deferred SQL compilation scope.
-- In SQL Server Management Studio, create an empty user database, select it
-- in the database dropdown, open this file and execute it.
-- Default application database: NexusWorkspaceCodeFirstDb.
-- To use another database name, configure ConnectionStrings:NexusDatabase.
SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;
IF DB_ID() <= 4
BEGIN
    RAISERROR('Choose a user database, not a SQL Server system database, before running this script.',16,1);
    SET NOEXEC ON;
END;
GO

IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'202611210001_InitialUsersAndSpaces'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [users] (
        [id] int NOT NULL IDENTITY,
        [name] nvarchar(100) NOT NULL,
        [email] nvarchar(150) NOT NULL,
        [password_hash] varchar(255) NOT NULL,
        [role] nvarchar(20) NOT NULL DEFAULT N''user'',
        [status] nvarchar(20) NOT NULL DEFAULT N''active'',
        [phone] nvarchar(30) NULL,
        [city] nvarchar(60) NULL,
        [bio] nvarchar(500) NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_users] PRIMARY KEY ([id]),
        CONSTRAINT [CK_users_role] CHECK ([role] IN (''user'', ''expert'', ''owner'', ''company'', ''admin'')),
        CONSTRAINT [CK_users_status] CHECK ([status] IN (''active'', ''pending'', ''suspended''))
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'202611210001_InitialUsersAndSpaces'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [spaces] (
        [id] int NOT NULL IDENTITY,
        [owner_id] int NOT NULL,
        [name] nvarchar(120) NOT NULL,
        [area] nvarchar(80) NOT NULL,
        [city] nvarchar(60) NOT NULL,
        [daily_price] decimal(8,2) NOT NULL,
        [hourly_price] decimal(8,2) NOT NULL,
        [address] nvarchar(200) NULL,
        [opening_hours] nvarchar(80) NULL,
        [instant_approval] bit NOT NULL DEFAULT CAST(0 AS bit),
        [rating_avg] decimal(3,2) NULL,
        [description] nvarchar(500) NULL,
        [status] nvarchar(20) NOT NULL DEFAULT N''pending'',
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_spaces] PRIMARY KEY ([id]),
        CONSTRAINT [CK_spaces_daily_price_rule] CHECK ([daily_price] >= 0),
        CONSTRAINT [CK_spaces_hourly_price_rule] CHECK ([hourly_price] >= 0),
        CONSTRAINT [CK_spaces_status] CHECK ([status] IN (''pending'', ''active'', ''paused'', ''rejected'')),
        CONSTRAINT [FK_spaces_owner_id] FOREIGN KEY ([owner_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'202611210001_InitialUsersAndSpaces'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UQ_users_email] ON [users] ([email]) WHERE [email] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'202611210001_InitialUsersAndSpaces'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_spaces_owner_id] ON [spaces] ([owner_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'202611210001_InitialUsersAndSpaces'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_spaces_status] ON [spaces] ([status]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'202611210001_InitialUsersAndSpaces'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''202611210001_InitialUsersAndSpaces'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [users] DROP CONSTRAINT [CK_users_role];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [users] DROP CONSTRAINT [CK_users_status];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    DROP INDEX [IX_spaces_status] ON [spaces];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [spaces] DROP CONSTRAINT [CK_spaces_daily_price_rule];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [spaces] DROP CONSTRAINT [CK_spaces_hourly_price_rule];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [spaces] DROP CONSTRAINT [CK_spaces_status];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [users] ADD [company_id] int NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [amenities] (
        [id] int NOT NULL IDENTITY,
        [code] varchar(30) NOT NULL,
        [label] nvarchar(60) NOT NULL,
        CONSTRAINT [PK_amenities] PRIMARY KEY ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [audit_log] (
        [id] int NOT NULL IDENTITY,
        [actor_id] int NULL,
        [action] nvarchar(80) NOT NULL,
        [detail] nvarchar(300) NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_audit_log] PRIMARY KEY ([id]),
        CONSTRAINT [FK_audit_log_actor_id] FOREIGN KEY ([actor_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [companies] (
        [id] int NOT NULL IDENTITY,
        [name] nvarchar(120) NOT NULL,
        [contact_email] varchar(150) NULL,
        [industry] nvarchar(60) NULL,
        [size_range] nvarchar(20) NULL,
        [city] nvarchar(60) NULL,
        [tax_id] varchar(30) NULL,
        [website] varchar(150) NULL,
        [monthly_budget] decimal(10,2) NOT NULL DEFAULT 0.0,
        [status] nvarchar(20) NOT NULL DEFAULT N''pending'',
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_companies] PRIMARY KEY ([id]),
        CONSTRAINT [CK_companies_monthly_budget_rule] CHECK (monthly_budget >= 0),
        CONSTRAINT [CK_companies_status] CHECK (status IN (''pending'', ''approved'', ''suspended''))
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [experts] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [home_space_id] int NULL,
        [title] nvarchar(100) NOT NULL,
        [bio] nvarchar(1000) NULL,
        [hourly_rate] decimal(8,2) NOT NULL,
        [rating_avg] decimal(3,2) NULL,
        [sessions_count] int NOT NULL DEFAULT 0,
        [status] nvarchar(20) NOT NULL DEFAULT N''pending'',
        CONSTRAINT [PK_experts] PRIMARY KEY ([id]),
        CONSTRAINT [CK_experts_hourly_rate_rule] CHECK (hourly_rate >= 0),
        CONSTRAINT [CK_experts_status] CHECK (status IN (''pending'', ''approved'', ''suspended'')),
        CONSTRAINT [FK_experts_home_space_id] FOREIGN KEY ([home_space_id]) REFERENCES [spaces] ([id]),
        CONSTRAINT [FK_experts_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [favorite_spaces] (
        [user_id] int NOT NULL,
        [space_id] int NOT NULL,
        [saved_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_favorite_spaces] PRIMARY KEY ([user_id], [space_id]),
        CONSTRAINT [FK_favorite_spaces_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_favorite_spaces_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [offers] (
        [id] int NOT NULL IDENTITY,
        [space_id] int NULL,
        [code] varchar(30) NULL,
        [title] nvarchar(100) NOT NULL,
        [description] nvarchar(300) NULL,
        [audience] nvarchar(10) NOT NULL DEFAULT N''public'',
        [discount_type] nvarchar(10) NOT NULL,
        [discount_value] decimal(8,2) NOT NULL,
        [max_discount] decimal(8,2) NOT NULL DEFAULT 0.0,
        [min_spend] decimal(8,2) NOT NULL DEFAULT 0.0,
        [applies_to] nvarchar(15) NOT NULL DEFAULT N''any'',
        [provider_type] nvarchar(10) NOT NULL DEFAULT N''nexus'',
        [points_cost] int NULL,
        [per_user_limit] int NOT NULL DEFAULT 1,
        [total_limit] int NOT NULL DEFAULT 0,
        [min_completed_bookings] int NOT NULL DEFAULT 0,
        [is_active] bit NOT NULL DEFAULT CAST(1 AS bit),
        [expires_at] date NULL,
        CONSTRAINT [PK_offers] PRIMARY KEY ([id]),
        CONSTRAINT [CK_offers_applies_to] CHECK (applies_to IN (''space'', ''consultation'', ''any'')),
        CONSTRAINT [CK_offers_audience] CHECK (audience IN (''public'', ''member'', ''reward'')),
        CONSTRAINT [CK_offers_discount_type] CHECK (discount_type IN (''percent'', ''fixed'')),
        CONSTRAINT [CK_offers_discount_value_rule] CHECK (discount_value > 0),
        CONSTRAINT [CK_offers_provider_type] CHECK (provider_type IN (''nexus'', ''owner'')),
        CONSTRAINT [FK_offers_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [payouts] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [amount] decimal(10,2) NOT NULL,
        [method] nvarchar(60) NOT NULL,
        [status] nvarchar(10) NOT NULL DEFAULT N''requested'',
        [note] nvarchar(200) NULL,
        [requested_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [resolved_at] datetime2 NULL,
        CONSTRAINT [PK_payouts] PRIMARY KEY ([id]),
        CONSTRAINT [CK_payouts_amount_rule] CHECK (amount > 0),
        CONSTRAINT [CK_payouts_status] CHECK (status IN (''requested'', ''approved'', ''paid'', ''rejected'')),
        CONSTRAINT [FK_payouts_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [services] (
        [id] int NOT NULL IDENTITY,
        [code] varchar(30) NOT NULL,
        [name] nvarchar(60) NOT NULL,
        [kind] nvarchar(15) NOT NULL DEFAULT N''addon'',
        CONSTRAINT [PK_services] PRIMARY KEY ([id]),
        CONSTRAINT [CK_services_kind] CHECK (kind IN (''addon'', ''desk_service''))
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [settings] (
        [name] varchar(50) NOT NULL,
        [value] nvarchar(200) NOT NULL,
        [updated_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_settings] PRIMARY KEY ([name])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [skills] (
        [id] int NOT NULL IDENTITY,
        [name] nvarchar(60) NOT NULL,
        CONSTRAINT [PK_skills] PRIMARY KEY ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [support_tickets] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [category] nvarchar(30) NOT NULL,
        [subject] nvarchar(150) NOT NULL,
        [message] nvarchar(2000) NOT NULL,
        [status] nvarchar(10) NOT NULL DEFAULT N''open'',
        [reply] nvarchar(2000) NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_support_tickets] PRIMARY KEY ([id]),
        CONSTRAINT [CK_support_tickets_status] CHECK (status IN (''open'', ''answered'', ''closed'')),
        CONSTRAINT [FK_support_tickets_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [threads] (
        [id] int NOT NULL IDENTITY,
        [space_id] int NULL,
        [subject] nvarchar(150) NOT NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_threads] PRIMARY KEY ([id]),
        CONSTRAINT [FK_threads_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [units] (
        [id] int NOT NULL IDENTITY,
        [space_id] int NOT NULL,
        [code] varchar(10) NOT NULL,
        [unit_type] nvarchar(10) NOT NULL DEFAULT N''desk'',
        [name] nvarchar(60) NULL,
        [zone] nvarchar(10) NULL,
        [capacity] int NOT NULL DEFAULT 1,
        [daily_price] decimal(8,2) NULL,
        [hourly_price] decimal(8,2) NULL,
        [is_blocked] bit NOT NULL DEFAULT CAST(0 AS bit),
        CONSTRAINT [PK_units] PRIMARY KEY ([id]),
        CONSTRAINT [CK_units_capacity_rule] CHECK (capacity >= 1),
        CONSTRAINT [CK_units_unit_type] CHECK (unit_type IN (''desk'', ''private'', ''team'')),
        CONSTRAINT [CK_units_zone] CHECK (zone IN (''quiet'', ''social'')),
        CONSTRAINT [FK_units_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [user_preferences] (
        [user_id] int NOT NULL,
        [email_notifications] bit NOT NULL DEFAULT CAST(1 AS bit),
        [push_notifications] bit NOT NULL DEFAULT CAST(0 AS bit),
        [booking_alerts] bit NOT NULL DEFAULT CAST(1 AS bit),
        [marketing_emails] bit NOT NULL DEFAULT CAST(0 AS bit),
        [time_zone] varchar(40) NOT NULL DEFAULT ''Asia/Amman'',
        CONSTRAINT [PK_user_preferences] PRIMARY KEY ([user_id]),
        CONSTRAINT [FK_user_preferences_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [space_amenities] (
        [space_id] int NOT NULL,
        [amenity_id] int NOT NULL,
        CONSTRAINT [PK_space_amenities] PRIMARY KEY ([space_id], [amenity_id]),
        CONSTRAINT [FK_space_amenities_amenity_id] FOREIGN KEY ([amenity_id]) REFERENCES [amenities] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_space_amenities_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [company_members] (
        [id] int NOT NULL IDENTITY,
        [company_id] int NOT NULL,
        [user_id] int NULL,
        [name] nvarchar(100) NOT NULL,
        [email] varchar(150) NOT NULL,
        [job_title] nvarchar(80) NULL,
        [is_admin] bit NOT NULL DEFAULT CAST(0 AS bit),
        CONSTRAINT [PK_company_members] PRIMARY KEY ([id]),
        CONSTRAINT [FK_company_members_company_id] FOREIGN KEY ([company_id]) REFERENCES [companies] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_company_members_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [meetings] (
        [id] int NOT NULL IDENTITY,
        [company_id] int NOT NULL,
        [created_by] int NOT NULL,
        [title] nvarchar(90) NOT NULL,
        [meeting_date] date NOT NULL,
        [meeting_time] time NOT NULL,
        [duration_minutes] int NOT NULL DEFAULT 30,
        [agenda] nvarchar(300) NULL,
        [status] nvarchar(10) NOT NULL DEFAULT N''scheduled'',
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_meetings] PRIMARY KEY ([id]),
        CONSTRAINT [CK_meetings_duration_minutes_rule] CHECK (duration_minutes > 0),
        CONSTRAINT [CK_meetings_status] CHECK (status IN (''scheduled'', ''cancelled'', ''done'')),
        CONSTRAINT [FK_meetings_company_id] FOREIGN KEY ([company_id]) REFERENCES [companies] ([id]),
        CONSTRAINT [FK_meetings_created_by] FOREIGN KEY ([created_by]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [approval_requests] (
        [id] int NOT NULL IDENTITY,
        [submitted_by] int NOT NULL,
        [decided_by] int NULL,
        [space_id] int NULL,
        [expert_id] int NULL,
        [company_id] int NULL,
        [kind] nvarchar(15) NOT NULL,
        [doc_type] nvarchar(60) NULL,
        [status] nvarchar(10) NOT NULL DEFAULT N''pending'',
        [note] nvarchar(300) NULL,
        [submitted_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [decided_at] datetime2 NULL,
        CONSTRAINT [PK_approval_requests] PRIMARY KEY ([id]),
        CONSTRAINT [CK_approval_requests_kind] CHECK (kind IN (''space'', ''expert'', ''company'', ''verification'')),
        CONSTRAINT [CK_approval_requests_one_target] CHECK ((CASE WHEN space_id IS NULL THEN 0 ELSE 1 END + CASE WHEN expert_id IS NULL THEN 0 ELSE 1 END + CASE WHEN company_id IS NULL THEN 0 ELSE 1 END) <= 1),
        CONSTRAINT [CK_approval_requests_status] CHECK (status IN (''pending'', ''approved'', ''rejected'')),
        CONSTRAINT [FK_approval_requests_company_id] FOREIGN KEY ([company_id]) REFERENCES [companies] ([id]),
        CONSTRAINT [FK_approval_requests_decided_by] FOREIGN KEY ([decided_by]) REFERENCES [users] ([id]),
        CONSTRAINT [FK_approval_requests_expert_id] FOREIGN KEY ([expert_id]) REFERENCES [experts] ([id]),
        CONSTRAINT [FK_approval_requests_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id]),
        CONSTRAINT [FK_approval_requests_submitted_by] FOREIGN KEY ([submitted_by]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [expert_availability] (
        [id] int NOT NULL IDENTITY,
        [expert_id] int NOT NULL,
        [space_id] int NULL,
        [weekday] tinyint NOT NULL,
        [start_time] time NOT NULL,
        [end_time] time NOT NULL,
        [mode] nvarchar(10) NOT NULL DEFAULT N''space'',
        CONSTRAINT [PK_expert_availability] PRIMARY KEY ([id]),
        CONSTRAINT [CK_expert_availability_end_after_start] CHECK (end_time > start_time),
        CONSTRAINT [CK_expert_availability_mode] CHECK (mode IN (''space'', ''online'')),
        CONSTRAINT [CK_expert_availability_weekday_rule] CHECK (weekday BETWEEN 0 AND 6),
        CONSTRAINT [FK_expert_availability_expert_id] FOREIGN KEY ([expert_id]) REFERENCES [experts] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_expert_availability_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [favorite_experts] (
        [user_id] int NOT NULL,
        [expert_id] int NOT NULL,
        [saved_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_favorite_experts] PRIMARY KEY ([user_id], [expert_id]),
        CONSTRAINT [FK_favorite_experts_expert_id] FOREIGN KEY ([expert_id]) REFERENCES [experts] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_favorite_experts_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [coupons] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [offer_id] int NOT NULL,
        [code] varchar(30) NOT NULL,
        [status] nvarchar(10) NOT NULL DEFAULT N''unused'',
        [expires_at] date NULL,
        [used_at] datetime2 NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_coupons] PRIMARY KEY ([id]),
        CONSTRAINT [CK_coupons_status] CHECK (status IN (''unused'', ''used'', ''expired'', ''void'')),
        CONSTRAINT [FK_coupons_offer_id] FOREIGN KEY ([offer_id]) REFERENCES [offers] ([id]),
        CONSTRAINT [FK_coupons_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [space_services] (
        [space_id] int NOT NULL,
        [service_id] int NOT NULL,
        [price] decimal(6,2) NOT NULL DEFAULT 0.0,
        CONSTRAINT [PK_space_services] PRIMARY KEY ([space_id], [service_id]),
        CONSTRAINT [CK_space_services_price_rule] CHECK (price >= 0),
        CONSTRAINT [FK_space_services_service_id] FOREIGN KEY ([service_id]) REFERENCES [services] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_space_services_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [expert_skills] (
        [expert_id] int NOT NULL,
        [skill_id] int NOT NULL,
        CONSTRAINT [PK_expert_skills] PRIMARY KEY ([expert_id], [skill_id]),
        CONSTRAINT [FK_expert_skills_expert_id] FOREIGN KEY ([expert_id]) REFERENCES [experts] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_expert_skills_skill_id] FOREIGN KEY ([skill_id]) REFERENCES [skills] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [messages] (
        [id] int NOT NULL IDENTITY,
        [thread_id] int NOT NULL,
        [sender_id] int NOT NULL,
        [body] nvarchar(2000) NOT NULL,
        [sent_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_messages] PRIMARY KEY ([id]),
        CONSTRAINT [FK_messages_sender_id] FOREIGN KEY ([sender_id]) REFERENCES [users] ([id]),
        CONSTRAINT [FK_messages_thread_id] FOREIGN KEY ([thread_id]) REFERENCES [threads] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [thread_participants] (
        [thread_id] int NOT NULL,
        [user_id] int NOT NULL,
        [last_read_at] datetime2 NULL,
        CONSTRAINT [PK_thread_participants] PRIMARY KEY ([thread_id], [user_id]),
        CONSTRAINT [FK_thread_participants_thread_id] FOREIGN KEY ([thread_id]) REFERENCES [threads] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_thread_participants_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [meeting_attendees] (
        [meeting_id] int NOT NULL,
        [email] varchar(150) NOT NULL,
        CONSTRAINT [PK_meeting_attendees] PRIMARY KEY ([meeting_id], [email]),
        CONSTRAINT [FK_meeting_attendees_meeting_id] FOREIGN KEY ([meeting_id]) REFERENCES [meetings] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [approval_documents] (
        [id] int NOT NULL IDENTITY,
        [approval_id] int NOT NULL,
        [file_name] nvarchar(80) NOT NULL,
        [mime_type] varchar(60) NULL,
        [size_bytes] int NULL,
        [storage_url] varchar(300) NULL,
        CONSTRAINT [PK_approval_documents] PRIMARY KEY ([id]),
        CONSTRAINT [FK_approval_documents_approval_id] FOREIGN KEY ([approval_id]) REFERENCES [approval_requests] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [bookings] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [company_id] int NULL,
        [booked_by] nvarchar(100) NULL,
        [payer] nvarchar(10) NOT NULL DEFAULT N''user'',
        [coupon_id] int NULL,
        [discount_amount] decimal(10,2) NOT NULL DEFAULT 0.0,
        [space_id] int NOT NULL,
        [booking_date] date NOT NULL,
        [duration_type] nvarchar(10) NOT NULL DEFAULT N''daily'',
        [start_time] time NULL,
        [end_time] time NULL,
        [people] int NULL,
        [status] nvarchar(15) NOT NULL DEFAULT N''pending'',
        [base_fee] decimal(10,2) NOT NULL,
        [service_fee] decimal(10,2) NOT NULL,
        [addons_fee] decimal(10,2) NOT NULL DEFAULT 0.0,
        [total_fee] decimal(10,2) NOT NULL,
        [owner_commission] decimal(10,2) NOT NULL DEFAULT 0.0,
        [payment_status] nvarchar(10) NOT NULL DEFAULT N''unpaid'',
        [payment_method] nvarchar(10) NULL,
        [cancel_penalty] decimal(10,2) NOT NULL DEFAULT 0.0,
        [approved_at] datetime2 NULL,
        [pay_by] datetime2 NULL,
        [paid_at] datetime2 NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_bookings] PRIMARY KEY ([id]),
        CONSTRAINT [CK_bookings_addons_fee_rule] CHECK (addons_fee >= 0),
        CONSTRAINT [CK_bookings_base_fee_rule] CHECK (base_fee >= 0),
        CONSTRAINT [CK_bookings_company_bills_by_invoice] CHECK (company_id IS NULL OR payment_method IS NULL OR payment_method = ''invoice''),
        CONSTRAINT [CK_bookings_discount_amount_rule] CHECK (discount_amount >= 0),
        CONSTRAINT [CK_bookings_duration_type] CHECK (duration_type IN (''daily'', ''hourly'')),
        CONSTRAINT [CK_bookings_end_after_start] CHECK (end_time IS NULL OR end_time > start_time),
        CONSTRAINT [CK_bookings_payer] CHECK (payer IN (''user'', ''company'')),
        CONSTRAINT [CK_bookings_payment_method] CHECK (payment_method IN (''wallet'', ''invoice'')),
        CONSTRAINT [CK_bookings_payment_status] CHECK (payment_status IN (''unpaid'', ''paid'', ''invoiced'', ''refunded'')),
        CONSTRAINT [CK_bookings_service_fee_rule] CHECK (service_fee >= 0),
        CONSTRAINT [CK_bookings_status] CHECK (status IN (''pending'', ''approved'', ''confirmed'', ''completed'', ''cancelled'')),
        CONSTRAINT [CK_bookings_total_fee_rule] CHECK (total_fee >= 0),
        CONSTRAINT [FK_bookings_company_id] FOREIGN KEY ([company_id]) REFERENCES [companies] ([id]),
        CONSTRAINT [FK_bookings_coupon_id] FOREIGN KEY ([coupon_id]) REFERENCES [coupons] ([id]),
        CONSTRAINT [FK_bookings_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id]),
        CONSTRAINT [FK_bookings_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [consultations] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [company_id] int NULL,
        [booked_by] nvarchar(100) NULL,
        [payer] nvarchar(10) NOT NULL DEFAULT N''user'',
        [coupon_id] int NULL,
        [discount_amount] decimal(10,2) NOT NULL DEFAULT 0.0,
        [expert_id] int NOT NULL,
        [space_id] int NULL,
        [session_date] date NOT NULL,
        [session_time] time NOT NULL,
        [mode] nvarchar(10) NOT NULL DEFAULT N''online'',
        [topic] nvarchar(300) NOT NULL,
        [status] nvarchar(15) NOT NULL DEFAULT N''requested'',
        [base_fee] decimal(10,2) NOT NULL,
        [service_fee] decimal(10,2) NOT NULL DEFAULT 0.0,
        [expert_commission] decimal(10,2) NOT NULL DEFAULT 0.0,
        [total_fee] decimal(10,2) NOT NULL,
        [payment_status] nvarchar(10) NOT NULL DEFAULT N''unpaid'',
        [payment_method] nvarchar(10) NULL,
        [approved_at] datetime2 NULL,
        [pay_by] datetime2 NULL,
        [paid_at] datetime2 NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_consultations] PRIMARY KEY ([id]),
        CONSTRAINT [CK_consultations_base_fee_rule] CHECK (base_fee >= 0),
        CONSTRAINT [CK_consultations_company_bills_by_invoice] CHECK (company_id IS NULL OR payment_method IS NULL OR payment_method = ''invoice''),
        CONSTRAINT [CK_consultations_discount_amount_rule] CHECK (discount_amount >= 0),
        CONSTRAINT [CK_consultations_mode] CHECK (mode IN (''space'', ''online'')),
        CONSTRAINT [CK_consultations_payer] CHECK (payer IN (''user'', ''company'')),
        CONSTRAINT [CK_consultations_payment_method] CHECK (payment_method IN (''wallet'', ''invoice'')),
        CONSTRAINT [CK_consultations_payment_status] CHECK (payment_status IN (''unpaid'', ''paid'', ''invoiced'', ''refunded'')),
        CONSTRAINT [CK_consultations_status] CHECK (status IN (''requested'', ''approved'', ''confirmed'', ''completed'', ''declined'', ''cancelled'')),
        CONSTRAINT [CK_consultations_total_fee_rule] CHECK (total_fee >= 0),
        CONSTRAINT [FK_consultations_company_id] FOREIGN KEY ([company_id]) REFERENCES [companies] ([id]),
        CONSTRAINT [FK_consultations_coupon_id] FOREIGN KEY ([coupon_id]) REFERENCES [coupons] ([id]),
        CONSTRAINT [FK_consultations_expert_id] FOREIGN KEY ([expert_id]) REFERENCES [experts] ([id]),
        CONSTRAINT [FK_consultations_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id]),
        CONSTRAINT [FK_consultations_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [booking_services] (
        [booking_id] int NOT NULL,
        [service_id] int NOT NULL,
        [price] decimal(6,2) NOT NULL DEFAULT 0.0,
        CONSTRAINT [PK_booking_services] PRIMARY KEY ([booking_id], [service_id]),
        CONSTRAINT [FK_booking_services_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_booking_services_service_id] FOREIGN KEY ([service_id]) REFERENCES [services] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [booking_units] (
        [booking_id] int NOT NULL,
        [unit_id] int NOT NULL,
        CONSTRAINT [PK_booking_units] PRIMARY KEY ([booking_id], [unit_id]),
        CONSTRAINT [FK_booking_units_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_booking_units_unit_id] FOREIGN KEY ([unit_id]) REFERENCES [units] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [service_requests] (
        [id] int NOT NULL IDENTITY,
        [booking_id] int NOT NULL,
        [unit_id] int NOT NULL,
        [service_id] int NOT NULL,
        [note] nvarchar(300) NULL,
        [status] nvarchar(10) NOT NULL DEFAULT N''open'',
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_service_requests] PRIMARY KEY ([id]),
        CONSTRAINT [CK_service_requests_status] CHECK (status IN (''open'', ''progress'', ''done'')),
        CONSTRAINT [FK_service_requests_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]),
        CONSTRAINT [FK_service_requests_service_id] FOREIGN KEY ([service_id]) REFERENCES [services] ([id]),
        CONSTRAINT [FK_service_requests_unit_id] FOREIGN KEY ([unit_id]) REFERENCES [units] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [notifications] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [booking_id] int NULL,
        [consultation_id] int NULL,
        [type] nvarchar(15) NOT NULL,
        [title] nvarchar(120) NOT NULL,
        [body] nvarchar(400) NOT NULL,
        [href] varchar(200) NULL,
        [is_read] bit NOT NULL DEFAULT CAST(0 AS bit),
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_notifications] PRIMARY KEY ([id]),
        CONSTRAINT [CK_notifications_type] CHECK (type IN (''request'', ''approved'', ''declined'', ''paid'', ''cancelled'', ''expired'')),
        CONSTRAINT [FK_notifications_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]),
        CONSTRAINT [FK_notifications_consultation_id] FOREIGN KEY ([consultation_id]) REFERENCES [consultations] ([id]),
        CONSTRAINT [FK_notifications_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [points_ledger] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [booking_id] int NULL,
        [consultation_id] int NULL,
        [offer_id] int NULL,
        [points] int NOT NULL,
        [reason] nvarchar(10) NOT NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_points_ledger] PRIMARY KEY ([id]),
        CONSTRAINT [CK_points_ledger_reason] CHECK (reason IN (''earn'', ''redeem'', ''expire'', ''adjust'')),
        CONSTRAINT [FK_points_ledger_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]),
        CONSTRAINT [FK_points_ledger_consultation_id] FOREIGN KEY ([consultation_id]) REFERENCES [consultations] ([id]),
        CONSTRAINT [FK_points_ledger_offer_id] FOREIGN KEY ([offer_id]) REFERENCES [offers] ([id]),
        CONSTRAINT [FK_points_ledger_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [reviews] (
        [id] int NOT NULL IDENTITY,
        [author_id] int NOT NULL,
        [booking_id] int NULL,
        [consultation_id] int NULL,
        [rating] tinyint NOT NULL,
        [tags] nvarchar(200) NULL,
        [comment] nvarchar(1000) NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_reviews] PRIMARY KEY ([id]),
        CONSTRAINT [CK_reviews_one_target] CHECK ((booking_id IS NULL AND consultation_id IS NOT NULL) OR (booking_id IS NOT NULL AND consultation_id IS NULL)),
        CONSTRAINT [CK_reviews_rating_rule] CHECK (rating BETWEEN 1 AND 5),
        CONSTRAINT [FK_reviews_author_id] FOREIGN KEY ([author_id]) REFERENCES [users] ([id]),
        CONSTRAINT [FK_reviews_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]),
        CONSTRAINT [FK_reviews_consultation_id] FOREIGN KEY ([consultation_id]) REFERENCES [consultations] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [wallet_transactions] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [booking_id] int NULL,
        [consultation_id] int NULL,
        [type] nvarchar(15) NOT NULL,
        [amount] decimal(10,2) NOT NULL,
        [method] nvarchar(10) NULL,
        [description] nvarchar(200) NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_wallet_transactions] PRIMARY KEY NONCLUSTERED ([id]),
        CONSTRAINT [CK_wallet_transactions_method] CHECK (method IN (''wallet'', ''transfer'', ''card'')),
        CONSTRAINT [CK_wallet_transactions_type] CHECK (type IN (''topup'', ''booking'', ''consultation'', ''refund'', ''payout'', ''adjustment'')),
        CONSTRAINT [FK_wallet_transactions_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]),
        CONSTRAINT [FK_wallet_transactions_consultation_id] FOREIGN KEY ([consultation_id]) REFERENCES [consultations] ([id]),
        CONSTRAINT [FK_wallet_transactions_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_users_company_id] ON [users] ([company_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [users] ADD CONSTRAINT [CK_users_role] CHECK (role IN (''''user'''', ''''expert'''', ''''owner'''', ''''company'''', ''''admin''''))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [users] ADD CONSTRAINT [CK_users_status] CHECK (status IN (''''active'''', ''''pending'''', ''''suspended''''))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [spaces] ADD CONSTRAINT [CK_spaces_daily_price_rule] CHECK (daily_price >= 0)'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [spaces] ADD CONSTRAINT [CK_spaces_hourly_price_rule] CHECK (hourly_price >= 0)'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [spaces] ADD CONSTRAINT [CK_spaces_status] CHECK (status IN (''''pending'''', ''''active'''', ''''paused'''', ''''rejected''''))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [UQ_amenities_code] ON [amenities] ([code]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_approval_documents_approval_id] ON [approval_documents] ([approval_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_approval_requests_company_id] ON [approval_requests] ([company_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_approval_requests_decided_by] ON [approval_requests] ([decided_by]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_approval_requests_expert_id] ON [approval_requests] ([expert_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_approval_requests_space_id] ON [approval_requests] ([space_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_approval_requests_submitted_by] ON [approval_requests] ([submitted_by]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_approval_status] ON [approval_requests] ([status], [submitted_at]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_audit_log_actor_id] ON [audit_log] ([actor_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_booking_services_service_id] ON [booking_services] ([service_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_booking_units_unit_id] ON [booking_units] ([unit_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_bookings_company_id] ON [bookings] ([company_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_bookings_coupon_id] ON [bookings] ([coupon_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE INDEX [IX_bookings_payby] ON [bookings] ([pay_by]) WHERE [status] = ''''approved'''''');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_bookings_space_date] ON [bookings] ([space_id], [booking_date]) INCLUDE ([status]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_bookings_user_status] ON [bookings] ([user_id], [status]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UQ_companies_tax_id] ON [companies] ([tax_id]) WHERE [tax_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_company_members_user_id] ON [company_members] ([user_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [UQ_company_members_company_id_email] ON [company_members] ([company_id], [email]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_consultations_company_id] ON [consultations] ([company_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_consultations_coupon_id] ON [consultations] ([coupon_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_consultations_expert_date] ON [consultations] ([expert_id], [session_date]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_consultations_space_id] ON [consultations] ([space_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_consultations_user_id] ON [consultations] ([user_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UX_consultations_expert_slot] ON [consultations] ([expert_id], [session_date], [session_time]) WHERE [status] IN (''''requested'''', ''''approved'''', ''''confirmed'''', ''''completed'''')'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_coupons_offer_id] ON [coupons] ([offer_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_coupons_user_id] ON [coupons] ([user_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [UQ_coupons_code] ON [coupons] ([code]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_expert_availability_expert_id] ON [expert_availability] ([expert_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_expert_availability_space_id] ON [expert_availability] ([space_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_expert_skills_skill_id] ON [expert_skills] ([skill_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_experts_home_space_id] ON [experts] ([home_space_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [UQ_experts_user_id] ON [experts] ([user_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_favorite_experts_expert_id] ON [favorite_experts] ([expert_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_favorite_spaces_space_id] ON [favorite_spaces] ([space_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_meetings_company_id] ON [meetings] ([company_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_meetings_created_by] ON [meetings] ([created_by]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_messages_sender_id] ON [messages] ([sender_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_messages_thread_id] ON [messages] ([thread_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_notifications_booking_id] ON [notifications] ([booking_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_notifications_consultation_id] ON [notifications] ([consultation_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_notifications_user_id] ON [notifications] ([user_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_offers_space_id] ON [offers] ([space_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UQ_offers_code] ON [offers] ([code]) WHERE [code] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_payouts_user_id] ON [payouts] ([user_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_points_ledger_booking_id] ON [points_ledger] ([booking_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_points_ledger_consultation_id] ON [points_ledger] ([consultation_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_points_ledger_offer_id] ON [points_ledger] ([offer_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_points_user] ON [points_ledger] ([user_id], [created_at]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_reviews_author_id] ON [reviews] ([author_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UQ_reviews_booking_id] ON [reviews] ([booking_id]) WHERE [booking_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UQ_reviews_consultation_id] ON [reviews] ([consultation_id]) WHERE [consultation_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_service_requests_booking_id] ON [service_requests] ([booking_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_service_requests_service_id] ON [service_requests] ([service_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_service_requests_unit_id] ON [service_requests] ([unit_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [UQ_services_code] ON [services] ([code]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [UQ_skills_name] ON [skills] ([name]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_space_amenities_amenity_id] ON [space_amenities] ([amenity_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_space_services_service_id] ON [space_services] ([service_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_support_tickets_user_id] ON [support_tickets] ([user_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_thread_participants_user_id] ON [thread_participants] ([user_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_threads_space_id] ON [threads] ([space_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [UQ_units_space_id_code] ON [units] ([space_id], [code]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE CLUSTERED INDEX [CIX_wallet_transactions] ON [wallet_transactions] ([user_id], [created_at]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_wallet_transactions_booking_id] ON [wallet_transactions] ([booking_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_wallet_transactions_consultation_id] ON [wallet_transactions] ([consultation_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [users] ADD CONSTRAINT [FK_users_company_id] FOREIGN KEY ([company_id]) REFERENCES [companies] ([id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121182828_ExpandNexusSchema'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261121182828_ExpandNexusSchema'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [ai_queries] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [purpose] nvarchar(30) NOT NULL,
        [prompt] nvarchar(2000) NOT NULL,
        [input_json] nvarchar(max) NULL,
        [provider] varchar(60) NULL,
        [model] varchar(80) NULL,
        [status] nvarchar(12) NOT NULL DEFAULT N''queued'',
        [error] nvarchar(500) NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [completed_at] datetime2 NULL,
        CONSTRAINT [PK_ai_queries] PRIMARY KEY ([id]),
        CONSTRAINT [CK_ai_queries_status] CHECK ([status] IN (''queued'', ''running'', ''completed'', ''failed'')),
        CONSTRAINT [FK_ai_queries_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [company_invoices] (
        [id] int NOT NULL IDENTITY,
        [company_id] int NOT NULL,
        [invoice_number] varchar(30) NOT NULL,
        [period_start] date NOT NULL,
        [period_end] date NOT NULL,
        [currency] varchar(3) NOT NULL DEFAULT ''JOD'',
        [total] decimal(10,2) NOT NULL,
        [status] nvarchar(10) NOT NULL DEFAULT N''draft'',
        [issued_at] datetime2 NULL,
        [due_at] datetime2 NULL,
        [paid_at] datetime2 NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_company_invoices] PRIMARY KEY ([id]),
        CONSTRAINT [CK_company_invoices_period] CHECK ([period_end] > [period_start]),
        CONSTRAINT [CK_company_invoices_status] CHECK ([status] IN (''draft'', ''issued'', ''paid'', ''overdue'', ''cancelled'')),
        CONSTRAINT [CK_company_invoices_total] CHECK ([total] >= 0),
        CONSTRAINT [FK_company_invoices_companies_company_id] FOREIGN KEY ([company_id]) REFERENCES [companies] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [subscription_plans] (
        [code] varchar(30) NOT NULL,
        [name] nvarchar(80) NOT NULL,
        [price] decimal(10,2) NOT NULL,
        [currency] varchar(3) NOT NULL DEFAULT ''JOD'',
        [billing_interval] nvarchar(10) NOT NULL DEFAULT N''month'',
        [is_active] bit NOT NULL DEFAULT CAST(1 AS bit),
        [features_json] nvarchar(max) NULL,
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_subscription_plans] PRIMARY KEY ([code]),
        CONSTRAINT [CK_subscription_plans_price] CHECK ([price] >= 0)
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [ai_recommendations] (
        [id] int NOT NULL IDENTITY,
        [query_id] int NOT NULL,
        [space_id] int NULL,
        [expert_id] int NULL,
        [rank] int NOT NULL,
        [score] decimal(5,2) NOT NULL,
        [reason] nvarchar(500) NOT NULL,
        CONSTRAINT [PK_ai_recommendations] PRIMARY KEY ([id]),
        CONSTRAINT [CK_ai_recommendations_one_target] CHECK (([space_id] IS NULL AND [expert_id] IS NOT NULL) OR ([space_id] IS NOT NULL AND [expert_id] IS NULL)),
        CONSTRAINT [CK_ai_recommendations_rank] CHECK ([rank] > 0),
        CONSTRAINT [CK_ai_recommendations_score] CHECK ([score] BETWEEN 0 AND 100),
        CONSTRAINT [FK_ai_recommendations_ai_queries_query_id] FOREIGN KEY ([query_id]) REFERENCES [ai_queries] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ai_recommendations_experts_expert_id] FOREIGN KEY ([expert_id]) REFERENCES [experts] ([id]),
        CONSTRAINT [FK_ai_recommendations_spaces_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [subscriptions] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NULL,
        [company_id] int NULL,
        [plan_code] varchar(30) NOT NULL,
        [status] nvarchar(12) NOT NULL DEFAULT N''pending'',
        [provider] varchar(30) NOT NULL,
        [external_subscription_id] varchar(100) NULL,
        [started_at] datetime2 NOT NULL,
        [period_start] datetime2 NOT NULL,
        [period_end] datetime2 NOT NULL,
        [cancel_at_period_end] bit NOT NULL DEFAULT CAST(0 AS bit),
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [updated_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_subscriptions] PRIMARY KEY ([id]),
        CONSTRAINT [CK_subscriptions_one_owner] CHECK (([user_id] IS NULL AND [company_id] IS NOT NULL) OR ([user_id] IS NOT NULL AND [company_id] IS NULL)),
        CONSTRAINT [CK_subscriptions_period] CHECK ([period_end] > [period_start]),
        CONSTRAINT [CK_subscriptions_status] CHECK ([status] IN (''pending'', ''trial'', ''active'', ''past_due'', ''cancelled'', ''expired'')),
        CONSTRAINT [FK_subscriptions_companies_company_id] FOREIGN KEY ([company_id]) REFERENCES [companies] ([id]),
        CONSTRAINT [FK_subscriptions_subscription_plans_plan_code] FOREIGN KEY ([plan_code]) REFERENCES [subscription_plans] ([code]),
        CONSTRAINT [FK_subscriptions_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [company_invoice_lines] (
        [id] int NOT NULL IDENTITY,
        [invoice_id] int NOT NULL,
        [booking_id] int NULL,
        [consultation_id] int NULL,
        [subscription_id] int NULL,
        [description] nvarchar(200) NOT NULL,
        [amount] decimal(10,2) NOT NULL,
        CONSTRAINT [PK_company_invoice_lines] PRIMARY KEY ([id]),
        CONSTRAINT [CK_company_invoice_lines_amount] CHECK ([amount] >= 0),
        CONSTRAINT [CK_company_invoice_lines_one_target] CHECK ((CASE WHEN [booking_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [consultation_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [subscription_id] IS NULL THEN 0 ELSE 1 END) = 1),
        CONSTRAINT [FK_company_invoice_lines_bookings_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]),
        CONSTRAINT [FK_company_invoice_lines_company_invoices_invoice_id] FOREIGN KEY ([invoice_id]) REFERENCES [company_invoices] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_company_invoice_lines_consultations_consultation_id] FOREIGN KEY ([consultation_id]) REFERENCES [consultations] ([id]),
        CONSTRAINT [FK_company_invoice_lines_subscriptions_subscription_id] FOREIGN KEY ([subscription_id]) REFERENCES [subscriptions] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [payment_attempts] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [booking_id] int NULL,
        [consultation_id] int NULL,
        [invoice_id] int NULL,
        [subscription_id] int NULL,
        [provider] varchar(30) NOT NULL,
        [external_payment_id] varchar(100) NULL,
        [idempotency_key] varchar(64) NOT NULL,
        [amount] decimal(10,2) NOT NULL,
        [currency] varchar(3) NOT NULL DEFAULT ''JOD'',
        [status] nvarchar(10) NOT NULL DEFAULT N''pending'',
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [updated_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [completed_at] datetime2 NULL,
        CONSTRAINT [PK_payment_attempts] PRIMARY KEY ([id]),
        CONSTRAINT [CK_payment_attempts_amount] CHECK ([amount] > 0),
        CONSTRAINT [CK_payment_attempts_one_target] CHECK ((CASE WHEN [booking_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [consultation_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [invoice_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [subscription_id] IS NULL THEN 0 ELSE 1 END) = 1),
        CONSTRAINT [CK_payment_attempts_status] CHECK ([status] IN (''pending'', ''succeeded'', ''failed'', ''cancelled'', ''refunded'')),
        CONSTRAINT [FK_payment_attempts_bookings_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]),
        CONSTRAINT [FK_payment_attempts_company_invoices_invoice_id] FOREIGN KEY ([invoice_id]) REFERENCES [company_invoices] ([id]),
        CONSTRAINT [FK_payment_attempts_consultations_consultation_id] FOREIGN KEY ([consultation_id]) REFERENCES [consultations] ([id]),
        CONSTRAINT [FK_payment_attempts_subscriptions_subscription_id] FOREIGN KEY ([subscription_id]) REFERENCES [subscriptions] ([id]),
        CONSTRAINT [FK_payment_attempts_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_ai_queries_user_id_created_at] ON [ai_queries] ([user_id], [created_at]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_ai_recommendations_expert_id] ON [ai_recommendations] ([expert_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [IX_ai_recommendations_query_id_rank] ON [ai_recommendations] ([query_id], [rank]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_ai_recommendations_space_id] ON [ai_recommendations] ([space_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_company_invoice_lines_booking_id] ON [company_invoice_lines] ([booking_id]) WHERE [booking_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_company_invoice_lines_consultation_id] ON [company_invoice_lines] ([consultation_id]) WHERE [consultation_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_company_invoice_lines_invoice_id] ON [company_invoice_lines] ([invoice_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_company_invoice_lines_subscription_id] ON [company_invoice_lines] ([subscription_id]) WHERE [subscription_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [IX_company_invoices_company_id_period_start] ON [company_invoices] ([company_id], [period_start]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [IX_company_invoices_invoice_number] ON [company_invoices] ([invoice_number]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_payment_attempts_booking_id] ON [payment_attempts] ([booking_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_payment_attempts_consultation_id] ON [payment_attempts] ([consultation_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [IX_payment_attempts_idempotency_key] ON [payment_attempts] ([idempotency_key]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_payment_attempts_invoice_id] ON [payment_attempts] ([invoice_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_payment_attempts_provider_external_payment_id] ON [payment_attempts] ([provider], [external_payment_id]) WHERE [external_payment_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_payment_attempts_subscription_id] ON [payment_attempts] ([subscription_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_payment_attempts_user_id_created_at] ON [payment_attempts] ([user_id], [created_at]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_subscriptions_company_id_status] ON [subscriptions] ([company_id], [status]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_subscriptions_plan_code] ON [subscriptions] ([plan_code]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_subscriptions_provider_external_subscription_id] ON [subscriptions] ([provider], [external_subscription_id]) WHERE [external_subscription_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_subscriptions_user_id_status] ON [subscriptions] ([user_id], [status]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121184324_AddAiPaymentsAndInvoices'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261121184324_AddAiPaymentsAndInvoices'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121185427_AddWalletTopUps'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [wallet_transactions] ADD [wallet_top_up_id] int NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121185427_AddWalletTopUps'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [wallet_top_ups] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [amount] decimal(10,2) NOT NULL,
        [method] nvarchar(10) NOT NULL DEFAULT N''transfer'',
        [reference] varchar(100) NOT NULL,
        [status] nvarchar(10) NOT NULL DEFAULT N''requested'',
        [resolved_by] int NULL,
        [requested_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [resolved_at] datetime2 NULL,
        CONSTRAINT [PK_wallet_top_ups] PRIMARY KEY ([id]),
        CONSTRAINT [CK_wallet_top_ups_amount] CHECK ([amount] > 0),
        CONSTRAINT [CK_wallet_top_ups_method] CHECK ([method] = ''transfer''),
        CONSTRAINT [CK_wallet_top_ups_status] CHECK ([status] IN (''requested'', ''approved'', ''rejected'')),
        CONSTRAINT [FK_wallet_top_ups_users_resolved_by] FOREIGN KEY ([resolved_by]) REFERENCES [users] ([id]),
        CONSTRAINT [FK_wallet_top_ups_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121185427_AddWalletTopUps'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_wallet_transactions_wallet_top_up_id] ON [wallet_transactions] ([wallet_top_up_id]) WHERE [wallet_top_up_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121185427_AddWalletTopUps'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [IX_wallet_top_ups_reference] ON [wallet_top_ups] ([reference]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121185427_AddWalletTopUps'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_wallet_top_ups_resolved_by] ON [wallet_top_ups] ([resolved_by]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121185427_AddWalletTopUps'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_wallet_top_ups_status] ON [wallet_top_ups] ([status]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121185427_AddWalletTopUps'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_wallet_top_ups_user_id_requested_at] ON [wallet_top_ups] ([user_id], [requested_at]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121185427_AddWalletTopUps'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [wallet_transactions] ADD CONSTRAINT [FK_wallet_transactions_wallet_top_up_id] FOREIGN KEY ([wallet_top_up_id]) REFERENCES [wallet_top_ups] ([id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121185427_AddWalletTopUps'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261121185427_AddWalletTopUps'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121190016_AllowMultipleCompanyInvoicesPerPeriod'
)
BEGIN
    EXEC sys.sp_executesql N'    DROP INDEX [IX_company_invoices_company_id_period_start] ON [company_invoices];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121190016_AllowMultipleCompanyInvoicesPerPeriod'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_company_invoices_company_id_period_start] ON [company_invoices] ([company_id], [period_start]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121190016_AllowMultipleCompanyInvoicesPerPeriod'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261121190016_AllowMultipleCompanyInvoicesPerPeriod'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    DROP INDEX [IX_points_ledger_booking_id] ON [points_ledger];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    DROP INDEX [IX_points_ledger_consultation_id] ON [points_ledger];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [offer_uses] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [offer_id] int NOT NULL,
        [coupon_id] int NULL,
        [booking_id] int NULL,
        [consultation_id] int NULL,
        [code] varchar(30) NOT NULL,
        [discount_amount] decimal(10,2) NOT NULL,
        [status] nvarchar(10) NOT NULL DEFAULT N''used'',
        [created_at] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [released_at] datetime2 NULL,
        CONSTRAINT [PK_offer_uses] PRIMARY KEY ([id]),
        CONSTRAINT [CK_offer_uses_discount] CHECK ([discount_amount] > 0),
        CONSTRAINT [CK_offer_uses_one_target] CHECK (([booking_id] IS NULL AND [consultation_id] IS NOT NULL) OR ([booking_id] IS NOT NULL AND [consultation_id] IS NULL)),
        CONSTRAINT [CK_offer_uses_status] CHECK ([status] IN (''used'', ''released'')),
        CONSTRAINT [FK_offer_uses_bookings_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]),
        CONSTRAINT [FK_offer_uses_consultations_consultation_id] FOREIGN KEY ([consultation_id]) REFERENCES [consultations] ([id]),
        CONSTRAINT [FK_offer_uses_coupons_coupon_id] FOREIGN KEY ([coupon_id]) REFERENCES [coupons] ([id]),
        CONSTRAINT [FK_offer_uses_offers_offer_id] FOREIGN KEY ([offer_id]) REFERENCES [offers] ([id]),
        CONSTRAINT [FK_offer_uses_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_points_ledger_booking_id_reason] ON [points_ledger] ([booking_id], [reason]) WHERE [booking_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_points_ledger_consultation_id_reason] ON [points_ledger] ([consultation_id], [reason]) WHERE [consultation_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_offer_uses_booking_id] ON [offer_uses] ([booking_id]) WHERE [booking_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_offer_uses_consultation_id] ON [offer_uses] ([consultation_id]) WHERE [consultation_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_offer_uses_coupon_id] ON [offer_uses] ([coupon_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_offer_uses_offer_id_status] ON [offer_uses] ([offer_id], [status]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_offer_uses_user_id_offer_id_status] ON [offer_uses] ([user_id], [offer_id], [status]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261121194340_AddLoyaltyOfferUsesAndPointIdempotency'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194848_AddOfferExpertTarget'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [offers] ADD [expert_id] int NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194848_AddOfferExpertTarget'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_offers_expert_id] ON [offers] ([expert_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194848_AddOfferExpertTarget'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [offers] ADD CONSTRAINT [FK_offers_expert_id] FOREIGN KEY ([expert_id]) REFERENCES [experts] ([id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121194848_AddOfferExpertTarget'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261121194848_AddOfferExpertTarget'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203943_AddPersistentMeetingRoomCodes'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [meetings] ADD [room_code] varchar(50) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203943_AddPersistentMeetingRoomCodes'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [consultations] ADD [meeting_room_code] varchar(50) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203943_AddPersistentMeetingRoomCodes'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UQ_meetings_room_code] ON [meetings] ([room_code]) WHERE [room_code] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203943_AddPersistentMeetingRoomCodes'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UQ_consultations_meeting_room_code] ON [consultations] ([meeting_room_code]) WHERE [meeting_room_code] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121203943_AddPersistentMeetingRoomCodes'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261121203943_AddPersistentMeetingRoomCodes'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121204940_AddCancellationOutcomes'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [consultations] ADD [cancel_penalty] decimal(10,2) NOT NULL DEFAULT 0.0;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121204940_AddCancellationOutcomes'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [consultations] ADD [cancel_reason] varchar(10) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121204940_AddCancellationOutcomes'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [bookings] ADD [cancel_reason] varchar(10) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121204940_AddCancellationOutcomes'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [consultations] ADD CONSTRAINT [CK_consultations_cancel_penalty_rule] CHECK (cancel_penalty >= 0)'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121204940_AddCancellationOutcomes'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [consultations] ADD CONSTRAINT [CK_consultations_cancel_reason] CHECK (cancel_reason IS NULL OR cancel_reason IN (''''late'''', ''''noshow''''))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121204940_AddCancellationOutcomes'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [bookings] ADD CONSTRAINT [CK_bookings_cancel_reason] CHECK (cancel_reason IS NULL OR cancel_reason IN (''''late'''', ''''noshow''''))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261121204940_AddCancellationOutcomes'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261121204940_AddCancellationOutcomes'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201094521_AddPasswordResetTokensAndSecurityStamp'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [users] ADD [security_stamp] varchar(32) NOT NULL DEFAULT (LOWER(REPLACE(CONVERT(varchar(36), NEWID()), ''-'', '''')));';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201094521_AddPasswordResetTokensAndSecurityStamp'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [password_reset_tokens] (
        [id] int NOT NULL IDENTITY,
        [user_id] int NOT NULL,
        [token_hash] char(64) NOT NULL,
        [created_at] datetime2 NOT NULL,
        [expires_at] datetime2 NOT NULL,
        [used_at] datetime2 NULL,
        CONSTRAINT [PK_password_reset_tokens] PRIMARY KEY ([id]),
        CONSTRAINT [CK_password_reset_tokens_expiry] CHECK (expires_at > created_at),
        CONSTRAINT [FK_password_reset_tokens_users] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201094521_AddPasswordResetTokensAndSecurityStamp'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_password_reset_tokens_user_created] ON [password_reset_tokens] ([user_id], [created_at]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201094521_AddPasswordResetTokensAndSecurityStamp'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [UQ_password_reset_tokens_hash] ON [password_reset_tokens] ([token_hash]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261201094521_AddPasswordResetTokensAndSecurityStamp'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261201094521_AddPasswordResetTokensAndSecurityStamp'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202204354_AddMemberProfilePhotoAndRowVersion'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [users] ADD [avatar_image] varbinary(max) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202204354_AddMemberProfilePhotoAndRowVersion'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [users] ADD [row_version] rowversion NOT NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261202204354_AddMemberProfilePhotoAndRowVersion'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261202204354_AddMemberProfilePhotoAndRowVersion'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203071014_AddUserSettingsConcurrency'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [user_preferences] ADD [row_version] rowversion NOT NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203071014_AddUserSettingsConcurrency'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261203071014_AddUserSettingsConcurrency'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203081909_AddBrowserPushNotifications'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [browser_push_devices] (
        [id] uniqueidentifier NOT NULL,
        [user_id] int NOT NULL,
        [endpoint_hash] varchar(64) NOT NULL,
        [protected_subscription] nvarchar(max) NOT NULL,
        [security_stamp] varchar(64) NOT NULL,
        [locale] varchar(2) NOT NULL,
        [enabled] bit NOT NULL,
        [first_notification_id] int NOT NULL,
        [created_at] datetime2 NOT NULL,
        [updated_at] datetime2 NOT NULL,
        CONSTRAINT [PK_browser_push_devices] PRIMARY KEY ([id]),
        CONSTRAINT [FK_browser_push_devices_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203081909_AddBrowserPushNotifications'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [browser_push_deliveries] (
        [device_id] uniqueidentifier NOT NULL,
        [notification_id] int NOT NULL,
        [attempts] int NOT NULL,
        [retry_at] datetime2 NOT NULL,
        [completed_at] datetime2 NULL,
        [status_code] int NULL,
        CONSTRAINT [PK_browser_push_deliveries] PRIMARY KEY ([device_id], [notification_id]),
        CONSTRAINT [FK_browser_push_deliveries_browser_push_devices_device_id] FOREIGN KEY ([device_id]) REFERENCES [browser_push_devices] ([id]) ON DELETE CASCADE,
        CONSTRAINT [FK_browser_push_deliveries_notifications_notification_id] FOREIGN KEY ([notification_id]) REFERENCES [notifications] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203081909_AddBrowserPushNotifications'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_browser_push_deliveries_notification_id] ON [browser_push_deliveries] ([notification_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203081909_AddBrowserPushNotifications'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [IX_browser_push_devices_endpoint_hash] ON [browser_push_devices] ([endpoint_hash]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203081909_AddBrowserPushNotifications'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_browser_push_devices_user_id_enabled] ON [browser_push_devices] ([user_id], [enabled]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203081909_AddBrowserPushNotifications'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261203081909_AddBrowserPushNotifications'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203093458_AddReservationConcurrency'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [consultations] ADD [row_version] rowversion NOT NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203093458_AddReservationConcurrency'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [bookings] ADD [row_version] rowversion NOT NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203093458_AddReservationConcurrency'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261203093458_AddReservationConcurrency'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203122249_AddWorkspaceReservationIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [bookings] ADD [request_id] uniqueidentifier NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203122249_AddWorkspaceReservationIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UQ_bookings_member_request] ON [bookings] ([user_id], [request_id]) WHERE [request_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203122249_AddWorkspaceReservationIdempotency'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261203122249_AddWorkspaceReservationIdempotency'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203184720_AddSimulatedMemberPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [simulated_payments] (
        [id] int NOT NULL IDENTITY,
        [request_id] uniqueidentifier NOT NULL,
        [user_id] int NOT NULL,
        [security_stamp] nvarchar(100) NOT NULL,
        [provider] nvarchar(20) NOT NULL,
        [amount] decimal(10,2) NOT NULL,
        [status] nvarchar(12) NOT NULL,
        [booking_id] int NULL,
        [consultation_id] int NULL,
        [target_version] varbinary(8) NULL,
        [wallet_transaction_id] int NULL,
        [created_at] datetime2 NOT NULL,
        [expires_at] datetime2 NOT NULL,
        [completed_at] datetime2 NULL,
        [row_version] rowversion NOT NULL,
        CONSTRAINT [PK_simulated_payments] PRIMARY KEY ([id]),
        CONSTRAINT [CK_simulated_payment_amount] CHECK ([amount] BETWEEN 1 AND 2000),
        CONSTRAINT [CK_simulated_payment_provider] CHECK ([provider] IN (''card'',''orange_money'',''cliq'')),
        CONSTRAINT [CK_simulated_payment_result] CHECK (([status]=''pending'' AND [completed_at] IS NULL AND [wallet_transaction_id] IS NULL) OR ([status]=''succeeded'' AND [completed_at] IS NOT NULL AND [wallet_transaction_id] IS NOT NULL) OR ([status] IN (''failed'',''cancelled'',''expired'') AND [completed_at] IS NOT NULL AND [wallet_transaction_id] IS NULL)),
        CONSTRAINT [CK_simulated_payment_status] CHECK ([status] IN (''pending'',''succeeded'',''failed'',''cancelled'',''expired'')),
        CONSTRAINT [CK_simulated_payment_target] CHECK ([booking_id] IS NULL OR [consultation_id] IS NULL),
        CONSTRAINT [FK_simulated_payments_bookings_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]),
        CONSTRAINT [FK_simulated_payments_consultations_consultation_id] FOREIGN KEY ([consultation_id]) REFERENCES [consultations] ([id]),
        CONSTRAINT [FK_simulated_payments_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]),
        CONSTRAINT [FK_simulated_payments_wallet_transactions_wallet_transaction_id] FOREIGN KEY ([wallet_transaction_id]) REFERENCES [wallet_transactions] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203184720_AddSimulatedMemberPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_simulated_payments_booking_id] ON [simulated_payments] ([booking_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203184720_AddSimulatedMemberPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_simulated_payments_consultation_id] ON [simulated_payments] ([consultation_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203184720_AddSimulatedMemberPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [IX_simulated_payments_user_id_request_id] ON [simulated_payments] ([user_id], [request_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203184720_AddSimulatedMemberPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_simulated_payments_wallet_transaction_id] ON [simulated_payments] ([wallet_transaction_id]) WHERE [wallet_transaction_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261203184720_AddSimulatedMemberPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261203184720_AddSimulatedMemberPayments'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204070650_AddMessageRequestSafety'
)
BEGIN
    EXEC sys.sp_executesql N'    DROP INDEX [IX_messages_sender_id] ON [messages];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204070650_AddMessageRequestSafety'
)
BEGIN
    EXEC sys.sp_executesql N'    DROP INDEX [IX_messages_thread_id] ON [messages];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204070650_AddMessageRequestSafety'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [messages] ADD [client_request_id] uniqueidentifier NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204070650_AddMessageRequestSafety'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_messages_thread_id_id] ON [messages] ([thread_id], [id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204070650_AddMessageRequestSafety'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UX_messages_sender_request] ON [messages] ([sender_id], [client_request_id]) WHERE [client_request_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204070650_AddMessageRequestSafety'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261204070650_AddMessageRequestSafety'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204160000_AddPayoutRequestSafety'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [payouts] ADD [client_request_id] uniqueidentifier NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204160000_AddPayoutRequestSafety'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UX_payouts_user_request] ON [payouts] ([user_id], [client_request_id]) WHERE [client_request_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204160000_AddPayoutRequestSafety'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261204160000_AddPayoutRequestSafety'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204165430_AddOwnerInventorySafety'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [units] ADD [row_version] rowversion NOT NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204165430_AddOwnerInventorySafety'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [spaces] ADD [request_id] uniqueidentifier NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204165430_AddOwnerInventorySafety'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [spaces] ADD [row_version] rowversion NOT NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204165430_AddOwnerInventorySafety'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [space_images] (
        [id] int NOT NULL IDENTITY,
        [space_id] int NOT NULL,
        [kind] nvarchar(10) NOT NULL,
        [content] varbinary(max) NOT NULL,
        [created_at] datetime2 NOT NULL,
        CONSTRAINT [PK_space_images] PRIMARY KEY ([id]),
        CONSTRAINT [CK_space_images_kind] CHECK (kind IN (''photo'', ''floor'')),
        CONSTRAINT [FK_space_images_spaces_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204165430_AddOwnerInventorySafety'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UQ_spaces_owner_request] ON [spaces] ([owner_id], [request_id]) WHERE [request_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204165430_AddOwnerInventorySafety'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_space_images_space_id_kind] ON [space_images] ([space_id], [kind]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261204165430_AddOwnerInventorySafety'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261204165430_AddOwnerInventorySafety'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205212620_AddWorkspaceFloorPlans'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [units] ADD [plan_x] decimal(7,6) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205212620_AddWorkspaceFloorPlans'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [units] ADD [plan_y] decimal(7,6) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205212620_AddWorkspaceFloorPlans'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [space_floor_plans] (
        [space_id] int NOT NULL,
        [image_id] int NOT NULL,
        [width] decimal(6,2) NOT NULL,
        [depth] decimal(6,2) NOT NULL,
        [row_version] rowversion NOT NULL,
        [updated_at] datetime2 NOT NULL,
        CONSTRAINT [PK_space_floor_plans] PRIMARY KEY ([space_id]),
        CONSTRAINT [CK_space_floor_plan_size] CHECK ([width] BETWEEN 10 AND 100 AND [depth] BETWEEN 8 AND 100),
        CONSTRAINT [FK_space_floor_plans_space_images_image_id] FOREIGN KEY ([image_id]) REFERENCES [space_images] ([id]),
        CONSTRAINT [FK_space_floor_plans_spaces_space_id] FOREIGN KEY ([space_id]) REFERENCES [spaces] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205212620_AddWorkspaceFloorPlans'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [units] ADD CONSTRAINT [CK_units_plan_position] CHECK (([plan_x] IS NULL AND [plan_y] IS NULL) OR ([plan_x] IS NOT NULL AND [plan_y] IS NOT NULL AND [plan_x] BETWEEN 0 AND 1 AND [plan_y] BETWEEN 0 AND 1))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205212620_AddWorkspaceFloorPlans'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_space_floor_plans_image_id] ON [space_floor_plans] ([image_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261205212620_AddWorkspaceFloorPlans'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261205212620_AddWorkspaceFloorPlans'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207083540_AddWorkspaceDraftSetup'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [spaces] DROP CONSTRAINT [CK_spaces_status];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207083540_AddWorkspaceDraftSetup'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [approval_requests] DROP CONSTRAINT [CK_approval_requests_status];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207083540_AddWorkspaceDraftSetup'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [spaces] ADD CONSTRAINT [CK_spaces_status] CHECK (status IN (''''draft'''', ''''pending'''', ''''active'''', ''''paused'''', ''''rejected''''))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207083540_AddWorkspaceDraftSetup'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [approval_requests] ADD CONSTRAINT [CK_approval_requests_status] CHECK (status IN (''''pending'''', ''''approved'''', ''''rejected'''', ''''withdrawn''''))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207083540_AddWorkspaceDraftSetup'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261207083540_AddWorkspaceDraftSetup'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207090000_AddWorkspaceAddonCatalog'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO dbo.services (code, name, kind)
    SELECT choices.code, choices.name, N''addon''
    FROM (VALUES
        (''coffee'', N''Coffee''),
        (''tea'', N''Tea''),
        (''bottled_water'', N''Bottled water''),
        (''snacks'', N''Snacks''),
        (''projector'', N''Projector'')
    ) AS choices(code, name)
    WHERE NOT EXISTS (
        SELECT 1 FROM dbo.services AS existing WHERE existing.code = choices.code
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207090000_AddWorkspaceAddonCatalog'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261207090000_AddWorkspaceAddonCatalog'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207100950_AddWorkspaceCoverImage'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [space_images] ADD [is_cover] bit NOT NULL DEFAULT CAST(0 AS bit);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207100950_AddWorkspaceCoverImage'
)
BEGIN
    EXEC sys.sp_executesql N'    UPDATE image SET is_cover = 1
    FROM dbo.space_images AS image
    JOIN (SELECT space_id, MIN(id) AS cover_id FROM dbo.space_images WHERE kind = ''photo'' GROUP BY space_id) AS chosen
      ON image.id = chosen.cover_id;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207100950_AddWorkspaceCoverImage'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UX_space_images_cover] ON [space_images] ([space_id]) WHERE [is_cover] = 1'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207100950_AddWorkspaceCoverImage'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [space_images] ADD CONSTRAINT [CK_space_images_cover] CHECK (is_cover = 0 OR kind = ''''photo'''')'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207100950_AddWorkspaceCoverImage'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261207100950_AddWorkspaceCoverImage'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207194226_AddConsultationNotes'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [consultation_notes] (
        [consultation_id] int NOT NULL,
        [preparation_json] nvarchar(max) NULL,
        [preparation_source] nvarchar(64) NULL,
        [raw_notes] nvarchar(max) NOT NULL,
        [draft_json] nvarchar(max) NULL,
        [draft_model] nvarchar(80) NULL,
        [published_json] nvarchar(max) NULL,
        [published_revision] int NOT NULL,
        [published_at] datetime2 NULL,
        [updated_at] datetime2 NOT NULL,
        [row_version] rowversion NOT NULL,
        CONSTRAINT [PK_consultation_notes] PRIMARY KEY ([consultation_id]),
        CONSTRAINT [FK_consultation_notes_consultations_consultation_id] FOREIGN KEY ([consultation_id]) REFERENCES [consultations] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261207194226_AddConsultationNotes'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261207194226_AddConsultationNotes'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208131855_AddSimulatedPaymentVerification'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [simulated_payment_verifications] (
        [payment_id] int NOT NULL,
        [request_id] uniqueidentifier NOT NULL,
        [nonce] uniqueidentifier NOT NULL,
        [code_hash] varbinary(32) NULL,
        [protected_demo_code] nvarchar(2000) NULL,
        [masked_account] nvarchar(60) NOT NULL,
        [outcome] nvarchar(12) NOT NULL,
        [status] nvarchar(12) NOT NULL,
        [attempts] int NOT NULL,
        [resends] int NOT NULL,
        [expires_at] datetime2 NOT NULL,
        [next_send_at] datetime2 NOT NULL,
        [verified_at] datetime2 NULL,
        [row_version] rowversion NOT NULL,
        CONSTRAINT [PK_simulated_payment_verifications] PRIMARY KEY ([payment_id]),
        CONSTRAINT [CK_demo_verify_attempts] CHECK ([attempts] BETWEEN 0 AND 5 AND [resends] BETWEEN 0 AND 2),
        CONSTRAINT [CK_demo_verify_outcome] CHECK ([outcome] IN (''succeeded'',''failed'')),
        CONSTRAINT [CK_demo_verify_status] CHECK ([status] IN (''active'',''details'',''consumed'',''locked'')),
        CONSTRAINT [FK_simulated_payment_verifications_simulated_payments_payment_id] FOREIGN KEY ([payment_id]) REFERENCES [simulated_payments] ([id]) ON DELETE CASCADE
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208131855_AddSimulatedPaymentVerification'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261208131855_AddSimulatedPaymentVerification'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208212644_AddWorkspaceReviewDeadlines'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [bookings] DROP CONSTRAINT [CK_bookings_cancel_reason];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208212644_AddWorkspaceReviewDeadlines'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [bookings] ADD [review_by] datetime2 NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208212644_AddWorkspaceReviewDeadlines'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [bookings] ADD [review_reminder_sent_at] datetime2 NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208212644_AddWorkspaceReviewDeadlines'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE INDEX [IX_bookings_review_by] ON [bookings] ([review_by]) WHERE [status] = ''''pending'''''');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208212644_AddWorkspaceReviewDeadlines'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [bookings] ADD CONSTRAINT [CK_bookings_cancel_reason] CHECK (cancel_reason IS NULL OR cancel_reason IN (''''late'''', ''''noshow'''', ''''timeout''''))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261208212644_AddWorkspaceReviewDeadlines'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261208212644_AddWorkspaceReviewDeadlines'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214120549_AddPayPalProviderPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [paypal_payments] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] int NOT NULL,
        [RequestId] uniqueidentifier NOT NULL,
        [SecurityStamp] nvarchar(100) NOT NULL,
        [Environment] nvarchar(10) NOT NULL,
        [MerchantId] nvarchar(64) NOT NULL,
        [BookingId] int NULL,
        [ConsultationId] int NULL,
        [AmountJod] decimal(10,2) NOT NULL,
        [AmountUsd] decimal(10,2) NOT NULL,
        [UsdPerJod] decimal(10,6) NOT NULL,
        [OrderId] nvarchar(64) NULL,
        [CaptureId] nvarchar(64) NULL,
        [WalletTransactionId] int NULL,
        [Status] nvarchar(20) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [CompletedAt] datetime2 NULL,
        [NextCheckAt] datetime2 NOT NULL,
        CONSTRAINT [PK_paypal_payments] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_paypal_payments_bookings_BookingId] FOREIGN KEY ([BookingId]) REFERENCES [bookings] ([id]),
        CONSTRAINT [FK_paypal_payments_consultations_ConsultationId] FOREIGN KEY ([ConsultationId]) REFERENCES [consultations] ([id]),
        CONSTRAINT [FK_paypal_payments_users_UserId] FOREIGN KEY ([UserId]) REFERENCES [users] ([id]),
        CONSTRAINT [FK_paypal_payments_wallet_transactions_WalletTransactionId] FOREIGN KEY ([WalletTransactionId]) REFERENCES [wallet_transactions] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214120549_AddPayPalProviderPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_paypal_payments_BookingId] ON [paypal_payments] ([BookingId]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214120549_AddPayPalProviderPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_paypal_payments_CaptureId] ON [paypal_payments] ([CaptureId]) WHERE [CaptureId] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214120549_AddPayPalProviderPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_paypal_payments_ConsultationId] ON [paypal_payments] ([ConsultationId]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214120549_AddPayPalProviderPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_paypal_payments_OrderId] ON [paypal_payments] ([OrderId]) WHERE [OrderId] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214120549_AddPayPalProviderPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_paypal_payments_Status_NextCheckAt] ON [paypal_payments] ([Status], [NextCheckAt]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214120549_AddPayPalProviderPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE UNIQUE INDEX [IX_paypal_payments_UserId_RequestId] ON [paypal_payments] ([UserId], [RequestId]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214120549_AddPayPalProviderPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_paypal_payments_WalletTransactionId] ON [paypal_payments] ([WalletTransactionId]) WHERE [WalletTransactionId] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261214120549_AddPayPalProviderPayments'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261214120549_AddPayPalProviderPayments'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220193000_AddVerificationDocumentTypes'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [approval_documents] ADD [document_type] nvarchar(60) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261220193000_AddVerificationDocumentTypes'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261220193000_AddVerificationDocumentTypes'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221192900_AddCompanyPayPalInvoice'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [paypal_payments] ADD [CompanyInvoiceId] int NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221192900_AddCompanyPayPalInvoice'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_paypal_payments_CompanyInvoiceId] ON [paypal_payments] ([CompanyInvoiceId]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221192900_AddCompanyPayPalInvoice'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [paypal_payments] ADD CONSTRAINT [FK_paypal_payments_company_invoices_CompanyInvoiceId] FOREIGN KEY ([CompanyInvoiceId]) REFERENCES [company_invoices] ([id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221192900_AddCompanyPayPalInvoice'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261221192900_AddCompanyPayPalInvoice'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221200500_RecordWorkspaceBookingFeeRate'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [bookings] ADD [service_fee_rate] decimal(9,4) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261221200500_RecordWorkspaceBookingFeeRate'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261221200500_RecordWorkspaceBookingFeeRate'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222080100_AddWorkspaceMapPins'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [spaces] ADD [map_latitude] decimal(9,6) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222080100_AddWorkspaceMapPins'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [spaces] ADD [map_longitude] decimal(9,6) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222080100_AddWorkspaceMapPins'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [spaces] ADD CONSTRAINT [CK_spaces_map_pin] CHECK ((map_latitude IS NULL AND map_longitude IS NULL) OR (map_latitude IS NOT NULL AND map_longitude IS NOT NULL AND map_latitude BETWEEN -85 AND 85 AND map_longitude BETWEEN -180 AND 180 AND (map_latitude <> 0 OR map_longitude <> 0)))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222080100_AddWorkspaceMapPins'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261222080100_AddWorkspaceMapPins'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222122000_AddCompanyVenueQuotes'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE dbo.company_venue_requests (
        Id int IDENTITY NOT NULL CONSTRAINT PK_company_venue_requests PRIMARY KEY,
        CompanyId int NOT NULL, Title nvarchar(100) NOT NULL, City nvarchar(60) NOT NULL,
        VisitDate date NOT NULL, Starts time NULL, Ends time NULL, People int NOT NULL, SingleRoom bit NOT NULL,
        Needs nvarchar(650) NOT NULL, CreatedAt datetime2 NOT NULL, AcceptedOfferId int NULL, BookingId int NULL,
        CONSTRAINT FK_venue_requests_company FOREIGN KEY(CompanyId) REFERENCES dbo.companies(id),
        CONSTRAINT FK_venue_requests_booking FOREIGN KEY(BookingId) REFERENCES dbo.bookings(id),
        CONSTRAINT CK_company_venue_request_people CHECK(People BETWEEN 1 AND 100),
        CONSTRAINT CK_company_venue_request_schedule CHECK((Starts IS NULL AND Ends IS NULL) OR (Starts IS NOT NULL AND Ends IS NOT NULL AND Ends>Starts))
    );
    CREATE INDEX IX_company_venue_requests_CompanyId_VisitDate ON dbo.company_venue_requests(CompanyId,VisitDate);
    CREATE INDEX IX_company_venue_requests_City_VisitDate ON dbo.company_venue_requests(City,VisitDate);
    CREATE INDEX IX_company_venue_requests_BookingId ON dbo.company_venue_requests(BookingId);
    CREATE TABLE dbo.company_venue_offers (
        Id int IDENTITY NOT NULL CONSTRAINT PK_company_venue_offers PRIMARY KEY,
        RequestId int NOT NULL, SpaceId int NOT NULL, OwnerId int NOT NULL,
        UnitIds nvarchar(240) NOT NULL, ServiceIds nvarchar(240) NOT NULL,
        Rooms nvarchar(1200) NOT NULL, Addons nvarchar(1200) NOT NULL, Included nvarchar(650) NOT NULL,
        Capacity int NOT NULL, Hours nvarchar(250) NOT NULL,
        BasePrice decimal(10,2) NOT NULL, Fee decimal(10,2) NOT NULL, AddonPrice decimal(10,2) NOT NULL,
        Commission decimal(10,2) NOT NULL, Total decimal(10,2) NOT NULL, ExpiresAt datetime2 NOT NULL, CreatedAt datetime2 NOT NULL,
        CONSTRAINT FK_venue_offers_request FOREIGN KEY(RequestId) REFERENCES dbo.company_venue_requests(Id),
        CONSTRAINT FK_venue_offers_space FOREIGN KEY(SpaceId) REFERENCES dbo.spaces(id),
        CONSTRAINT FK_venue_offers_owner FOREIGN KEY(OwnerId) REFERENCES dbo.users(id)
    );
    CREATE UNIQUE INDEX IX_company_venue_offers_RequestId_SpaceId ON dbo.company_venue_offers(RequestId,SpaceId);
    CREATE INDEX IX_company_venue_offers_OwnerId ON dbo.company_venue_offers(OwnerId);
    CREATE INDEX IX_company_venue_offers_SpaceId ON dbo.company_venue_offers(SpaceId);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222122000_AddCompanyVenueQuotes'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261222122000_AddCompanyVenueQuotes'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222125200_AddVenueEventDates'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [company_venue_requests] ADD [EndDate] date NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222125200_AddVenueEventDates'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [company_venue_requests] ADD [BookingIds] nvarchar(100) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222125200_AddVenueEventDates'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261222125200_AddVenueEventDates'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222194500_AddVenueRequestWithdrawal'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [company_venue_requests] ADD [WithdrawnAt] datetime2 NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222194500_AddVenueRequestWithdrawal'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261222194500_AddVenueRequestWithdrawal'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222212600_RecordVenueOfferServiceFeeRate'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [company_venue_offers] ADD [ServiceFeeRate] decimal(5,2) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261222212600_RecordVenueOfferServiceFeeRate'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261222212600_RecordVenueOfferServiceFeeRate'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223205800_ProviderPromotions'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [offers] ADD [recipient_role] nvarchar(10) NOT NULL DEFAULT N''user'';';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223205800_ProviderPromotions'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [offers] ADD [created_by_provider_user_id] int NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223205800_ProviderPromotions'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [offer_uses] ADD [company_id] int NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223205800_ProviderPromotions'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [offers] ADD CONSTRAINT [CK_offers_recipient] CHECK (recipient_role IN (''''user'''', ''''company'''', ''''both''''))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223205800_ProviderPromotions'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_offer_uses_company_id_offer_id_status] ON [offer_uses] ([company_id], [offer_id], [status]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223205800_ProviderPromotions'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261223205800_ProviderPromotions'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223223800_SeedDeskServiceCatalog'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO dbo.services(code,name,kind)
    SELECT v.code,v.name,N''desk_service''
    FROM (VALUES (''desk_wifi'',N''Wi-Fi assistance''),(''desk_display'',N''Display support''),(''desk_maintenance'',N''Maintenance''),(''desk_hospitality'',N''Hospitality assistance''),(''desk_printing'',N''Printing assistance'')) v(code,name)
    WHERE NOT EXISTS (SELECT 1 FROM dbo.services s WHERE s.code=v.code);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261223223800_SeedDeskServiceCatalog'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261223223800_SeedDeskServiceCatalog'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224004200_AddPayPalPayoutTracking'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [payouts] ADD [paypal_recipient] nvarchar(254) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224004200_AddPayPalPayoutTracking'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [payouts] ADD [paypal_request_key] uniqueidentifier NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224004200_AddPayPalPayoutTracking'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [payouts] ADD [paypal_amount_usd] decimal(12,2) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224004200_AddPayPalPayoutTracking'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [payouts] ADD [paypal_merchant_id] nvarchar(64) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224004200_AddPayPalPayoutTracking'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [payouts] ADD [paypal_batch_id] nvarchar(64) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224004200_AddPayPalPayoutTracking'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [payouts] ADD [paypal_item_id] nvarchar(64) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224004200_AddPayPalPayoutTracking'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [payouts] ADD [paypal_state] nvarchar(32) NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224004200_AddPayPalPayoutTracking'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [payouts] ADD [paypal_approved_at] datetime2 NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224004200_AddPayPalPayoutTracking'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [payouts] ADD [paypal_next_check_at] datetime2 NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224004200_AddPayPalPayoutTracking'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [IX_payouts_paypal_request_key] ON [payouts] ([paypal_request_key]) WHERE [paypal_request_key] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224004200_AddPayPalPayoutTracking'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261224004200_AddPayPalPayoutTracking'', N''10.0.12'');';
END;

COMMIT;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224193000_AddWorkspaceNoShowRecovery'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [bookings] ADD [no_show_recovery_eligible] bit NOT NULL DEFAULT CAST(0 AS bit);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224193000_AddWorkspaceNoShowRecovery'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [bookings] ADD [no_show_deadline] datetime2 NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224193000_AddWorkspaceNoShowRecovery'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [bookings] ADD [no_show_recovered_at] datetime2 NULL;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224193000_AddWorkspaceNoShowRecovery'
)
BEGIN
    EXEC sys.sp_executesql N'    ALTER TABLE [bookings] DROP CONSTRAINT [CK_bookings_status];';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224193000_AddWorkspaceNoShowRecovery'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''ALTER TABLE [bookings] ADD CONSTRAINT [CK_bookings_status] CHECK (status IN (''''pending'''', ''''approved'''', ''''confirmed'''', ''''completed'''', ''''cancelled'''', ''''no_show_grace''''))'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224193000_AddWorkspaceNoShowRecovery'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE INDEX [IX_bookings_no_show_deadline] ON [bookings] ([no_show_deadline]) WHERE [status] = ''''no_show_grace'''''');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224193000_AddWorkspaceNoShowRecovery'
)
BEGIN
    EXEC sys.sp_executesql N'    DECLARE @local datetime2 = CAST(SYSUTCDATETIME() AT TIME ZONE ''UTC'' AT TIME ZONE ''Jordan Standard Time'' AS datetime2);
    EXEC sp_executesql N''UPDATE dbo.bookings SET no_show_recovery_eligible = 1
    WHERE company_id IS NULL AND payer = ''''user'''' AND status IN (''''pending'''',''''approved'''',''''confirmed'''')
      AND (booking_date > CAST(@local AS date) OR
           (booking_date = CAST(@local AS date) AND COALESCE(start_time,CAST(''''09:00'''' AS time)) > CAST(@local AS time)))'', N''@local datetime2'', @local;';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261224193000_AddWorkspaceNoShowRecovery'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261224193000_AddWorkspaceNoShowRecovery'', N''10.0.12'');';
END;

COMMIT;
GO



BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225160000_AddJoPaccTransactions'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE TABLE [jopacc_transactions] (
        [id] int NOT NULL IDENTITY,
        [request_id] uniqueidentifier NOT NULL,
        [transaction_reference] nvarchar(64) NOT NULL,
        [user_id] int NOT NULL,
        [company_id] int NULL,
        [booking_id] int NULL,
        [consultation_id] int NULL,
        [invoice_id] int NULL,
        [subscription_plan_code] nvarchar(30) NULL,
        [amount] decimal(10,2) NOT NULL,
        [currency] nvarchar(3) NOT NULL,
        [status] nvarchar(12) NOT NULL,
        [mode] nvarchar(20) NOT NULL,
        [debtor_alias] nvarchar(60) NOT NULL,
        [creditor_iban] nvarchar(40) NOT NULL,
        [purpose_code] nvarchar(10) NOT NULL,
        [message_id] nvarchar(80) NULL,
        [confirmation_id] nvarchar(80) NULL,
        [error_code] nvarchar(30) NULL,
        [error_message] nvarchar(250) NULL,
        [wallet_transaction_id] int NULL,
        [created_at] datetime2 NOT NULL,
        [expires_at] datetime2 NOT NULL,
        [confirmed_at] datetime2 NULL,
        [row_version] rowversion NOT NULL,
        CONSTRAINT [PK_jopacc_transactions] PRIMARY KEY ([id]),
        CONSTRAINT [CK_jopacc_amount] CHECK ([amount] BETWEEN 1 AND 2000),
        CONSTRAINT [CK_jopacc_currency] CHECK ([currency] = ''JOD''),
        CONSTRAINT [CK_jopacc_status] CHECK ([status] IN (''pending'',''succeeded'',''failed'',''cancelled'',''expired'')),
        CONSTRAINT [CK_jopacc_target] CHECK (([booking_id] IS NULL OR [consultation_id] IS NULL)),
        CONSTRAINT [FK_jopacc_transactions_users_user_id] FOREIGN KEY ([user_id]) REFERENCES [users] ([id]),
        CONSTRAINT [FK_jopacc_transactions_companies_company_id] FOREIGN KEY ([company_id]) REFERENCES [companies] ([id]),
        CONSTRAINT [FK_jopacc_transactions_bookings_booking_id] FOREIGN KEY ([booking_id]) REFERENCES [bookings] ([id]),
        CONSTRAINT [FK_jopacc_transactions_consultations_consultation_id] FOREIGN KEY ([consultation_id]) REFERENCES [consultations] ([id]),
        CONSTRAINT [FK_jopacc_transactions_company_invoices_invoice_id] FOREIGN KEY ([invoice_id]) REFERENCES [company_invoices] ([id]),
        CONSTRAINT [FK_jopacc_transactions_wallet_transactions_wallet_transaction_id] FOREIGN KEY ([wallet_transaction_id]) REFERENCES [wallet_transactions] ([id])
    );';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225160000_AddJoPaccTransactions'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_jopacc_transactions_booking_id] ON [jopacc_transactions] ([booking_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225160000_AddJoPaccTransactions'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_jopacc_transactions_company_id] ON [jopacc_transactions] ([company_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225160000_AddJoPaccTransactions'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_jopacc_transactions_consultation_id] ON [jopacc_transactions] ([consultation_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225160000_AddJoPaccTransactions'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_jopacc_transactions_invoice_id] ON [jopacc_transactions] ([invoice_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225160000_AddJoPaccTransactions'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_jopacc_transactions_wallet_transaction_id] ON [jopacc_transactions] ([wallet_transaction_id]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225160000_AddJoPaccTransactions'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UQ_jopacc_transactions_user_request] ON [jopacc_transactions] ([user_id], [request_id]) WHERE [user_id] IS NOT NULL AND [request_id] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225160000_AddJoPaccTransactions'
)
BEGIN
    EXEC sys.sp_executesql N'    EXEC(N''CREATE UNIQUE INDEX [UQ_jopacc_transactions_reference] ON [jopacc_transactions] ([transaction_reference]) WHERE [transaction_reference] IS NOT NULL'');';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225160000_AddJoPaccTransactions'
)
BEGIN
    EXEC sys.sp_executesql N'    CREATE INDEX [IX_jopacc_transactions_status_created] ON [jopacc_transactions] ([status], [created_at]);';
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261225160000_AddJoPaccTransactions'
)
BEGIN
    EXEC sys.sp_executesql N'    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N''20261225160000_AddJoPaccTransactions'', N''10.0.12'');';
END;

COMMIT;
GO

SET NOEXEC OFF;
GO
