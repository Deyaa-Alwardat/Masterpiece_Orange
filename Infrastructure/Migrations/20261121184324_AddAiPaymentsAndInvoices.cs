using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddAiPaymentsAndInvoices : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ai_queries",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    purpose = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    prompt = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    input_json = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    provider = table.Column<string>(type: "varchar(60)", unicode: false, maxLength: 60, nullable: true),
                    model = table.Column<string>(type: "varchar(80)", unicode: false, maxLength: 80, nullable: true),
                    status = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false, defaultValue: "queued"),
                    error = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    completed_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_queries", x => x.id);
                    table.CheckConstraint("CK_ai_queries_status", "[status] IN ('queued', 'running', 'completed', 'failed')");
                    table.ForeignKey(
                        name: "FK_ai_queries_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "company_invoices",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    company_id = table.Column<int>(type: "int", nullable: false),
                    invoice_number = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    period_start = table.Column<DateOnly>(type: "date", nullable: false),
                    period_end = table.Column<DateOnly>(type: "date", nullable: false),
                    currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false, defaultValue: "JOD"),
                    total = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "draft"),
                    issued_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    due_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    paid_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_company_invoices", x => x.id);
                    table.CheckConstraint("CK_company_invoices_period", "[period_end] > [period_start]");
                    table.CheckConstraint("CK_company_invoices_status", "[status] IN ('draft', 'issued', 'paid', 'overdue', 'cancelled')");
                    table.CheckConstraint("CK_company_invoices_total", "[total] >= 0");
                    table.ForeignKey(
                        name: "FK_company_invoices_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "subscription_plans",
                columns: table => new
                {
                    code = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    name = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    price = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false, defaultValue: "JOD"),
                    billing_interval = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "month"),
                    is_active = table.Column<bool>(type: "bit", nullable: false, defaultValue: true),
                    features_json = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subscription_plans", x => x.code);
                    table.CheckConstraint("CK_subscription_plans_price", "[price] >= 0");
                });

            migrationBuilder.CreateTable(
                name: "ai_recommendations",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    query_id = table.Column<int>(type: "int", nullable: false),
                    space_id = table.Column<int>(type: "int", nullable: true),
                    expert_id = table.Column<int>(type: "int", nullable: true),
                    rank = table.Column<int>(type: "int", nullable: false),
                    score = table.Column<decimal>(type: "decimal(5,2)", precision: 5, scale: 2, nullable: false),
                    reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ai_recommendations", x => x.id);
                    table.CheckConstraint("CK_ai_recommendations_one_target", "([space_id] IS NULL AND [expert_id] IS NOT NULL) OR ([space_id] IS NOT NULL AND [expert_id] IS NULL)");
                    table.CheckConstraint("CK_ai_recommendations_rank", "[rank] > 0");
                    table.CheckConstraint("CK_ai_recommendations_score", "[score] BETWEEN 0 AND 100");
                    table.ForeignKey(
                        name: "FK_ai_recommendations_ai_queries_query_id",
                        column: x => x.query_id,
                        principalTable: "ai_queries",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_ai_recommendations_experts_expert_id",
                        column: x => x.expert_id,
                        principalTable: "experts",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_ai_recommendations_spaces_space_id",
                        column: x => x.space_id,
                        principalTable: "spaces",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "subscriptions",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: true),
                    company_id = table.Column<int>(type: "int", nullable: true),
                    plan_code = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    status = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false, defaultValue: "pending"),
                    provider = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    external_subscription_id = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    started_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    period_start = table.Column<DateTime>(type: "datetime2", nullable: false),
                    period_end = table.Column<DateTime>(type: "datetime2", nullable: false),
                    cancel_at_period_end = table.Column<bool>(type: "bit", nullable: false, defaultValue: false),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_subscriptions", x => x.id);
                    table.CheckConstraint("CK_subscriptions_one_owner", "([user_id] IS NULL AND [company_id] IS NOT NULL) OR ([user_id] IS NOT NULL AND [company_id] IS NULL)");
                    table.CheckConstraint("CK_subscriptions_period", "[period_end] > [period_start]");
                    table.CheckConstraint("CK_subscriptions_status", "[status] IN ('pending', 'trial', 'active', 'past_due', 'cancelled', 'expired')");
                    table.ForeignKey(
                        name: "FK_subscriptions_companies_company_id",
                        column: x => x.company_id,
                        principalTable: "companies",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_subscriptions_subscription_plans_plan_code",
                        column: x => x.plan_code,
                        principalTable: "subscription_plans",
                        principalColumn: "code");
                    table.ForeignKey(
                        name: "FK_subscriptions_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "company_invoice_lines",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    invoice_id = table.Column<int>(type: "int", nullable: false),
                    booking_id = table.Column<int>(type: "int", nullable: true),
                    consultation_id = table.Column<int>(type: "int", nullable: true),
                    subscription_id = table.Column<int>(type: "int", nullable: true),
                    description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_company_invoice_lines", x => x.id);
                    table.CheckConstraint("CK_company_invoice_lines_amount", "[amount] >= 0");
                    table.CheckConstraint("CK_company_invoice_lines_one_target", "(CASE WHEN [booking_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [consultation_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [subscription_id] IS NULL THEN 0 ELSE 1 END) = 1");
                    table.ForeignKey(
                        name: "FK_company_invoice_lines_bookings_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_company_invoice_lines_company_invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "company_invoices",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_company_invoice_lines_consultations_consultation_id",
                        column: x => x.consultation_id,
                        principalTable: "consultations",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_company_invoice_lines_subscriptions_subscription_id",
                        column: x => x.subscription_id,
                        principalTable: "subscriptions",
                        principalColumn: "id");
                });

            migrationBuilder.CreateTable(
                name: "payment_attempts",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    booking_id = table.Column<int>(type: "int", nullable: true),
                    consultation_id = table.Column<int>(type: "int", nullable: true),
                    invoice_id = table.Column<int>(type: "int", nullable: true),
                    subscription_id = table.Column<int>(type: "int", nullable: true),
                    provider = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    external_payment_id = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: true),
                    idempotency_key = table.Column<string>(type: "varchar(64)", unicode: false, maxLength: 64, nullable: false),
                    amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    currency = table.Column<string>(type: "varchar(3)", unicode: false, maxLength: 3, nullable: false, defaultValue: "JOD"),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "pending"),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    updated_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    completed_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_payment_attempts", x => x.id);
                    table.CheckConstraint("CK_payment_attempts_amount", "[amount] > 0");
                    table.CheckConstraint("CK_payment_attempts_one_target", "(CASE WHEN [booking_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [consultation_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [invoice_id] IS NULL THEN 0 ELSE 1 END + CASE WHEN [subscription_id] IS NULL THEN 0 ELSE 1 END) = 1");
                    table.CheckConstraint("CK_payment_attempts_status", "[status] IN ('pending', 'succeeded', 'failed', 'cancelled', 'refunded')");
                    table.ForeignKey(
                        name: "FK_payment_attempts_bookings_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_payment_attempts_company_invoices_invoice_id",
                        column: x => x.invoice_id,
                        principalTable: "company_invoices",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_payment_attempts_consultations_consultation_id",
                        column: x => x.consultation_id,
                        principalTable: "consultations",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_payment_attempts_subscriptions_subscription_id",
                        column: x => x.subscription_id,
                        principalTable: "subscriptions",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_payment_attempts_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_ai_queries_user_id_created_at",
                table: "ai_queries",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_ai_recommendations_expert_id",
                table: "ai_recommendations",
                column: "expert_id");

            migrationBuilder.CreateIndex(
                name: "IX_ai_recommendations_query_id_rank",
                table: "ai_recommendations",
                columns: new[] { "query_id", "rank" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_ai_recommendations_space_id",
                table: "ai_recommendations",
                column: "space_id");

            migrationBuilder.CreateIndex(
                name: "IX_company_invoice_lines_booking_id",
                table: "company_invoice_lines",
                column: "booking_id",
                unique: true,
                filter: "[booking_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_company_invoice_lines_consultation_id",
                table: "company_invoice_lines",
                column: "consultation_id",
                unique: true,
                filter: "[consultation_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_company_invoice_lines_invoice_id",
                table: "company_invoice_lines",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_company_invoice_lines_subscription_id",
                table: "company_invoice_lines",
                column: "subscription_id",
                unique: true,
                filter: "[subscription_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_company_invoices_company_id_period_start",
                table: "company_invoices",
                columns: new[] { "company_id", "period_start" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_company_invoices_invoice_number",
                table: "company_invoices",
                column: "invoice_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_attempts_booking_id",
                table: "payment_attempts",
                column: "booking_id");

            migrationBuilder.CreateIndex(
                name: "IX_payment_attempts_consultation_id",
                table: "payment_attempts",
                column: "consultation_id");

            migrationBuilder.CreateIndex(
                name: "IX_payment_attempts_idempotency_key",
                table: "payment_attempts",
                column: "idempotency_key",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_payment_attempts_invoice_id",
                table: "payment_attempts",
                column: "invoice_id");

            migrationBuilder.CreateIndex(
                name: "IX_payment_attempts_provider_external_payment_id",
                table: "payment_attempts",
                columns: new[] { "provider", "external_payment_id" },
                unique: true,
                filter: "[external_payment_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_payment_attempts_subscription_id",
                table: "payment_attempts",
                column: "subscription_id");

            migrationBuilder.CreateIndex(
                name: "IX_payment_attempts_user_id_created_at",
                table: "payment_attempts",
                columns: new[] { "user_id", "created_at" });

            migrationBuilder.CreateIndex(
                name: "IX_subscriptions_company_id_status",
                table: "subscriptions",
                columns: new[] { "company_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_subscriptions_plan_code",
                table: "subscriptions",
                column: "plan_code");

            migrationBuilder.CreateIndex(
                name: "IX_subscriptions_provider_external_subscription_id",
                table: "subscriptions",
                columns: new[] { "provider", "external_subscription_id" },
                unique: true,
                filter: "[external_subscription_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_subscriptions_user_id_status",
                table: "subscriptions",
                columns: new[] { "user_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ai_recommendations");

            migrationBuilder.DropTable(
                name: "company_invoice_lines");

            migrationBuilder.DropTable(
                name: "payment_attempts");

            migrationBuilder.DropTable(
                name: "ai_queries");

            migrationBuilder.DropTable(
                name: "company_invoices");

            migrationBuilder.DropTable(
                name: "subscriptions");

            migrationBuilder.DropTable(
                name: "subscription_plans");
        }
    }
}
