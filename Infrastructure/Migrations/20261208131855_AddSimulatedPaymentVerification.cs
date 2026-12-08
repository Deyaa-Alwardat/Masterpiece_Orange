using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSimulatedPaymentVerification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "simulated_payment_verifications",
                columns: table => new
                {
                    payment_id = table.Column<int>(type: "int", nullable: false),
                    request_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    nonce = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    code_hash = table.Column<byte[]>(type: "varbinary(32)", maxLength: 32, nullable: true),
                    protected_demo_code = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    masked_account = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    outcome = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    status = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    attempts = table.Column<int>(type: "int", nullable: false),
                    resends = table.Column<int>(type: "int", nullable: false),
                    expires_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    next_send_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    verified_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_simulated_payment_verifications", x => x.payment_id);
                    table.CheckConstraint("CK_demo_verify_attempts", "[attempts] BETWEEN 0 AND 5 AND [resends] BETWEEN 0 AND 2");
                    table.CheckConstraint("CK_demo_verify_outcome", "[outcome] IN ('succeeded','failed')");
                    table.CheckConstraint("CK_demo_verify_status", "[status] IN ('active','details','consumed','locked')");
                    table.ForeignKey(
                        name: "FK_simulated_payment_verifications_simulated_payments_payment_id",
                        column: x => x.payment_id,
                        principalTable: "simulated_payments",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "simulated_payment_verifications");
        }
    }
}
