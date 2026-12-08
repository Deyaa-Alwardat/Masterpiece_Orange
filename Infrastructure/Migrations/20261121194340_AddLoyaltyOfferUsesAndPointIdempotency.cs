using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddLoyaltyOfferUsesAndPointIdempotency : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_points_ledger_booking_id",
                table: "points_ledger");

            migrationBuilder.DropIndex(
                name: "IX_points_ledger_consultation_id",
                table: "points_ledger");

            migrationBuilder.CreateTable(
                name: "offer_uses",
                columns: table => new
                {
                    id = table.Column<int>(type: "int", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    user_id = table.Column<int>(type: "int", nullable: false),
                    offer_id = table.Column<int>(type: "int", nullable: false),
                    coupon_id = table.Column<int>(type: "int", nullable: true),
                    booking_id = table.Column<int>(type: "int", nullable: true),
                    consultation_id = table.Column<int>(type: "int", nullable: true),
                    code = table.Column<string>(type: "varchar(30)", unicode: false, maxLength: 30, nullable: false),
                    discount_amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                    status = table.Column<string>(type: "nvarchar(10)", maxLength: 10, nullable: false, defaultValue: "used"),
                    created_at = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                    released_at = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_offer_uses", x => x.id);
                    table.CheckConstraint("CK_offer_uses_discount", "[discount_amount] > 0");
                    table.CheckConstraint("CK_offer_uses_one_target", "([booking_id] IS NULL AND [consultation_id] IS NOT NULL) OR ([booking_id] IS NOT NULL AND [consultation_id] IS NULL)");
                    table.CheckConstraint("CK_offer_uses_status", "[status] IN ('used', 'released')");
                    table.ForeignKey(
                        name: "FK_offer_uses_bookings_booking_id",
                        column: x => x.booking_id,
                        principalTable: "bookings",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_offer_uses_consultations_consultation_id",
                        column: x => x.consultation_id,
                        principalTable: "consultations",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_offer_uses_coupons_coupon_id",
                        column: x => x.coupon_id,
                        principalTable: "coupons",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_offer_uses_offers_offer_id",
                        column: x => x.offer_id,
                        principalTable: "offers",
                        principalColumn: "id");
                    table.ForeignKey(
                        name: "FK_offer_uses_users_user_id",
                        column: x => x.user_id,
                        principalTable: "users",
                        principalColumn: "id");
                });

            migrationBuilder.CreateIndex(
                name: "IX_points_ledger_booking_id_reason",
                table: "points_ledger",
                columns: new[] { "booking_id", "reason" },
                unique: true,
                filter: "[booking_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_points_ledger_consultation_id_reason",
                table: "points_ledger",
                columns: new[] { "consultation_id", "reason" },
                unique: true,
                filter: "[consultation_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_offer_uses_booking_id",
                table: "offer_uses",
                column: "booking_id",
                unique: true,
                filter: "[booking_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_offer_uses_consultation_id",
                table: "offer_uses",
                column: "consultation_id",
                unique: true,
                filter: "[consultation_id] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_offer_uses_coupon_id",
                table: "offer_uses",
                column: "coupon_id");

            migrationBuilder.CreateIndex(
                name: "IX_offer_uses_offer_id_status",
                table: "offer_uses",
                columns: new[] { "offer_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_offer_uses_user_id_offer_id_status",
                table: "offer_uses",
                columns: new[] { "user_id", "offer_id", "status" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "offer_uses");

            migrationBuilder.DropIndex(
                name: "IX_points_ledger_booking_id_reason",
                table: "points_ledger");

            migrationBuilder.DropIndex(
                name: "IX_points_ledger_consultation_id_reason",
                table: "points_ledger");

            migrationBuilder.CreateIndex(
                name: "IX_points_ledger_booking_id",
                table: "points_ledger",
                column: "booking_id");

            migrationBuilder.CreateIndex(
                name: "IX_points_ledger_consultation_id",
                table: "points_ledger",
                column: "consultation_id");
        }
    }
}
