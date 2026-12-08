using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace NEXUS_Masterpiece_Orange.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddCancellationOutcomes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "cancel_penalty",
                table: "consultations",
                type: "decimal(10,2)",
                precision: 10,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "cancel_reason",
                table: "consultations",
                type: "varchar(10)",
                unicode: false,
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "cancel_reason",
                table: "bookings",
                type: "varchar(10)",
                unicode: false,
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_consultations_cancel_penalty_rule",
                table: "consultations",
                sql: "cancel_penalty >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "CK_consultations_cancel_reason",
                table: "consultations",
                sql: "cancel_reason IS NULL OR cancel_reason IN ('late', 'noshow')");

            migrationBuilder.AddCheckConstraint(
                name: "CK_bookings_cancel_reason",
                table: "bookings",
                sql: "cancel_reason IS NULL OR cancel_reason IN ('late', 'noshow')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_consultations_cancel_penalty_rule",
                table: "consultations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_consultations_cancel_reason",
                table: "consultations");

            migrationBuilder.DropCheckConstraint(
                name: "CK_bookings_cancel_reason",
                table: "bookings");

            migrationBuilder.DropColumn(
                name: "cancel_penalty",
                table: "consultations");

            migrationBuilder.DropColumn(
                name: "cancel_reason",
                table: "consultations");

            migrationBuilder.DropColumn(
                name: "cancel_reason",
                table: "bookings");
        }
    }
}
