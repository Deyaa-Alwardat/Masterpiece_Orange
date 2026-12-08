using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class ExpandNexusSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_users_role",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "CK_users_status",
                table: "users");

            migrationBuilder.DropIndex(
                name: "IX_spaces_status",
                table: "spaces");

            migrationBuilder.DropCheckConstraint(
                name: "CK_spaces_daily_price_rule",
                table: "spaces");

            migrationBuilder.DropCheckConstraint(
                name: "CK_spaces_hourly_price_rule",
                table: "spaces");

            migrationBuilder.DropCheckConstraint(
                name: "CK_spaces_status",
                table: "spaces");

            migrationBuilder.AddColumn<int>(
                name: "company_id",
                table: "users",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "amenities",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    code = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    label = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_amenities", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "audit_log",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    actor_id = table.Column<int>(type: "int", nullable: true),
                    action = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    detail = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_audit_log", x => x.id);
                    table.ForeignKey(
                        name: "FK_audit_log_actor_id",
                        column: x => x.actor_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "companies",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    name = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    contact_email = table.Column<string>(type: "varchar(150)", unicode: false, maxLength: 150, nullable: true),
                    industry = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    size_range = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    city = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    tax_id = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    website = table.Column<string>(type: "varchar(150)", unicode: false, maxLength: 150, nullable: true),
                    monthly_budget = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "pending"),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_companies", x => x.id);
                    table.CheckConstraint("CK_companies_monthly_budget_rule", "monthly_budget >= 0");
                    table.CheckConstraint("CK_companies_status", "status IN ('pending', 'approved', 'suspended')");
                });

            migrationBuilder.CreateTable(
                name: "experts",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    home_space_id = table.Column<int>(type: "int", nullable: true),
                    title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    bio = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    hourly_rate = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    rating_avg = table.Column<decimal>(type: "decimal(3,2)", precision: 3, scale: 2, nullable: true),
                    sessions_count = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false, defaultValue: "pending")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_experts", x => x.id);
                    table.CheckConstraint("CK_experts_hourly_rate_rule", "hourly_rate >= 0");
                    table.CheckConstraint("CK_experts_status", "status IN ('pending', 'approved', 'suspended')");
                    table.ForeignKey(
                        name: "FK_experts_home_space_id",
                        column: x => x.home_space_id,
                        principalTable: "spaces",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_experts_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "favorite_spaces",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    space_id = table.Column<int>(type: "int", nullable: false),
                    saved_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_favorite_spaces", x => new { x.user_id, x.space_id });
                    table.ForeignKey(
                        name: "FK_favorite_spaces_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_favorite_spaces_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "offers",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    space_id = table.Column<int>(type: "int", nullable: true),
                    code = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: true),
                    title = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    description = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    audience = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "public"),
                    discount_type = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    discount_value = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false),
                    max_discount = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false, defaultValue: 0m),
                    min_spend = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: false, defaultValue: 0m),
                    applies_to = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false, defaultValue: "any"),
                    provider_type = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "nexus"),
                    points_cost = table.Column<int>(type: "int", nullable: true),
                    per_user_limit = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    total_limit = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    min_completed_bookings = table.Column<int>(type: "int", nullable: false, defaultValue: 0),
                    is_active = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    expires_at = table.Column<DateOnly>(type: "date", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_offers", x => x.id);
                    table.CheckConstraint("CK_offers_applies_to", "applies_to IN ('space', 'consultation', 'any')");
                    table.CheckConstraint("CK_offers_audience", "audience IN ('public', 'member', 'reward')");
                    table.CheckConstraint("CK_offers_discount_type", "discount_type IN ('percent', 'fixed')");
                    table.CheckConstraint("CK_offers_discount_value_rule", "discount_value > 0");
                    table.CheckConstraint("CK_offers_provider_type", "provider_type IN ('nexus', 'owner')");
                    table.ForeignKey(
                        name: "FK_offers_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "payouts",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    method = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "requested"),
                    note = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    requested_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    resolved_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payouts", x => x.id);
                    table.CheckConstraint("CK_payouts_amount_rule", "amount > 0");
                    table.CheckConstraint("CK_payouts_status", "status IN ('requested', 'approved', 'paid', 'rejected')");
                    table.ForeignKey(
                        name: "FK_payouts_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "services",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    code = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    kind = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false, defaultValue: "addon")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_services", x => x.id);
                    table.CheckConstraint("CK_services_kind", "kind IN ('addon', 'desk_service')");
                });

            migrationBuilder.CreateTable(
                name: "settings",
                columns: table => new
                {
                    name = table.Column<string>(type: "varchar(50)", unicode: false, maxLength: 50, nullable: false),
                    value = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_settings", x => x.name);
                });

            migrationBuilder.CreateTable(
                name: "skills",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_skills", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "support_tickets",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    category = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    subject = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    message = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "open"),
                    reply = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_support_tickets", x => x.id);
                    table.CheckConstraint("CK_support_tickets_status", "status IN ('open', 'answered', 'closed')");
                    table.ForeignKey(
                        name: "FK_support_tickets_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "threads",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    space_id = table.Column<int>(type: "int", nullable: true),
                    subject = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_threads", x => x.id);
                    table.ForeignKey(
                        name: "FK_threads_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "units",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    space_id = table.Column<int>(type: "int", nullable: false),
                    code = table.Column<string>(type: "varchar(10)", unicode: false, maxLength: 10, nullable: false),
                    unit_type = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "desk"),
                    name = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    zone = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    capacity = table.Column<int>(type: "int", nullable: false, defaultValue: 1),
                    daily_price = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    hourly_price = table.Column<decimal>(type: "decimal(8,2)", precision: 8, scale: 2, nullable: true),
                    is_blocked = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_units", x => x.id);
                    table.CheckConstraint("CK_units_capacity_rule", "capacity >= 1");
                    table.CheckConstraint("CK_units_unit_type", "unit_type IN ('desk', 'private', 'team')");
                    table.CheckConstraint("CK_units_zone", "zone IN ('quiet', 'social')");
                    table.ForeignKey(
                        name: "FK_units_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "user_preferences",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    email_notifications = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    push_notifications = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    booking_alerts = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    marketing_emails = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    time_zone = table.Column<string>(type: "varchar(40)", unicode: false, maxLength: 40, nullable: false, defaultValue: "Asia/Amman")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_user_preferences", x => x.user_id);
                    table.ForeignKey(
                        name: "FK_user_preferences_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "space_amenities",
                columns: table => new
                {
                    space_id = table.Column<int>(type: "int", nullable: false),
                    amenity_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_space_amenities", x => new { x.space_id, x.amenity_id });
                    table.ForeignKey(
                        name: "FK_space_amenities_amenity_id",
                        column: x => x.amenity_id,
                        principalTable: "amenities",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_space_amenities_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "company_members",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    company_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: true),
                    name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    email = table.Column<string>(type: "varchar(150)", unicode: false, maxLength: 150, nullable: false),
                    job_title = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    is_admin = table.Column<bool>(type: "bit", nullable: false, defaultValue: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_company_members", x => x.id);
                    table.ForeignKey(
                        name: "FK_company_members_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_company_members_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "meetings",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    company_id = table.Column<int>(type: "int", nullable: false),
                    created_by = table.Column<int>(type: "int", nullable: false),
                    title = table.Column<string>(type: "nvarchar(90)", maxLength: 90, nullable: false),
                    meeting_date = table.Column<DateOnly>(type: "date", nullable: false),
                    meeting_time = table.Column<TimeOnly>(type: "time", nullable: false),
                    duration_minutes = table.Column<int>(type: "int", nullable: false, defaultValue: 30),
                    agenda = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "scheduled"),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_meetings", x => x.id);
                    table.CheckConstraint("CK_meetings_duration_minutes_rule", "duration_minutes > 0");
                    table.CheckConstraint("CK_meetings_status", "status IN ('scheduled', 'cancelled', 'done')");
                    table.ForeignKey(
                        name: "FK_meetings_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_meetings_created_by",
                        column: x => x.created_by,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "approval_requests",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    submitted_by = table.Column<int>(type: "int", nullable: false),
                    decided_by = table.Column<int>(type: "int", nullable: true),
                    space_id = table.Column<int>(type: "int", nullable: true),
                    expert_id = table.Column<int>(type: "int", nullable: true),
                    company_id = table.Column<int>(type: "int", nullable: true),
                    kind = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    doc_type = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "pending"),
                    note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    submitted_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    decided_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_approval_requests", x => x.id);
                    table.CheckConstraint("CK_approval_requests_kind", "kind IN ('space', 'expert', 'company', 'verification')");
                    table.CheckConstraint("CK_approval_requests_one_target", "(CASE WHEN space_id IS NULL THEN 0 ELSE 1 END + CASE WHEN expert_id IS NULL THEN 0 ELSE 1 END + CASE WHEN company_id IS NULL THEN 0 ELSE 1 END) <= 1");
                    table.CheckConstraint("CK_approval_requests_status", "status IN ('pending', 'approved', 'rejected')");
                    table.ForeignKey(
                        name: "FK_approval_requests_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_approval_requests_decided_by",
                        column: x => x.decided_by,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_approval_requests_expert_id",
                        column: x => x.expert_id,
                        principalTable: "experts",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_approval_requests_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_approval_requests_submitted_by",
                        column: x => x.submitted_by,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "expert_availability",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    expert_id = table.Column<int>(type: "int", nullable: false),
                    space_id = table.Column<int>(type: "int", nullable: true),
                    weekday = table.Column<byte>(type: "tinyint", nullable: false),
                    start_time = table.Column<TimeOnly>(type: "time", nullable: false),
                    end_time = table.Column<TimeOnly>(type: "time", nullable: false),
                    mode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "space")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_expert_availability", x => x.id);
                    table.CheckConstraint("CK_expert_availability_end_after_start", "end_time > start_time");
                    table.CheckConstraint("CK_expert_availability_mode", "mode IN ('space', 'online')");
                    table.CheckConstraint("CK_expert_availability_weekday_rule", "weekday BETWEEN 0 AND 6");
                    table.ForeignKey(
                        name: "FK_expert_availability_expert_id",
                        column: x => x.expert_id,
                        principalTable: "experts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_expert_availability_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "favorite_experts",
                columns: table => new
                {
                    user_id = table.Column<int>(type: "int", nullable: false),
                    expert_id = table.Column<int>(type: "int", nullable: false),
                    saved_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_favorite_experts", x => new { x.user_id, x.expert_id });
                    table.ForeignKey(
                        name: "FK_favorite_experts_expert_id",
                        column: x => x.expert_id,
                        principalTable: "experts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_favorite_experts_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "coupons",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    offer_id = table.Column<int>(type: "int", nullable: false),
                    code = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "unused"),
                    expires_at = table.Column<DateOnly>(type: "date", nullable: true),
                    used_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_coupons", x => x.id);
                    table.CheckConstraint("CK_coupons_status", "status IN ('unused', 'used', 'expired', 'void')");
                    table.ForeignKey(
                        name: "FK_coupons_offer_id",
                        column: x => x.offer_id,
                        principalTable: "offers",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_coupons_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "space_services",
                columns: table => new
                {
                    space_id = table.Column<int>(type: "int", nullable: false),
                    service_id = table.Column<int>(type: "int", nullable: false),
                    price = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false, defaultValue: 0m)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_space_services", x => new { x.space_id, x.service_id });
                    table.CheckConstraint("CK_space_services_price_rule", "price >= 0");
                    table.ForeignKey(
                        name: "FK_space_services_service_id",
                        column: x => x.service_id,
                        principalTable: "services",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_space_services_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "expert_skills",
                columns: table => new
                {
                    expert_id = table.Column<int>(type: "int", nullable: false),
                    skill_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_expert_skills", x => new { x.expert_id, x.skill_id });
                    table.ForeignKey(
                        name: "FK_expert_skills_expert_id",
                        column: x => x.expert_id,
                        principalTable: "experts",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_expert_skills_skill_id",
                        column: x => x.skill_id,
                        principalTable: "skills",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "messages",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    thread_id = table.Column<int>(type: "int", nullable: false),
                    sender_id = table.Column<int>(type: "int", nullable: false),
                    body = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    sent_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_messages", x => x.id);
                    table.ForeignKey(
                        name: "FK_messages_sender_id",
                        column: x => x.sender_id,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_messages_thread_id",
                        column: x => x.thread_id,
                        principalTable: "threads",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "thread_participants",
                columns: table => new
                {
                    thread_id = table.Column<int>(type: "int", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    last_read_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_thread_participants", x => new { x.thread_id, x.user_id });
                    table.ForeignKey(
                        name: "FK_thread_participants_thread_id",
                        column: x => x.thread_id,
                        principalTable: "threads",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_thread_participants_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "meeting_attendees",
                columns: table => new
                {
                    meeting_id = table.Column<int>(type: "int", nullable: false),
                    email = table.Column<string>(type: "varchar(150)", unicode: false, maxLength: 150, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_meeting_attendees", x => new { x.meeting_id, x.email });
                    table.ForeignKey(
                        name: "FK_meeting_attendees_meeting_id",
                        column: x => x.meeting_id,
                        principalTable: "meetings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "approval_documents",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    approval_id = table.Column<int>(type: "int", nullable: false),
                    file_name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    mime_type = table.Column<string>(type: "varchar(60)", unicode: false, maxLength: 60, nullable: true),
                    size_bytes = table.Column<int>(type: "int", nullable: true),
                    storage_url = table.Column<string>(type: "varchar(300)", unicode: false, maxLength: 300, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_approval_documents", x => x.id);
                    table.ForeignKey(
                        name: "FK_approval_documents_approval_id",
                        column: x => x.approval_id,
                        principalTable: "approval_requests",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "bookings",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    company_id = table.Column<int>(type: "int", nullable: true),
                    booked_by = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    payer = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "user"),
                    coupon_id = table.Column<int>(type: "int", nullable: true),
                    discount_amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    space_id = table.Column<int>(type: "int", nullable: false),
                    booking_date = table.Column<DateOnly>(type: "date", nullable: false),
                    duration_type = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "daily"),
                    start_time = table.Column<TimeOnly>(type: "time", nullable: true),
                    end_time = table.Column<TimeOnly>(type: "time", nullable: true),
                    people = table.Column<int>(type: "int", nullable: true),
                    status = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false, defaultValue: "pending"),
                    base_fee = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    service_fee = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    addons_fee = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    total_fee = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    owner_commission = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    payment_status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "unpaid"),
                    payment_method = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    cancel_penalty = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    approved_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    pay_by = table.Column<DateTime>(type: "datetime2", nullable: true),
                    paid_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bookings", x => x.id);
                    table.CheckConstraint("CK_bookings_addons_fee_rule", "addons_fee >= 0");
                    table.CheckConstraint("CK_bookings_base_fee_rule", "base_fee >= 0");
                    table.CheckConstraint("CK_bookings_company_bills_by_invoice", "company_id IS NULL OR payment_method IS NULL OR payment_method = 'invoice'");
                    table.CheckConstraint("CK_bookings_discount_amount_rule", "discount_amount >= 0");
                    table.CheckConstraint("CK_bookings_duration_type", "duration_type IN ('daily', 'hourly')");
                    table.CheckConstraint("CK_bookings_end_after_start", "end_time IS NULL OR end_time > start_time");
                    table.CheckConstraint("CK_bookings_payer", "payer IN ('user', 'company')");
                    table.CheckConstraint("CK_bookings_payment_method", "payment_method IN ('wallet', 'invoice')");
                    table.CheckConstraint("CK_bookings_payment_status", "payment_status IN ('unpaid', 'paid', 'invoiced', 'refunded')");
                    table.CheckConstraint("CK_bookings_service_fee_rule", "service_fee >= 0");
                    table.CheckConstraint("CK_bookings_status", "status IN ('pending', 'approved', 'confirmed', 'completed', 'cancelled')");
                    table.CheckConstraint("CK_bookings_total_fee_rule", "total_fee >= 0");
                    table.ForeignKey(
                        name: "FK_bookings_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_bookings_coupon_id",
                        column: x => x.coupon_id,
                        principalTable: "coupons",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_bookings_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_bookings_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "consultations",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    company_id = table.Column<int>(type: "int", nullable: true),
                    booked_by = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    payer = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "user"),
                    coupon_id = table.Column<int>(type: "int", nullable: true),
                    discount_amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    expert_id = table.Column<int>(type: "int", nullable: false),
                    space_id = table.Column<int>(type: "int", nullable: true),
                    session_date = table.Column<DateOnly>(type: "date", nullable: false),
                    session_time = table.Column<TimeOnly>(type: "time", nullable: false),
                    mode = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "online"),
                    topic = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    status = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false, defaultValue: "requested"),
                    base_fee = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    service_fee = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    expert_commission = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, defaultValue: 0m),
                    total_fee = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    payment_status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "unpaid"),
                    payment_method = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    approved_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    pay_by = table.Column<DateTime>(type: "datetime2", nullable: true),
                    paid_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_consultations", x => x.id);
                    table.CheckConstraint("CK_consultations_base_fee_rule", "base_fee >= 0");
                    table.CheckConstraint("CK_consultations_company_bills_by_invoice", "company_id IS NULL OR payment_method IS NULL OR payment_method = 'invoice'");
                    table.CheckConstraint("CK_consultations_discount_amount_rule", "discount_amount >= 0");
                    table.CheckConstraint("CK_consultations_mode", "mode IN ('space', 'online')");
                    table.CheckConstraint("CK_consultations_payer", "payer IN ('user', 'company')");
                    table.CheckConstraint("CK_consultations_payment_method", "payment_method IN ('wallet', 'invoice')");
                    table.CheckConstraint("CK_consultations_payment_status", "payment_status IN ('unpaid', 'paid', 'invoiced', 'refunded')");
                    table.CheckConstraint("CK_consultations_status", "status IN ('requested', 'approved', 'confirmed', 'completed', 'declined', 'cancelled')");
                    table.CheckConstraint("CK_consultations_total_fee_rule", "total_fee >= 0");
                    table.ForeignKey(
                        name: "FK_consultations_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_consultations_coupon_id",
                        column: x => x.coupon_id,
                        principalTable: "coupons",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_consultations_expert_id",
                        column: x => x.expert_id,
                        principalTable: "experts",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_consultations_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_consultations_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "booking_services",
                columns: table => new
                {
                    booking_id = table.Column<int>(type: "int", nullable: false),
                    service_id = table.Column<int>(type: "int", nullable: false),
                    price = table.Column<decimal>(type: "decimal(6,2)", precision: 6, scale: 2, nullable: false, defaultValue: 0m)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_services", x => new { x.booking_id, x.service_id });
                    table.ForeignKey(
                        name: "FK_booking_services_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_booking_services_service_id",
                        column: x => x.service_id,
                        principalTable: "services",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "booking_units",
                columns: table => new
                {
                    booking_id = table.Column<int>(type: "int", nullable: false),
                    unit_id = table.Column<int>(type: "int", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_booking_units", x => new { x.booking_id, x.unit_id });
                    table.ForeignKey(
                        name: "FK_booking_units_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_booking_units_unit_id",
                        column: x => x.unit_id,
                        principalTable: "units",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "service_requests",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    booking_id = table.Column<int>(type: "int", nullable: false),
                    unit_id = table.Column<int>(type: "int", nullable: false),
                    service_id = table.Column<int>(type: "int", nullable: false),
                    note = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "open"),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_service_requests", x => x.id);
                    table.CheckConstraint("CK_service_requests_status", "status IN ('open', 'progress', 'done')");
                    table.ForeignKey(
                        name: "FK_service_requests_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_service_requests_service_id",
                        column: x => x.service_id,
                        principalTable: "services",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_service_requests_unit_id",
                        column: x => x.unit_id,
                        principalTable: "units",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "notifications",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    booking_id = table.Column<int>(type: "int", nullable: true),
                    consultation_id = table.Column<int>(type: "int", nullable: true),
                    type = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    title = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    body = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: false),
                    href = table.Column<string>(type: "varchar(200)", unicode: false, maxLength: 200, nullable: true),
                    is_read = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_notifications", x => x.id);
                    table.CheckConstraint("CK_notifications_type", "type IN ('request', 'approved', 'declined', 'paid', 'cancelled', 'expired')");
                    table.ForeignKey(
                        name: "FK_notifications_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_notifications_consultation_id",
                        column: x => x.consultation_id,
                        principalTable: "consultations",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_notifications_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "points_ledger",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    booking_id = table.Column<int>(type: "int", nullable: true),
                    consultation_id = table.Column<int>(type: "int", nullable: true),
                    offer_id = table.Column<int>(type: "int", nullable: true),
                    points = table.Column<int>(type: "int", nullable: false),
                    reason = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_points_ledger", x => x.id);
                    table.CheckConstraint("CK_points_ledger_reason", "reason IN ('earn', 'redeem', 'expire', 'adjust')");
                    table.ForeignKey(
                        name: "FK_points_ledger_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_points_ledger_consultation_id",
                        column: x => x.consultation_id,
                        principalTable: "consultations",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_points_ledger_offer_id",
                        column: x => x.offer_id,
                        principalTable: "offers",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_points_ledger_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "reviews",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    author_id = table.Column<int>(type: "int", nullable: false),
                    booking_id = table.Column<int>(type: "int", nullable: true),
                    consultation_id = table.Column<int>(type: "int", nullable: true),
                    rating = table.Column<byte>(type: "tinyint", nullable: false),
                    tags = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    comment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_reviews", x => x.id);
                    table.CheckConstraint("CK_reviews_one_target", "(booking_id IS NULL AND consultation_id IS NOT NULL) OR (booking_id IS NOT NULL AND consultation_id IS NULL)");
                    table.CheckConstraint("CK_reviews_rating_rule", "rating BETWEEN 1 AND 5");
                    table.ForeignKey(
                        name: "FK_reviews_author_id",
                        column: x => x.author_id,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_reviews_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_reviews_consultation_id",
                        column: x => x.consultation_id,
                        principalTable: "consultations",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "wallet_transactions",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    booking_id = table.Column<int>(type: "int", nullable: true),
                    consultation_id = table.Column<int>(type: "int", nullable: true),
                    type = table.Column<string>(type: "nvarchar(15)", maxLength: 15, nullable: false),
                    amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    method = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: true),
                    description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_wallet_transactions", x => x.id)
                        .Annotation("SqlServer:Clustered", false);
                    table.CheckConstraint("CK_wallet_transactions_method", "method IN ('wallet', 'transfer', 'card')");
                    table.CheckConstraint("CK_wallet_transactions_type", "type IN ('topup', 'booking', 'consultation', 'refund', 'payout', 'adjustment')");
                    table.ForeignKey(
                        name: "FK_wallet_transactions_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_wallet_transactions_consultation_id",
                        column: x => x.consultation_id,
                        principalTable: "consultations",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_wallet_transactions_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_users_company_id",
                table: "users",
                column: "company_id");

            migrationBuilder.AddCheckConstraint(
                name: "CK_users_role",
                table: "users",
                sql: "role IN ('user', 'expert', 'owner', 'company', 'admin')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_users_status",
                table: "users",
                sql: "status IN ('active', 'pending', 'suspended')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_spaces_daily_price_rule",
                table: "spaces",
                sql: "daily_price >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_spaces_hourly_price_rule",
                table: "spaces",
                sql: "hourly_price >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_spaces_status",
                table: "spaces",
                sql: "status IN ('pending', 'active', 'paused', 'rejected')");

            migrationBuilder.CreateIndex(
                name: "UQ_amenities_code",
                table: "amenities",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_approval_documents_approval_id",
                table: "approval_documents",
                column: "approval_id");

            migrationBuilder.CreateIndex(
                name: "IX_approval_requests_company_id",
                table: "approval_requests",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_approval_requests_decided_by",
                table: "approval_requests",
                column: "decided_by");

            migrationBuilder.CreateIndex(
                name: "IX_approval_requests_expert_id",
                table: "approval_requests",
                column: "expert_id");

            migrationBuilder.CreateIndex(
                name: "IX_approval_requests_space_id",
                table: "approval_requests",
                column: "space_id");

            migrationBuilder.CreateIndex(
                name: "IX_approval_requests_submitted_by",
                table: "approval_requests",
                column: "submitted_by");

            migrationBuilder.CreateIndex(
                name: "IX_approval_status",
                table: "approval_requests",
                columns: new[] { "status", "submitted_at" });

            migrationBuilder.CreateIndex(
                name: "IX_audit_log_actor_id",
                table: "audit_log",
                column: "actor_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_services_service_id",
                table: "booking_services",
                column: "service_id");

            migrationBuilder.CreateIndex(
                name: "IX_booking_units_unit_id",
                table: "booking_units",
                column: "unit_id");

            migrationBuilder.CreateIndex(
                name: "IX_bookings_company_id",
                table: "bookings",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_bookings_coupon_id",
                table: "bookings",
                column: "coupon_id");

            migrationBuilder.CreateIndex(
                name: "IX_bookings_payby",
                table: "bookings",
                column: "pay_by",
                filter: "[status] = 'approved'");

            migrationBuilder.CreateIndex(
                name: "IX_bookings_space_date",
                table: "bookings",
                columns: new[] { "space_id", "booking_date" })
                .Annotation("SqlServer:Include", new[] { "status" });

            migrationBuilder.CreateIndex(
                name: "IX_bookings_user_status",
                table: "bookings",
                columns: new[] { "user_id", "status" });

            migrationBuilder.CreateIndex(
                name: "UQ_companies_tax_id",
                table: "companies",
                column: "tax_id",
                unique: true,
                filter: "[tax_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_company_members_user_id",
                table: "company_members",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "UQ_company_members_company_id_email",
                table: "company_members",
                columns: new[] { "company_id", "email" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_consultations_company_id",
                table: "consultations",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_consultations_coupon_id",
                table: "consultations",
                column: "coupon_id");

            migrationBuilder.CreateIndex(
                name: "IX_consultations_expert_date",
                table: "consultations",
                columns: new[] { "expert_id", "session_date" });

            migrationBuilder.CreateIndex(
                name: "IX_consultations_space_id",
                table: "consultations",
                column: "space_id");

            migrationBuilder.CreateIndex(
                name: "IX_consultations_user_id",
                table: "consultations",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "UX_consultations_expert_slot",
                table: "consultations",
                columns: new[] { "expert_id", "session_date", "session_time" },
                unique: true,
                filter: "[status] IN ('requested', 'approved', 'confirmed', 'completed')");

            migrationBuilder.CreateIndex(
                name: "IX_coupons_offer_id",
                table: "coupons",
                column: "offer_id");

            migrationBuilder.CreateIndex(
                name: "IX_coupons_user_id",
                table: "coupons",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "UQ_coupons_code",
                table: "coupons",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_expert_availability_expert_id",
                table: "expert_availability",
                column: "expert_id");

            migrationBuilder.CreateIndex(
                name: "IX_expert_availability_space_id",
                table: "expert_availability",
                column: "space_id");

            migrationBuilder.CreateIndex(
                name: "IX_expert_skills_skill_id",
                table: "expert_skills",
                column: "skill_id");

            migrationBuilder.CreateIndex(
                name: "IX_experts_home_space_id",
                table: "experts",
                column: "home_space_id");

            migrationBuilder.CreateIndex(
                name: "UQ_experts_user_id",
                table: "experts",
                column: "user_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_favorite_experts_expert_id",
                table: "favorite_experts",
                column: "expert_id");

            migrationBuilder.CreateIndex(
                name: "IX_favorite_spaces_space_id",
                table: "favorite_spaces",
                column: "space_id");

            migrationBuilder.CreateIndex(
                name: "IX_meetings_company_id",
                table: "meetings",
                column: "company_id");

            migrationBuilder.CreateIndex(
                name: "IX_meetings_created_by",
                table: "meetings",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_messages_sender_id",
                table: "messages",
                column: "sender_id");

            migrationBuilder.CreateIndex(
                name: "IX_messages_thread_id",
                table: "messages",
                column: "thread_id");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_booking_id",
                table: "notifications",
                column: "booking_id");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_consultation_id",
                table: "notifications",
                column: "consultation_id");

            migrationBuilder.CreateIndex(
                name: "IX_notifications_user_id",
                table: "notifications",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_offers_space_id",
                table: "offers",
                column: "space_id");

            migrationBuilder.CreateIndex(
                name: "UQ_offers_code",
                table: "offers",
                column: "code",
                unique: true,
                filter: "[code] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_payouts_user_id",
                table: "payouts",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_points_ledger_booking_id",
                table: "points_ledger",
                column: "booking_id");

            migrationBuilder.CreateIndex(
                name: "IX_points_ledger_consultation_id",
                table: "points_ledger",
                column: "consultation_id");

            migrationBuilder.CreateIndex(
                name: "IX_points_ledger_offer_id",
                table: "points_ledger",
                column: "offer_id");

            migrationBuilder.CreateIndex(
                name: "IX_points_user",
                table: "points_ledger",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_reviews_author_id",
                table: "reviews",
                column: "author_id");

            migrationBuilder.CreateIndex(
                name: "UQ_reviews_booking_id",
                table: "reviews",
                column: "booking_id",
                unique: true,
                filter: "[booking_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "UQ_reviews_consultation_id",
                table: "reviews",
                column: "consultation_id",
                unique: true,
                filter: "[consultation_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_service_requests_booking_id",
                table: "service_requests",
                column: "booking_id");

            migrationBuilder.CreateIndex(
                name: "IX_service_requests_service_id",
                table: "service_requests",
                column: "service_id");

            migrationBuilder.CreateIndex(
                name: "IX_service_requests_unit_id",
                table: "service_requests",
                column: "unit_id");

            migrationBuilder.CreateIndex(
                name: "UQ_services_code",
                table: "services",
                column: "code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "UQ_skills_name",
                table: "skills",
                column: "name",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_space_amenities_amenity_id",
                table: "space_amenities",
                column: "amenity_id");

            migrationBuilder.CreateIndex(
                name: "IX_space_services_service_id",
                table: "space_services",
                column: "service_id");

            migrationBuilder.CreateIndex(
                name: "IX_support_tickets_user_id",
                table: "support_tickets",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_thread_participants_user_id",
                table: "thread_participants",
                column: "user_id");

            migrationBuilder.CreateIndex(
                name: "IX_threads_space_id",
                table: "threads",
                column: "space_id");

            migrationBuilder.CreateIndex(
                name: "UQ_units_space_id_code",
                table: "units",
                columns: new[] { "space_id", "code" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "CIX_wallet_transactions",
                table: "wallet_transactions",
                columns: new[] { "user_id", "created_at" })
                .Annotation("SqlServer:Clustered", true);

            migrationBuilder.CreateIndex(
                name: "IX_wallet_transactions_booking_id",
                table: "wallet_transactions",
                column: "booking_id");

            migrationBuilder.CreateIndex(
                name: "IX_wallet_transactions_consultation_id",
                table: "wallet_transactions",
                column: "consultation_id");

            migrationBuilder.AddForeignKey(
                name: "FK_users_company_id",
                table: "users",
                column: "company_id",
                principalTable: "companies",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_users_company_id",
                table: "users");

            migrationBuilder.DropTable(
                name: "approval_documents");

            migrationBuilder.DropTable(
                name: "audit_log");

            migrationBuilder.DropTable(
                name: "booking_services");

            migrationBuilder.DropTable(
                name: "booking_units");

            migrationBuilder.DropTable(
                name: "company_members");

            migrationBuilder.DropTable(
                name: "expert_availability");

            migrationBuilder.DropTable(
                name: "expert_skills");

            migrationBuilder.DropTable(
                name: "favorite_experts");

            migrationBuilder.DropTable(
                name: "favorite_spaces");

            migrationBuilder.DropTable(
                name: "meeting_attendees");

            migrationBuilder.DropTable(
                name: "messages");

            migrationBuilder.DropTable(
                name: "notifications");

            migrationBuilder.DropTable(
                name: "payouts");

            migrationBuilder.DropTable(
                name: "points_ledger");

            migrationBuilder.DropTable(
                name: "reviews");

            migrationBuilder.DropTable(
                name: "service_requests");

            migrationBuilder.DropTable(
                name: "settings");

            migrationBuilder.DropTable(
                name: "space_amenities");

            migrationBuilder.DropTable(
                name: "space_services");

            migrationBuilder.DropTable(
                name: "support_tickets");

            migrationBuilder.DropTable(
                name: "thread_participants");

            migrationBuilder.DropTable(
                name: "user_preferences");

            migrationBuilder.DropTable(
                name: "wallet_transactions");

            migrationBuilder.DropTable(
                name: "approval_requests");

            migrationBuilder.DropTable(
                name: "skills");

            migrationBuilder.DropTable(
                name: "meetings");

            migrationBuilder.DropTable(
                name: "units");

            migrationBuilder.DropTable(
                name: "amenities");

            migrationBuilder.DropTable(
                name: "services");

            migrationBuilder.DropTable(
                name: "threads");

            migrationBuilder.DropTable(
                name: "bookings");

            migrationBuilder.DropTable(
                name: "consultations");

            migrationBuilder.DropTable(
                name: "companies");

            migrationBuilder.DropTable(
                name: "coupons");

            migrationBuilder.DropTable(
                name: "experts");

            migrationBuilder.DropTable(
                name: "offers");

            migrationBuilder.DropIndex(
                name: "IX_users_company_id",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "CK_users_role",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "CK_users_status",
                table: "users");

            migrationBuilder.DropCheckConstraint(
                name: "CK_spaces_daily_price_rule",
                table: "spaces");

            migrationBuilder.DropCheckConstraint(
                name: "CK_spaces_hourly_price_rule",
                table: "spaces");

            migrationBuilder.DropCheckConstraint(
                name: "CK_spaces_status",
                table: "spaces");

            migrationBuilder.DropColumn(
                name: "company_id",
                table: "users");

            migrationBuilder.AddCheckConstraint(
                name: "CK_users_role",
                table: "users",
                sql: "[role] IN ('user', 'expert', 'owner', 'company', 'admin')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_users_status",
                table: "users",
                sql: "[status] IN ('active', 'pending', 'suspended')");

            migrationBuilder.CreateIndex(
                name: "IX_spaces_status",
                table: "spaces",
                column: "status");

            migrationBuilder.AddCheckConstraint(
                name: "CK_spaces_daily_price_rule",
                table: "spaces",
                sql: "[daily_price] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_spaces_hourly_price_rule",
                table: "spaces",
                sql: "[hourly_price] >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_spaces_status",
                table: "spaces",
                sql: "[status] IN ('pending', 'active', 'paused', 'rejected')");
        }
    }
}
