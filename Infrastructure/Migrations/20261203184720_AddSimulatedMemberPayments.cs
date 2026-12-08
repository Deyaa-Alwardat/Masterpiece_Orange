using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSimulatedMemberPayments : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "simulated_payments",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    request_id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    security_stamp = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    provider = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    status = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    booking_id = table.Column<int>(type: "int", nullable: true),
                    consultation_id = table.Column<int>(type: "int", nullable: true),
                    target_version = table.Column<byte[]>(type: "varbinary(8)", maxLength: 8, nullable: true),
                    wallet_transaction_id = table.Column<int>(type: "int", nullable: true),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    expires_at = table.Column<DateTime>(type: "datetime2", nullable: false),
                    completed_at = table.Column<DateTime>(type: "datetime2", nullable: true),
                    row_version = table.Column<byte[]>(type: "rowversion", rowVersion: true, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_simulated_payments", x => x.id);
                    table.CheckConstraint("CK_simulated_payment_amount", "[amount] BETWEEN 1 AND 2000");
                    table.CheckConstraint("CK_simulated_payment_provider", "[provider] IN ('card','orange_money','cliq')");
                    table.CheckConstraint("CK_simulated_payment_result", "([status]='pending' AND [completed_at] IS NULL AND [wallet_transaction_id] IS NULL) OR ([status]='succeeded' AND [completed_at] IS NOT NULL AND [wallet_transaction_id] IS NOT NULL) OR ([status] IN ('failed','cancelled','expired') AND [completed_at] IS NOT NULL AND [wallet_transaction_id] IS NULL)");
                    table.CheckConstraint("CK_simulated_payment_status", "[status] IN ('pending','succeeded','failed','cancelled','expired')");
                    table.CheckConstraint("CK_simulated_payment_target", "[booking_id] IS NULL OR [consultation_id] IS NULL");
                    table.ForeignKey(
                        name: "FK_simulated_payments_bookings_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_simulated_payments_consultations_consultation_id",
                        column: x => x.consultation_id,
                        principalTable: "consultations",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_simulated_payments_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_simulated_payments_wallet_transactions_wallet_transaction_id",
                        column: x => x.wallet_transaction_id,
                        principalTable: "wallet_transactions",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_simulated_payments_booking_id",
                table: "simulated_payments",
                column: "booking_id");

            migrationBuilder.CreateIndex(
                name: "IX_simulated_payments_consultation_id",
                table: "simulated_payments",
                column: "consultation_id");

            migrationBuilder.CreateIndex(
                name: "IX_simulated_payments_user_id_request_id",
                table: "simulated_payments",
                columns: new[] { "user_id", "request_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_simulated_payments_wallet_transaction_id",
                table: "simulated_payments",
                column: "wallet_transaction_id",
                unique: true,
                filter: "[wallet_transaction_id] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "simulated_payments");
        }
    }
}
