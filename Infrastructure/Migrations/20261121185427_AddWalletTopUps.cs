using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddWalletTopUps : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "wallet_top_up_id",
                table: "wallet_transactions",
                type: "int",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "wallet_top_ups",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    method = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "transfer"),
                    reference = table.Column<string>(type: "varchar(100)", unicode: false, maxLength: 100, nullable: false),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "requested"),
                    resolved_by = table.Column<int>(type: "int", nullable: true),
                    requested_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    resolved_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_wallet_top_ups", x => x.id);
                    table.CheckConstraint("CK_wallet_top_ups_amount", "[amount] > 0");
                    table.CheckConstraint("CK_wallet_top_ups_method", "[method] = 'transfer'");
                    table.CheckConstraint("CK_wallet_top_ups_status", "[status] IN ('requested', 'approved', 'rejected')");
                    table.ForeignKey(
                        name: "FK_wallet_top_ups_users_resolved_by",
                        column: x => x.resolved_by,
                        principalTable: "users",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_wallet_top_ups_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_wallet_transactions_wallet_top_up_id",
                table: "wallet_transactions",
                column: "wallet_top_up_id",
                unique: true,
                filter: "[wallet_top_up_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_wallet_top_ups_reference",
                table: "wallet_top_ups",
                column: "reference",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_wallet_top_ups_resolved_by",
                table: "wallet_top_ups",
                column: "resolved_by");

            migrationBuilder.CreateIndex(
                name: "IX_wallet_top_ups_status",
                table: "wallet_top_ups",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_wallet_top_ups_user_id_requested_at",
                table: "wallet_top_ups",
                columns: new[] { "user_id", "requested_at" });

            migrationBuilder.AddForeignKey(
                name: "FK_wallet_transactions_wallet_top_up_id",
                table: "wallet_transactions",
                column: "wallet_top_up_id",
                principalTable: "wallet_top_ups",
                principalColumn: "id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_wallet_transactions_wallet_top_up_id",
                table: "wallet_transactions");

            migrationBuilder.DropTable(
                name: "wallet_top_ups");

            migrationBuilder.DropIndex(
                name: "IX_wallet_transactions_wallet_top_up_id",
                table: "wallet_transactions");

            migrationBuilder.DropColumn(
                name: "wallet_top_up_id",
                table: "wallet_transactions");
        }
    }
}
